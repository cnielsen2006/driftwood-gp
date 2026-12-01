// Track Designer: the second "brain" of a DesignerSession, over the Claude Code CLI (see ClaudeCode.cs). A stateless loop, one `claude -p` call per step, tools switched off in the CLI:
// every call gets a fresh prompt (the chat so far, the current draft + its report, the results of this player message's actions so far) and answers with ONE JSON object
//   { "say": string, "action": "none" | "submit_track" | "get_track" | "list_tracks", "track": object, "id": string }
// say goes into the chat; an action is run by the session's own tool code (the same submit_track / get_track / list_tracks as the API route), its result goes into the next prompt, and
// the loop ends on action "none" or after DesignerSession.MaxRequestsPerTurn calls. Nothing is kept between player messages except the transcript and the draft.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DriftwoodGP.Data;

namespace DriftwoodGP.Designer
{
    /// <summary>What a DesignerSession needs from a brain besides the API loop it has built in.</summary>
    public interface IDesignerBrain
    {
        bool Busy { get; }
        string StatusText { get; }
        bool CanRetry { get; }
        /// <summary>Start answering the player's latest message (retry = ask again after a failure, keeping this message's results so far).</summary>
        bool Begin(bool retry);
        void Update(float dt);
        void Cancel();
        void Reset();
    }

    public sealed class ClaudeCodeBrain : IDesignerBrain
    {
        enum Phase { Idle, Running, Tools }
        sealed class Rec { public string action, submitted, content; public bool accepted, isError; }

        readonly DesignerSession host;
        public IProcessRunner runner; public Func<ClaudeLauncher> locate;
        Phase phase = Phase.Idle; IProcessHandle handle; string promptFile; float elapsed; int steps, toolFrames; bool turnOpen, sawText;
        CliStep pending; ChatLine pendingLine; readonly List<Rec> recs = new List<Rec>();

        public ClaudeCodeBrain(DesignerSession host) { this.host = host; }

        public bool Busy { get { return phase != Phase.Idle; } }
        public bool CanRetry { get { return phase == Phase.Idle && turnOpen && host.LastError != null; } }
        public string StatusText
        {
            get
            {
                if (phase == Phase.Tools) return "Working on the track...";
                if (phase == Phase.Running) return elapsed >= 15f ? "Thinking... " + (int)elapsed + " s" : "Thinking...";
                return "";
            }
        }

        public bool Begin(bool retry)
        {
            if (Busy) return false;
            if (!retry) { recs.Clear(); sawText = false; }
            steps = 0;
            turnOpen = true; Launch(); return true;
        }

        // ====================================================================== one call
        void Launch()
        {
            ClaudeLauncher l; try { l = (locate ?? ClaudeCodeCli.Locator)(); } catch (Exception) { l = null; }
            if (l == null) { Fail(ClaudeCodeCli.NotInstalled); return; }
            promptFile = Path.Combine(Path.GetTempPath(), "driftwood-designer-" + Guid.NewGuid().ToString("N") + ".md");
            try { File.WriteAllText(promptFile, ClaudeCodeCli.BuildSystemPrompt(), new UTF8Encoding(false)); }
            catch (Exception) { promptFile = null; Fail("Could not write a temporary file for Claude Code."); return; }
            var spec = ClaudeCodeCli.MakeSpec(l, BuildPrompt(), promptFile);
            try { handle = (runner ?? ClaudeCodeCli.Runner).Start(spec); }
            catch (Exception e) { DeleteFile(); Fail("Could not start Claude Code (" + e.GetType().Name + ")."); return; }
            phase = Phase.Running; elapsed = 0f; host.Touch();
        }

        void DeleteFile() { if (promptFile != null) { try { File.Delete(promptFile); } catch (Exception) { /* ignore */ } promptFile = null; } }

        void Fail(string message) { phase = Phase.Idle; handle = null; host.LastError = message; host.Add("error", message); }

        public void Update(float dt)
        {
            if (phase == Phase.Running)
            {
                elapsed += dt;
                if (handle != null && handle.Done) OnDone();
            }
            else if (phase == Phase.Tools && --toolFrames <= 0) RunAction();
        }

        void OnDone()
        {
            var res = handle.Result; handle = null; DeleteFile();
            var o = ClaudeCodeCli.ParseRun(res);
            if (o.step == null) { Fail(o.error ?? ClaudeCodeCli.Unreadable); return; }
            var s = o.step; steps++;
            if (s.say.Length > 0) { host.Add("assistant", s.say); sawText = true; }
            if (s.action == "none" && s.badAction == null)
            {
                phase = Phase.Idle; turnOpen = false; host.Touch();
                if (!sawText) host.Add("status", "(The designer finished without a message.)");
                return;
            }
            pending = s; pendingLine = host.Add("status", PreText(s));
            phase = Phase.Tools; toolFrames = 2; host.Touch();       // one frame after the "Checking the track..." line was shown: the validator's simulation can take seconds
        }

        static string PreText(CliStep s)
        {
            if (s.badAction != null) return "Working...";
            return s.action == "submit_track" ? "Checking the track..." : s.action == "get_track" ? "Looking up a track..." : s.action == "list_tracks" ? "Looking through the track list..." : "Working...";
        }

