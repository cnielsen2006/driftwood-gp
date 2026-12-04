// Track Designer: one conversation with the designer model, plus the current draft track.
//
//   var s = DesignerSession.Current;           static, so the chat and the draft survive leaving the screen for a test drive; Reset() starts over
//   s.Send("a fast beach loop");               false while a request is running or when there is no key; progress is made by s.Update(dt), called every frame
//   s.transcript / s.Version                   what the chat panel shows (role user | assistant | status | error); Version changes whenever anything shown changes
//   s.draft / s.draftReport / s.DraftVersion   the last track the model submitted that had no errors (what the preview shows, what Save writes)
//   s.StartFrom(def)                           open an existing track for editing: the first message carries its JSON as a delimited context block
//   s.Cancel() / s.Retry() / s.Reset()
//   s.Backend                                  "api" (the loop below, needs a key) or "claude_code" (ClaudeCodeBrain: the Claude Code app on this PC, the player's subscription); SetBackend() switches
//
// The loop (all client side, one player message = at most MaxRequestsPerTurn requests): append the user message, POST, append the response's `content` array
// VERBATIM as the assistant message (thinking blocks carry signatures, fallback blocks too: the parsed MiniJson objects are re-serialized, never rebuilt),
// run every tool_use block, send ALL results in ONE user message, POST again, until the model stops asking for tools.
// Tools: submit_track (the only way to change the track; validated, simulated, becomes the draft when it has no errors), get_track, list_tracks.
// The system string and the tool list are built once per session and are byte-identical on every request (prompt caching is a prefix match).
// Tool inputs are parsed JSON; nothing here matches on strings of model output.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Designer
{
    public sealed class ChatLine { public string role, text; }          // role: user | assistant | status | error

    public sealed class DesignerSession
    {
        public const int MaxRequestsPerTurn = 8;
        public static DesignerSession Current = new DesignerSession();
        /// <summary>Tests: replaces the bundled guide text in the system prompt.</summary>
        public static string GuideOverride;

        enum Phase { Idle, Sending, Backoff, Tools }

        // ---- wiring (tests replace these)
        public IDesignerTransport transport; public Func<string> keyProvider = DesignerKey.Get;
        /// <summary>Seconds to wait before retry 1 and 2 after a 500 / 529 / network failure (a 429 waits for its retry-after instead).</summary>
        public float[] retryDelays = { 2f, 6f };

        /// <summary>Which brain answers (DesignerBackend.Api | DesignerBackend.ClaudeCode). The default keeps the API route; the screen sets it from the player's choice.</summary>
        public string Backend = DesignerBackend.Api;
        /// <summary>The Claude Code brain, created on first use (tests put one with a fake process runner here).</summary>
        public IDesignerBrain cli;

        // ---- conversation
        readonly List<object> messages = new List<object>();
        public IList<object> Messages { get { return messages; } }
        public readonly List<ChatLine> transcript = new List<ChatLine>();
        public int Version, DraftVersion;
        public string LastError;

        // ---- draft
        public TrackDef draft; public string draftJson; public TrackReport draftReport;
        int savedVersion = -1;
        /// <summary>The draft was written with SaveDraft and has not changed since.</summary>
        public bool DraftSaved { get { return draft != null && savedVersion == DraftVersion; } }
        public bool DraftOk { get { return draft != null && draftReport != null && draftReport.ok; } }

        // ---- request state
        Phase phase = Phase.Idle; int serial, turnStart, requestsThisTurn, attempt, toolFrames;
        bool arrived; long aStatus; string aBody, aErr; float wait;
        string pendingContext, systemJson, statusText = "";
        List<Dictionary<string, object>> pendingTools; List<ChatLine> pendingLines;
        static string toolsJson;

        public DesignerSession(IDesignerTransport transport = null) { this.transport = transport; }

        public bool Busy { get { return phase != Phase.Idle || (cli != null && cli.Busy); } }
        /// <summary>"Thinking...", "Checking the track...", "Trying again in 3 s..." while Busy.</summary>
        public string StatusText { get { return cli != null && cli.Busy ? cli.StatusText : statusText; } }
        public bool CanRetry { get { if (Backend == DesignerBackend.ClaudeCode) return !Busy && cli != null && cli.CanRetry; return !Busy && LastError != null && messages.Count > 0 && RoleOf(messages[messages.Count - 1]) == "user"; } }
        public bool HasConversation { get { return messages.Count > 0 || transcript.Count > 0 || draft != null; } }

        internal void Touch() { Version++; }
        internal ChatLine Add(string role, string text) { var l = new ChatLine { role = role, text = text }; transcript.Add(l); Touch(); return l; }

        // ================================================================== system prompt + tools
        public const string Preamble =
            "You are the Track Designer inside Driftwood GP, a kart racing game. You talk with a player in a small chat panel in the game, and you create and edit race tracks for them. " +
            "The player sees only your short chat replies and a small map preview of the current draft; they cannot see the JSON, and you cannot see the screen. " +
            "Keep every reply to a few short sentences of plain text: no markdown, no lists, no headings, no code, no JSON in replies. Ask at most one question at a time, and prefer making a good track and describing it over asking. " +
            "A change only becomes real when you call submit_track with the complete track document; describing a track in words changes nothing. " +
            "After each submit_track read the report, fix every error (and the warnings that matter) by submitting again, and only then answer: say in a sentence or two what you made (name, length, character) and invite changes. " +
            "Your design guide follows.";

        public static string BuildSystemPrompt()
        {
            string guide = GuideOverride;
            if (guide == null) { var ta = Resources.Load<TextAsset>("TrackDesignGuide"); guide = ta != null ? ta.text : ""; }
            return guide.Length == 0 ? Preamble : Preamble + "\n\n" + guide;
        }

        static Dictionary<string, object> Tool(string name, string description, Dictionary<string, object> properties, params string[] required)
        {
            var schema = new Dictionary<string, object> { { "type", "object" }, { "properties", properties } };
            if (required.Length > 0) { var req = new List<object>(); foreach (var r in required) req.Add(r); schema["required"] = req; }
            return new Dictionary<string, object> { { "name", name }, { "description", description }, { "input_schema", schema } };
        }

        public static List<object> BuildTools()
        {
            return new List<object>
            {
                Tool("submit_track",
                    "Create or change the track. This is the ONLY way to change the track: always send the complete track document (format 1, exactly as described in the guide), never a diff or a fragment. " +
                    "The track is parsed, validated and checked with a simulated AI race, and the result is returned as a report. Read the report and resubmit until there are no errors. " +
                    "When there are no errors the track becomes the player's current draft and their preview updates. The report's corner and straight lists give the `s` values to place pads, ramps, coins and item boxes with; every change of layout moves every `s`, so re-read them after reshaping.",
                    new Dictionary<string, object> { { "track", new Dictionary<string, object> { { "type", "object" }, { "description", "The complete track document, format 1: id, name, theme, laps, path or points, sections, boostPads, ramps, coins, itemBoxes, hazards, terrain, scenery, and optionally city and props (data-defined scenery: parts built from primitives, placed along the lap)." } } } }, "track"),
                Tool("get_track",
                    "Return the JSON of any registered track, built-in or custom, by id. Use it to edit an existing track or to study a built-in as a reference shape. " +
                    "A built-in track cannot be overwritten: an edited copy must be submitted under a new id and a new name. The result may include a `dropped` list of theme extras the format cannot carry.",
                    new Dictionary<string, object> { { "id", new Dictionary<string, object> { { "type", "string" }, { "description", "The track id, e.g. coconut_cove." } } } }, "id"),
                Tool("list_tracks",
                    "List every registered track: id, name, theme, whether it is built-in or custom, and its lap length in metres.",
                    new Dictionary<string, object>()),
            };
        }

        /// <summary>The serialized tool list that is sent on every request (computed once per process: nothing in it varies).</summary>
        public static string ToolsJson { get { if (toolsJson == null) toolsJson = MiniJson.Serialize(BuildTools()); return toolsJson; } }
        public string SystemJson { get { if (systemJson == null) systemJson = MiniJson.Serialize(BuildSystemPrompt()); return systemJson; } }

        // ================================================================== public actions
        public void Reset()
        {
            serial++; if (transport != null) { try { transport.Abort(); } catch (Exception) { /* ignore */ } }
            if (cli != null) cli.Reset();
            messages.Clear(); transcript.Clear(); draft = null; draftJson = null; draftReport = null; pendingContext = null; pendingTools = null; pendingLines = null;
            phase = Phase.Idle; statusText = ""; LastError = null; arrived = false; systemJson = null;
            Touch(); DraftVersion++;
        }

        /// <summary>Open a track for editing: it becomes the draft and the first message to the model carries its JSON in a delimited block.</summary>
        public void StartFrom(TrackDef def)
        {
            Reset(); if (def == null) return;
            draft = def; draftJson = TrackJson.ToJson(def, true);
            try { draftReport = TrackValidator.Validate(def, false); } catch (Exception) { draftReport = null; }
            pendingContext = ContextBlock(def);
            Add("status", "Opened " + def.name + " for editing."); DraftVersion++;
        }

        /// <summary>The delimited block that tells the API route about a track the player is editing.</summary>
        static string ContextBlock(TrackDef def)
        {
            bool builtIn = TrackRegistry.IsBuiltIn(def.id);
            return "<track_context>\nThe player opened this track for editing: \"" + def.name + "\" (id " + def.id + ", " + (builtIn ? "a built-in track" : "a custom track") + "). Its full JSON follows. " +
                (builtIn ? "It is a built-in: an edited version must be submitted under a new id and a new name. " : "Submit it under the same id to replace it, or under a new id to keep the original. ") +
                "Always submit the complete document.\n" + TrackJson.ToJson(def, false) + "\n</track_context>";
        }

        /// <summary>Switch brains (a running request is cancelled first). Going back to the API after Claude Code answered some messages, the API route is told about the current draft.</summary>
        public void SetBackend(string backend)
        {
            if (!DesignerBackend.IsValid(backend) || backend == Backend) return;
            if (Busy) Cancel();
            bool fromCli = Backend == DesignerBackend.ClaudeCode; Backend = backend;
            if (fromCli && backend == DesignerBackend.Api && draft != null && pendingContext == null) pendingContext = ContextBlock(draft);
            Touch();
        }

        /// <summary>Debug / screenshots: a canned conversation and draft (validated with the AI simulation) without any request.</summary>
        public void LoadCanned(TrackDef def, IEnumerable<ChatLine> lines)
        {
            Reset(); if (lines != null) transcript.AddRange(lines);
            if (def != null) { draft = def; draftJson = TrackJson.ToJson(def, true); try { draftReport = TrackValidator.Validate(def, true); } catch (Exception) { draftReport = null; } }
            Touch(); DraftVersion++;
        }

        /// <summary>Save the current draft as a custom track (validated again without the simulation). `error` is player readable.</summary>
        public bool SaveDraft(out string error)
        {
            error = null; if (draft == null) { error = "There is no track to save yet."; return false; }
            bool ok = CustomTracks.Save(draft, out error); if (ok) { savedVersion = DraftVersion; Touch(); }
            return ok;
        }

        public bool Send(string text)
        {
            if (Busy) return false;
            text = text != null ? text.Trim() : null; if (string.IsNullOrEmpty(text)) return false;
            if (Backend == DesignerBackend.ClaudeCode) return SendCli(text);
            if (transport == null) transport = new UnityWebRequestTransport();
            if (string.IsNullOrEmpty(keyProvider != null ? keyProvider() : null)) { LastError = "no key"; Add("error", "Add your Anthropic API key first (API key button)."); return false; }
            LastError = null; turnStart = messages.Count; requestsThisTurn = 0; attempt = 0;
            string full = text; if (pendingContext != null) { full = pendingContext + "\n\n" + text; pendingContext = null; }
            messages.Add(UserMessage(new List<object> { TextBlock(full) }));
            Add("user", text);
            PostNow(); return true;
        }

        bool SendCli(string text)
        {
            if (!ClaudeCodeCli.Supported) { LastError = "unsupported"; Add("error", "The Claude subscription needs the Windows version of the game. Use an API key here."); return false; }
            if (cli == null) cli = new ClaudeCodeBrain(this);
            LastError = null; pendingContext = null; Add("user", text);
            return cli.Begin(false);
        }

        /// <summary>Ask again after a failure (the last message is still the unanswered user message).</summary>
        public bool Retry()
        {
            if (Backend == DesignerBackend.ClaudeCode) { if (cli == null || !cli.CanRetry) return false; LastError = null; return cli.Begin(true); }
            if (!CanRetry) return false;
            LastError = null; turnStart = Mathf.Max(0, messages.Count - 1); requestsThisTurn = 0; attempt = 0; PostNow(); return true;
        }

        public void Cancel()
        {
            if (!Busy) return;
            if (cli != null && cli.Busy) { cli.Cancel(); return; }
            serial++; if (transport != null) transport.Abort();
            var unanswered = phase == Phase.Tools ? pendingTools : null;
            phase = Phase.Idle; statusText = ""; pendingTools = null; pendingLines = null; arrived = false;
            if (unanswered != null) messages.Add(UserMessage(CancelledResults(unanswered, "The player cancelled before this ran.")));      // every tool_use needs its result
            Add("status", "Cancelled.");
        }

        // ================================================================== frame pump
        public void Update(float dt)
        {
            if (cli != null) cli.Update(dt);
            switch (phase)
            {
                case Phase.Sending:
                    transport.Tick();
                    if (arrived) { arrived = false; OnArrival(aStatus, aBody, aErr); }
                    break;
                case Phase.Backoff:
                    wait -= dt; if (wait <= 0f) PostNow();
                    break;
                case Phase.Tools:
                    if (--toolFrames <= 0) RunTools();       // one frame after the "Checking the track..." line was shown: the validator's simulation can take seconds
                    break;
            }
        }

        // ================================================================== requests
        void PostNow()
        {
            string key = keyProvider != null ? keyProvider() : null;
            if (string.IsNullOrEmpty(key)) { Fail("Add your Anthropic API key first (API key button)."); return; }
            phase = Phase.Sending; statusText = "Thinking..."; arrived = false; int my = ++serial; Touch();
            string body;
            try { body = ClaudeClient.BuildBody(SystemJson, ToolsJson, messages); }
            catch (Exception e) { Fail("Could not build the request (" + e.GetType().Name + ")."); return; }
            try { transport.Post(ClaudeClient.Url, ClaudeClient.BuildHeaders(key), body, (st, b, er) => { if (my == serial) { arrived = true; aStatus = st; aBody = b; aErr = er; } }); }
            catch (Exception e) { Fail("Could not send the request (" + e.GetType().Name + ")."); }
        }

        void Fail(string message)
        {
            phase = Phase.Idle; statusText = ""; LastError = message; Add("error", message);
        }

        void OnArrival(long status, string body, string err)
        {
            if (status != 200)
            {
                string key = keyProvider != null ? keyProvider() : null;
                var e = ClaudeClient.Classify(status, body, err, transport.LastRetryAfter, key);
                if (e.retry && attempt < ClaudeClient.MaxRetries)
                {
                    wait = e.retryAfter > 0f ? e.retryAfter : retryDelays[Mathf.Min(attempt, retryDelays.Length - 1)]; attempt++;
                    phase = Phase.Backoff; statusText = "Trying again in " + Mathf.CeilToInt(wait) + " s..."; Touch(); return;
                }
                Fail(e.message); return;
            }
            Dictionary<string, object> root = null;
            try { root = MiniJson.Parse(body) as Dictionary<string, object>; } catch (Exception) { /* below */ }
            object co; var content = root != null && root.TryGetValue("content", out co) ? co as List<object> : null;
            if (content == null) { Fail("The Claude API sent a reply this game could not read."); return; }
            object so; string stop = root.TryGetValue("stop_reason", out so) ? so as string : null;
            attempt = 0; requestsThisTurn++;

            if (stop == "refusal")
            {
                // never read a refused turn as an answer; drop it from the history so the conversation stays valid
                if (turnStart < messages.Count) messages.RemoveRange(turnStart, messages.Count - turnStart);
                phase = Phase.Idle; statusText = ""; Add("assistant", "Sorry, I can't help with that one. Try asking for a different kind of track."); return;
            }
            if (content.Count > 0) messages.Add(new Dictionary<string, object> { { "role", "assistant" }, { "content", content } });
            string text = ExtractText(content); if (text.Length > 0) Add("assistant", text);
            var uses = ToolUses(content);

            if (stop == "tool_use" && uses.Count > 0)
            {
                pendingTools = uses; pendingLines = new List<ChatLine>();
                foreach (var u in uses) pendingLines.Add(Add("status", PreText(u)));
                phase = Phase.Tools; toolFrames = 2; statusText = "Working on the track..."; Touch(); return;
            }
            if (stop == "max_tokens")
            {
                if (uses.Count > 0) messages.Add(UserMessage(CancelledResults(uses, "The reply was cut off before this tool call was complete; nothing ran.")));
                phase = Phase.Idle; statusText = ""; Add("status", "The designer's reply was cut off because it got too long. Ask it to continue, or to keep things simpler."); return;
            }
            phase = Phase.Idle; statusText = "";
            if (text.Length == 0) Add("status", "(The designer finished without a message.)");
        }

        // ================================================================== tools
        static string PreText(Dictionary<string, object> use)
        {
            string n = use.ContainsKey("name") ? use["name"] as string : null;
            return n == "submit_track" ? "Checking the track..." : n == "get_track" ? "Looking up a track..." : n == "list_tracks" ? "Looking through the track list..." : "Working...";
        }

        void RunTools()
        {
            var uses = pendingTools; var lines = pendingLines; pendingTools = null; pendingLines = null;
            var results = new List<object>();
            GameAudio.Suppress++;
            try
            {
                for (int i = 0; i < uses.Count; i++)
                {
                    var u = uses[i]; object idO, nameO, inO; u.TryGetValue("id", out idO); u.TryGetValue("name", out nameO); u.TryGetValue("input", out inO);
                    string content, line; bool isError;
                    try { Execute(nameO as string, inO as Dictionary<string, object>, out content, out isError, out line); }
                    catch (Exception e) { content = "The tool failed unexpectedly (" + e.GetType().Name + "). Try again."; isError = true; line = "Something went wrong while checking."; }
                    if (lines != null && i < lines.Count) lines[i].text = line;
                    var r = new Dictionary<string, object> { { "type", "tool_result" }, { "tool_use_id", idO }, { "content", content } };
                    if (isError) r["is_error"] = true;
                    results.Add(r);
                }
            }
            finally { GameAudio.Suppress--; }
            FinishTools(results);
        }

        /// <summary>Append the tool results as ONE user message and ask again (or stop at the request cap).</summary>
        void FinishTools(List<object> results)
        {
            messages.Add(UserMessage(results)); Touch();
            if (requestsThisTurn >= MaxRequestsPerTurn)
            {
                phase = Phase.Idle; statusText = "";
                Add("status", "Stopped after " + MaxRequestsPerTurn + " steps for one message. Say \"continue\" if you want the designer to keep going."); return;
            }
            attempt = 0; PostNow();
        }

        static List<object> CancelledResults(List<Dictionary<string, object>> uses, string why)
        {
            var l = new List<object>();
            foreach (var u in uses) { object id; u.TryGetValue("id", out id); l.Add(new Dictionary<string, object> { { "type", "tool_result" }, { "tool_use_id", id }, { "content", why }, { "is_error", true } }); }
            return l;
        }

        static string N0(float v) { return v.ToString("N0", CultureInfo.InvariantCulture); }

        /// <summary>Run one tool (submit_track | get_track | list_tracks) for a brain that has no tool_use blocks of its own; sounds are muted during the validation race.</summary>
        internal void RunAction(string name, Dictionary<string, object> input, out string content, out bool isError, out string line)
        {
            GameAudio.Suppress++;
            try { Execute(name, input, out content, out isError, out line); }
            catch (Exception e) { content = "The tool failed unexpectedly (" + e.GetType().Name + "). Try again."; isError = true; line = "Something went wrong while checking."; }
            finally { GameAudio.Suppress--; }
        }

        void Execute(string name, Dictionary<string, object> input, out string content, out bool isError, out string line)
        {
            isError = false; line = "";
            if (input == null) input = new Dictionary<string, object>();
            switch (name)
            {
                case "submit_track": Submit(input, out content, out isError, out line); return;
                case "get_track":
                    {
                        object o; input.TryGetValue("id", out o); string id = o as string;
                        if (id != null && TrackRegistry.Has(id)) { var def = TrackRegistry.Get(id); content = TrackJson.ToJson(def, false); line = "Looked at " + def.name + "."; return; }
                        isError = true; content = "No track with the id " + (id == null ? "(missing)" : "\"" + id + "\"") + ". Valid ids: " + string.Join(", ", new List<string>(TrackRegistry.Ids).ToArray()) + "."; line = "That track does not exist."; return;
                    }
                case "list_tracks":
                    {
                        var list = new List<object>();
                        foreach (var id in TrackRegistry.Ids)
                        {
                            var def = TrackRegistry.Get(id); float len = 0f; try { len = new Track(def).length; } catch (Exception) { /* unusable: length 0 */ }
                            list.Add(new Dictionary<string, object> { { "id", id }, { "name", def.name }, { "theme", def.theme }, { "kind", TrackRegistry.IsBuiltIn(id) ? "built-in" : "custom" }, { "length_m", Mathf.Round(len) } });
                        }
                        content = MiniJson.Serialize(list); line = "Looked through the track list."; return;
                    }
                default: isError = true; content = "Unknown tool \"" + name + "\". The tools are submit_track, get_track and list_tracks."; line = "Unknown tool."; return;
            }
        }

        void Submit(Dictionary<string, object> input, out string content, out bool isError, out string line)
        {
            isError = false; object tree; input.TryGetValue("track", out tree);
            var s = tree as string;
            if (s != null) { try { tree = MiniJson.Parse(s); } catch (Exception) { /* ReadObject reports it */ } }       // tolerate a document sent as a JSON string
            var issues = new List<TrackIssue>(); var def = TrackJson.ReadObject(tree, issues);
            if (def == null)
            {
                isError = true; var sb = new StringBuilder("The track could not be read. Send the complete track document as the `track` object.\n");
                foreach (var i in issues) sb.Append("  ").Append(i.severity == "error" ? "ERROR [" : "warning [").Append(i.code).Append("] ").Append(i.message).Append('\n');
                content = sb.ToString(); line = "The track data could not be read."; return;
            }
            bool clash = TrackRegistry.IsBuiltIn(def.id);
            var rep = TrackValidator.Validate(def, !clash);
            rep.issues.InsertRange(0, issues);
            if (clash) rep.issues.Add(new TrackIssue { severity = "error", code = "id_builtin", message = "the id \"" + def.id + "\" belongs to a built-in track and cannot be overwritten; submit the track under a new id and a new name" });
            rep.ok = rep.ErrorCount == 0;
            string head;
            if (rep.ok)
            {
                draft = def; draftReport = rep; draftJson = TrackJson.ToJson(def, true); DraftVersion++;
                head = "ACCEPTED as the player's current draft (their preview now shows it).\n";
                line = "Track accepted: " + N0(rep.length) + " m" + (rep.simulated ? ", AI lap " + Mathf.RoundToInt(rep.aiLapSeconds) + " s" : "") + (rep.WarningCount > 0 ? ", " + rep.WarningCount + (rep.WarningCount == 1 ? " warning" : " warnings") : "") + ".";
            }
            else
            {
                head = "NOT ACCEPTED: the player's draft is unchanged. Fix the errors below and submit the complete track again.\n";
                line = "Checked the track: " + rep.ErrorCount + (rep.ErrorCount == 1 ? " problem" : " problems") + " to fix.";
            }
            content = head + rep.ToText();
        }

        // ================================================================== helpers
        static Dictionary<string, object> TextBlock(string t) { return new Dictionary<string, object> { { "type", "text" }, { "text", t } }; }
        static Dictionary<string, object> UserMessage(List<object> content) { return new Dictionary<string, object> { { "role", "user" }, { "content", content } }; }
        static string RoleOf(object message) { var d = message as Dictionary<string, object>; object r; return d != null && d.TryGetValue("role", out r) ? r as string : null; }

        public static string ExtractText(List<object> content)
        {
            var sb = new StringBuilder();
            foreach (var b in content) { var d = b as Dictionary<string, object>; object t, x; if (d != null && d.TryGetValue("type", out t) && (t as string) == "text" && d.TryGetValue("text", out x) && x is string) sb.Append((string)x); }
            return sb.ToString().Trim();
        }

        static List<Dictionary<string, object>> ToolUses(List<object> content)
        {
            var l = new List<Dictionary<string, object>>();
            foreach (var b in content) { var d = b as Dictionary<string, object>; object t; if (d != null && d.TryGetValue("type", out t) && (t as string) == "tool_use") l.Add(d); }
            return l;
        }
    }
}