        // ====================================================================== running the action the model asked for
        void RunAction()
        {
            var s = pending; var line = pendingLine; pending = null; pendingLine = null;
            string content, text; bool isError; var rec = new Rec { action = s.badAction != null ? "(invalid)" : s.action };
            int before = host.DraftVersion;
            if (s.badAction != null)
            {
                isError = true; text = "Something went wrong while checking.";
                content = "Unknown action \"" + s.badAction + "\". The action must be one of none, submit_track, get_track, list_tracks. Nothing was run.";
            }
            else if (s.action == "submit_track" && s.track == null)
            {
                isError = true; text = "The designer sent no track.";
                content = "The action submit_track needs the complete track document in the `track` field, and there was none. Nothing was run; send the full document.";
            }
            else
            {
                var input = new Dictionary<string, object>();
                if (s.action == "submit_track") input["track"] = s.track; else if (s.action == "get_track") input["id"] = s.id;
                host.RunAction(s.action, input, out content, out isError, out text);
                if (s.action == "submit_track") rec.submitted = SerializeTrack(s.track);
            }
            if (line != null) line.text = text;
            rec.content = content; rec.isError = isError; rec.accepted = s.action == "submit_track" && s.badAction == null && host.DraftVersion != before;
            recs.Add(rec); host.Touch();
            if (steps >= DesignerSession.MaxRequestsPerTurn)
            {
                phase = Phase.Idle; turnOpen = false;
                host.Add("status", "Stopped after " + DesignerSession.MaxRequestsPerTurn + " steps for one message. Say \"continue\" if you want the designer to keep going."); return;
            }
            Launch();
        }

        static string SerializeTrack(object track)
        {
            var str = track as string; if (str != null) return str;
            try { return MiniJson.Serialize(track); } catch (Exception) { return null; }
        }

        // ====================================================================== cancel / reset
        public void Cancel()
        {
            if (phase == Phase.Idle) return;
            var h = handle; handle = null; pending = null; pendingLine = null; phase = Phase.Idle; turnOpen = false;
            if (h != null) { try { h.Kill(); } catch (Exception) { /* ignore */ } }
            DeleteFile(); host.Add("status", "Cancelled.");
        }

        public void Reset()
        {
            var h = handle; handle = null; pending = null; pendingLine = null; phase = Phase.Idle; turnOpen = false; recs.Clear(); steps = 0;
            if (h != null) { try { h.Kill(); } catch (Exception) { /* ignore */ } }
            DeleteFile();
        }

        // ====================================================================== the prompt of one call
        /// <summary>The user prompt (stdin): conversation, current draft with its latest report, and what this player message's actions returned so far. Rebuilt every call; earlier submissions are not in it.</summary>
        public string BuildPrompt()
        {
            var sb = new StringBuilder(4096);
            sb.Append("<conversation>\n");
            foreach (var l in host.transcript)
            {
                if (l.role == "user") sb.Append("Player: ").Append(l.text).Append('\n');
                else if (l.role == "assistant") sb.Append("Designer: ").Append(l.text).Append('\n');
            }
            sb.Append("</conversation>\n\n<current_draft>\n");
            var d = host.draft;
            if (d == null) sb.Append("There is no track yet.\n");
            else
            {
                bool builtIn = TrackRegistry.IsBuiltIn(d.id);
                sb.Append("\"").Append(d.name).Append("\" (id ").Append(d.id).Append(builtIn ? ", a built-in track: an edited version must be submitted under a new id and a new name" : ", a custom track: submit under the same id to replace it, or a new id to keep it")
                  .Append("). The complete JSON:\n").Append(TrackJson.ToJson(d, false)).Append('\n');
                bool reportInResults = false; foreach (var r in recs) if (r.accepted) reportInResults = true;
                if (!reportInResults && host.draftReport != null) sb.Append("Its latest check report:\n").Append(host.draftReport.ToText());
            }
            sb.Append("</current_draft>\n");
            if (recs.Count > 0)
            {
                int lastSubmit = -1; for (int i = 0; i < recs.Count; i++) if (recs[i].submitted != null) lastSubmit = i;
                sb.Append("\n<action_results>\n");
                for (int i = 0; i < recs.Count; i++)
                {
                    var r = recs[i];
                    sb.Append("--- step ").Append(i + 1).Append(": you asked for ").Append(r.action).Append(r.isError ? " (it failed)" : "").Append(" ---\n");
                    if (r.submitted != null)
                    {
                        if (r.accepted) sb.Append("(the submitted track is now the current draft above)\n");
                        else if (i == lastSubmit) sb.Append("The track you submitted (not accepted):\n").Append(r.submitted).Append('\n');
                        else sb.Append("(that submission was replaced by a later one)\n");
                    }
                    sb.Append(r.content.TrimEnd()).Append('\n');
                }
                sb.Append("</action_results>\n");
            }
            sb.Append("\nThis is call ").Append(steps + 1).Append(" of at most ").Append(DesignerSession.MaxRequestsPerTurn).Append(" for the player's latest message. Reply now with the next JSON object (say, action, and track or id when needed).");
            return sb.ToString();
        }
    }
}
