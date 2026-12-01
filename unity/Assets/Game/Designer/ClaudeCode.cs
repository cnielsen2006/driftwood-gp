// Track Designer: the "Claude subscription" route. Instead of the Claude API (ClaudeClient.cs) the game drives the Claude Code app that is installed on the PC in
// headless mode (`claude -p`), which uses the PC's Claude Code browser sign-in: no API key. Nothing here touches Claude Code's credentials; the only integration point is
// running the `claude` command.
//   ClaudeCodeCli.Locator()                the launcher of the installed CLI (null = not installed): PATH + PATHEXT, %APPDATA%\npm, ~\.local\bin; a .cmd shim is resolved to the
//                                          real claude.exe (or node + script) it starts, because Process cannot start a .cmd without a shell
//   ClaudeCodeCli.MakeSpec(...)            one headless call: args (no prompt text in them), the prompt on stdin, the system prompt in a temp file (--system-prompt-file: the guide
//                                          alone is ~24 KB, too much for a 8,191 char cmd.exe line), the schema inline (quotes are escaped by QuoteArg), a scrubbed environment
//   ClaudeCodeCli.ParseRun(result)         the JSON envelope (`structured_output`, else JSON inside `result`) -> a CliStep, or a short player-facing error
//   IProcessRunner / SystemProcessRunner   process start on a worker thread (desktop only; compiled out on phones); tests use a fake runner and never start a process
// Port of the pattern in SongVerseStudyAid (ingest/models/claude_code.py): NODE_OPTIONS and VSCODE_INSPECTOR_OPTIONS make claude exit 1 silently, so they never reach the child.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;

namespace DriftwoodGP.Designer
{
    // ====================================================================== process abstraction
    public sealed class ProcessSpec
    {
        public string file; public List<string> args = new List<string>(); public string cwd, stdin;
        /// <summary>Keep the child's stdin open after the (optional) text was written (a login flow that may wait for input).</summary>
        public bool keepStdinOpen;
        public float timeoutSeconds;
        /// <summary>Environment variables removed from the child: exact names, and every name that starts with one of the prefixes (case-insensitive).</summary>
        public string[] stripEnv = new string[0], stripEnvPrefix = new string[0];
        public Dictionary<string, string> setEnv = new Dictionary<string, string>();
        /// <summary>Temp files that belong to this call; the runner deletes them when the process has ended.</summary>
        public List<string> deleteAfter = new List<string>();

        public void Cleanup() { foreach (var p in deleteAfter) { try { if (File.Exists(p)) File.Delete(p); } catch (Exception) { /* ignore */ } } }
    }

    public sealed class ProcessResult
    {
        public int exitCode; public string stdout = "", stderr = ""; public bool timedOut, killed; public string startError;
        public bool Ok { get { return startError == null && !timedOut && !killed && exitCode == 0; } }
    }

    public interface IProcessHandle
    {
        bool Done { get; }
        /// <summary>Valid once Done.</summary>
        ProcessResult Result { get; }
        /// <summary>What the process has printed so far (a login URL shows up here while it still runs).</summary>
        string StdoutSoFar { get; }
        /// <summary>Kill the process and everything it started. Safe to call at any time, also twice.</summary>
        void Kill();
    }

    public interface IProcessRunner { IProcessHandle Start(ProcessSpec spec); }

    /// <summary>A handle that is finished from the start (could not start, or a test double with a canned result).</summary>
    public sealed class FinishedHandle : IProcessHandle
    {
        readonly ProcessResult r;
        public FinishedHandle(ProcessResult r) { this.r = r; }
        public static FinishedHandle Failed(string why) { return new FinishedHandle(new ProcessResult { exitCode = -1, startError = why }); }
        public bool Done { get { return true; } }
        public ProcessResult Result { get { return r; } }
        public string StdoutSoFar { get { return r.stdout; } }
        public void Kill() { }
    }

    /// <summary>How to start the CLI: the file, and arguments that come before the ones the game adds (the script, when a shim starts node).</summary>
    public sealed class ClaudeLauncher
    {
        public string file; public List<string> prefix = new List<string>();
        public override string ToString() { return file + (prefix.Count > 0 ? " " + string.Join(" ", prefix.ToArray()) : ""); }
    }

    /// <summary>One answer of the designer: what to say, and the action to run (none = this player message is finished).</summary>
    public sealed class CliStep
    {
        public string say = "", action = "none", id; public object track;
        /// <summary>Set when `action` was not one of the four allowed values (the loop feeds this back as an action error).</summary>
        public string badAction;
    }

    public sealed class CliOutcome { public CliStep step; public string error; }

    // ====================================================================== the CLI contract
    public static class ClaudeCodeCli
    {
        // ---- the one place that names the model and its knobs (next to the API ones in ClaudeClient)
        public const string Model = "opus", Effort = "medium", InstallUrl = "https://claude.com/claude-code";
        public const int TimeoutSeconds = 600;
        public static readonly string[] Actions = { "none", "submit_track", "get_track", "list_tracks" };

        public const string NotInstalled = "Claude Code is not installed on this PC. Install it from claude.com/claude-code, sign in once, then press Connection.";
        public const string NotSignedIn = "Claude Code is not signed in. Press Connection and sign in with your Claude subscription.";
        public const string UsageLimit = "Your Claude plan's usage limit was reached. Try again later.";
        public const string TimedOut = "Claude Code took too long to answer (over 10 minutes).";
        public const string Unreadable = "Claude Code sent a reply this game could not read.";

        /// <summary>Variables a parent leaves in the environment. NODE_OPTIONS / VSCODE_INSPECTOR_OPTIONS (a debugger's --require bootloader) make claude exit 1 with no output; the API key and
        /// token variables would make it bill the API instead of the subscription; CLAUDECODE* / CLAUDE_CODE_ENTRYPOINT come from an enclosing Claude Code session.</summary>
        public static readonly string[] StripEnv = { "NODE_OPTIONS", "VSCODE_INSPECTOR_OPTIONS", "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "CLAUDE_CODE_ENTRYPOINT" };
        public static readonly string[] StripEnvPrefix = { "CLAUDECODE" };

        // ---- wiring (tests replace these)
        public static IProcessRunner RunnerOverride;
        static SystemProcessRunner shared;
        public static IProcessRunner Runner { get { return RunnerOverride ?? (shared ?? (shared = new SystemProcessRunner())); } }
        public static Func<ClaudeLauncher> Locator = LocateDefault;
        /// <summary>Tests: a fixed path to the CLI instead of searching.</summary>
        public static string CliPathOverride;
        public static Func<string, string> EnvGet = Environment.GetEnvironmentVariable;
        /// <summary>Tests: true / false pretends the platform can / cannot start processes; null = the real answer.</summary>
        public static bool? SupportedOverride;

        /// <summary>Phones cannot start processes: the subscription route exists on desktop only.</summary>
        public static bool Supported
        {
            get
            {
                if (SupportedOverride.HasValue) return SupportedOverride.Value;
#if UNITY_EDITOR || UNITY_STANDALONE
                return true;
#else
                return false;
#endif
            }
        }

        static bool IsWindows { get { return Path.DirectorySeparatorChar == '\\'; } }

        // ====================================================================== finding the CLI
        public static string FindCli()
        {
            if (!string.IsNullOrEmpty(CliPathOverride)) return File.Exists(CliPathOverride) ? CliPathOverride : null;
            var exts = new List<string>();
            if (IsWindows)
            {
                string pe = EnvGet("PATHEXT"); var have = new List<string>();
                if (!string.IsNullOrEmpty(pe)) foreach (var e in pe.Split(';')) have.Add(e.Trim().ToLowerInvariant());
                foreach (var e in new[] { ".exe", ".cmd", ".bat", ".com" }) if (have.Count == 0 || have.Contains(e)) exts.Add(e);
            }
            else exts.Add("");
            var dirs = new List<string>(); string path = EnvGet("PATH");
            if (!string.IsNullOrEmpty(path)) foreach (var d in path.Split(Path.PathSeparator)) { string t = d.Trim().Trim('"'); if (t.Length > 0) dirs.Add(t); }
            string appData = EnvGet("APPDATA"), home = EnvGet(IsWindows ? "USERPROFILE" : "HOME");
            if (IsWindows && !string.IsNullOrEmpty(appData)) dirs.Add(Path.Combine(appData, "npm"));
            if (!string.IsNullOrEmpty(home)) dirs.Add(Path.Combine(Path.Combine(home, ".local"), "bin"));
            foreach (var d in dirs)
                foreach (var e in exts)
                {
                    try { string p = Path.Combine(d, "claude" + e); if (File.Exists(p)) return p; } catch (Exception) { /* a bad PATH entry */ }
                }
            return null;
        }

        static ClaudeLauncher LocateDefault() { string f = FindCli(); return f == null ? null : Resolve(f); }

        static readonly Regex ShimExe = new Regex("%~?dp0%?[\\\\/]+([^\"\\r\\n%]+?\\.exe)", RegexOptions.IgnoreCase);
        static readonly Regex ShimScript = new Regex("%~?dp0%?[\\\\/]+([^\"\\r\\n%]+?\\.(?:c|m)?js)", RegexOptions.IgnoreCase);

        /// <summary>The real thing a found file starts. A real .exe (or a Unix binary) is used as it is. An npm .cmd shim is read: it names the claude.exe (or the node script) it runs, and that is
        /// started directly. A shim that cannot be understood is returned as it is; the runner then starts it through cmd.exe (see BuildCommandLine).</summary>
        public static ClaudeLauncher Resolve(string found)
        {
            if (string.IsNullOrEmpty(found)) return null;
            string ext = Path.GetExtension(found).ToLowerInvariant();
            if (ext == ".ps1") { string sib = Path.ChangeExtension(found, ".cmd"); if (File.Exists(sib)) { found = sib; ext = ".cmd"; } }
            if (ext != ".cmd" && ext != ".bat") return new ClaudeLauncher { file = found };
            string dir = Path.GetDirectoryName(found) ?? "";
            string text = ""; try { text = File.ReadAllText(found); } catch (Exception) { /* fall through to the shell */ }
            var m = ShimExe.Match(text);
            if (m.Success) { string exe = Path.Combine(dir, m.Groups[1].Value.Replace('/', '\\')); if (File.Exists(exe)) return new ClaudeLauncher { file = exe }; }
            m = ShimScript.Match(text);
            if (m.Success)
            {
                string script = Path.Combine(dir, m.Groups[1].Value.Replace('/', '\\')), node = Path.Combine(dir, "node.exe");
                if (!File.Exists(node)) node = FindOnPath("node.exe");
                if (File.Exists(script) && node != null) { var l = new ClaudeLauncher { file = node }; l.prefix.Add(script); return l; }
            }
            string guess = Path.Combine(dir, "node_modules\\@anthropic-ai\\claude-code\\bin\\claude.exe");
            if (File.Exists(guess)) return new ClaudeLauncher { file = guess };
            return new ClaudeLauncher { file = found };
        }

        static string FindOnPath(string name)
        {
            string path = EnvGet("PATH"); if (string.IsNullOrEmpty(path)) return null;
            foreach (var d in path.Split(Path.PathSeparator)) { try { string p = Path.Combine(d.Trim().Trim('"'), name); if (File.Exists(p)) return p; } catch (Exception) { /* ignore */ } }
            return null;
        }

        // ====================================================================== command lines
        const string CmdMeta = "()[]%!^\"`<>&|;, *?";

        /// <summary>One argument for CreateProcess (the MSVC C runtime's rules: quotes around anything with a space or quote, backslashes doubled before a quote). `force` always quotes.</summary>
        public static string QuoteArg(string a, bool force = false)
        {
            if (a == null) a = "";
            if (!force && a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return a;
            var sb = new StringBuilder("\""); int bs = 0;
            foreach (char c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1).Append('"'); bs = 0; continue; }
                sb.Append('\\', bs).Append(c); bs = 0;
            }
            sb.Append('\\', bs * 2).Append('"'); return sb.ToString();
        }

        static string Caret(string s)
        {
            var sb = new StringBuilder(); foreach (char c in s) { if (CmdMeta.IndexOf(c) >= 0) sb.Append('^'); sb.Append(c); }
            return sb.ToString();
        }

        /// <summary>The file and the argument string that actually go to Process.Start. A .cmd / .bat is run as `cmd.exe /d /s /c "..."` with every argument quoted and cmd's metacharacters
        /// caret-escaped twice (once for the command line, once for the batch file's %*): the same scheme node's cross-spawn uses.</summary>
        public static void BuildCommandLine(ProcessSpec spec, out string file, out string arguments)
        {
            string ext = Path.GetExtension(spec.file ?? "").ToLowerInvariant();
            if (IsWindows && (ext == ".cmd" || ext == ".bat"))
            {
                var sb = new StringBuilder("/d /s /c \"").Append(Caret(spec.file));
                foreach (var a in spec.args) sb.Append(' ').Append(Caret(Caret(QuoteArg(a, true))));
                sb.Append('"');
                string comspec = EnvGet("COMSPEC"); file = string.IsNullOrEmpty(comspec) ? "cmd.exe" : comspec; arguments = sb.ToString(); return;
            }
            var b = new StringBuilder();
            for (int i = 0; i < spec.args.Count; i++) { if (i > 0) b.Append(' '); b.Append(QuoteArg(spec.args[i])); }
            file = spec.file; arguments = b.ToString();
        }

        /// <summary>The environment variable names to remove from the child: exact names plus prefixes (case-insensitive).</summary>
        public static List<string> KeysToRemove(IEnumerable<string> keys, ProcessSpec spec)
        {
            var l = new List<string>();
            foreach (var k in keys)
            {
                bool hit = false;
                foreach (var n in spec.stripEnv) if (string.Equals(n, k, StringComparison.OrdinalIgnoreCase)) hit = true;
                foreach (var p in spec.stripEnvPrefix) if (k.StartsWith(p, StringComparison.OrdinalIgnoreCase)) hit = true;
                if (hit) l.Add(k);
            }
            return l;
        }

        // ====================================================================== one designer call
        public const string Protocol =
            "## How you talk to the game (reply protocol)\n\n" +
            "You have no tools in this session: the game runs your actions for you. Each reply you give is exactly ONE JSON object and nothing else (no code fence, no text outside it):\n" +
            "{ \"say\": string, \"action\": \"none\" | \"submit_track\" | \"get_track\" | \"list_tracks\", \"track\": object, \"id\": string }\n" +
            "- say: what the player reads, written as described above. While you still have actions to run keep it empty or very short; put your real answer in the final reply.\n" +
            "- action: \"submit_track\" is the submit_track tool: put the complete track document (format 1, never a diff) in \"track\". \"get_track\" is the get_track tool: put the track id in \"id\". " +
            "\"list_tracks\" is the list_tracks tool. \"none\" means you are finished with the player's message: your say is your final reply.\n" +
            "- track only with submit_track; id only with get_track.\n" +
            "- When you ask for an action the game runs it and calls you again with the result under <action_results>. Read the report, fix every error, submit again, and finish with \"none\" once the track is accepted (or when no change to the track is needed).\n" +
            "- Every call gets a fresh prompt: <conversation> (the player's and your chat lines so far), <current_draft> (the track the player has now, with its latest check report) and <action_results> (what your actions of this player message returned, in order). " +
            "You remember nothing else.\n" +
            "- You get at most 8 calls per player message, so do not waste them.";

        public static string BuildSystemPrompt() { return DesignerSession.BuildSystemPrompt() + "\n\n" + Protocol; }

        static string schemaJson;
        /// <summary>The JSON schema of a reply, compact (it goes on the command line).</summary>
        public static string SchemaJson
        {
            get
            {
                if (schemaJson == null)
                {
                    var actions = new List<object>(); foreach (var a in Actions) actions.Add(a);
                    schemaJson = MiniJson.Serialize(new Dictionary<string, object>
                    {
                        { "type", "object" },
                        { "properties", new Dictionary<string, object>
                            {
                                { "say", new Dictionary<string, object> { { "type", "string" } } },
                                { "action", new Dictionary<string, object> { { "type", "string" }, { "enum", actions } } },
                                { "track", new Dictionary<string, object> { { "type", "object" } } },
                                { "id", new Dictionary<string, object> { { "type", "string" } } },
                            } },
                        { "required", new List<object> { "say", "action" } },
                    });
                }
                return schemaJson;
            }
        }

        /// <summary>The arguments of a designer call (public so tests can check the shape). The prompt is not among them: it goes on stdin.</summary>
        public static List<string> BuildArgs(string schema, string systemPromptFile)
        {
            return new List<string>
            {
                "-p", "--output-format", "json", "--model", Model, "--effort", Effort,
                "--json-schema", schema, "--system-prompt-file", systemPromptFile,
                "--tools", "", "--disable-slash-commands", "--strict-mcp-config", "--no-session-persistence",
            };
        }

        /// <summary>Scrub for every call: see StripEnv. The two CLAUDE_CODE_DISABLE_* settings keep the player's own CLAUDE.md files and auto-memory out of the designer's context.</summary>
        public static void ApplyEnv(ProcessSpec s)
        {
            s.stripEnv = StripEnv; s.stripEnvPrefix = StripEnvPrefix;
            s.setEnv["CLAUDE_CODE_DISABLE_CLAUDE_MDS"] = "1"; s.setEnv["CLAUDE_CODE_DISABLE_AUTO_MEMORY"] = "1";
        }

        public static ProcessSpec MakeSpec(ClaudeLauncher l, string prompt, string systemPromptFile)
        {
            var s = new ProcessSpec { file = l.file, cwd = TempDir(), stdin = prompt, timeoutSeconds = TimeoutSeconds };
            s.args.AddRange(l.prefix); s.args.AddRange(BuildArgs(SchemaJson, systemPromptFile)); s.deleteAfter.Add(systemPromptFile);
            ApplyEnv(s); return s;
        }

        /// <summary>A short command (auth status / auth login): same launcher, same scrubbed environment, no tools involved.</summary>
        public static ProcessSpec MakeAuthSpec(ClaudeLauncher l, float timeout, bool keepStdinOpen, params string[] args)
        {
            var s = new ProcessSpec { file = l.file, cwd = TempDir(), timeoutSeconds = timeout, keepStdinOpen = keepStdinOpen };
            s.args.AddRange(l.prefix); s.args.AddRange(args); ApplyEnv(s); s.setEnv.Clear(); return s;
        }

        static string TempDir() { string t = Path.GetTempPath(); return t.Length > 3 ? t.TrimEnd('\\', '/') : t; }

        // ====================================================================== reading the answer
        public static CliOutcome ParseRun(ProcessResult run)
        {
            if (run.startError != null) return new CliOutcome { error = "Cannot run Claude Code: " + Short(run.startError) };
            if (run.killed) return new CliOutcome { error = "Claude Code was stopped." };
            if (run.timedOut) return new CliOutcome { error = TimedOut };
            Dictionary<string, object> env = null; string stdout = (run.stdout ?? "").Trim(), stderr = run.stderr ?? "";
            if (stdout.Length > 0) { try { env = MiniJson.Parse(stdout) as Dictionary<string, object>; } catch (Exception) { env = null; } }
            if (env == null)
            {
                string c = Classify(stdout + "\n" + stderr); if (c != null) return new CliOutcome { error = c };
                if (run.exitCode != 0)
                {
                    string detail = stderr.Trim().Length > 0 ? stderr : stdout;
                    return new CliOutcome { error = detail.Trim().Length == 0 ? "Claude Code exited with code " + run.exitCode + " and printed nothing. Open a terminal, run `claude` once and check that it starts." : "Claude Code failed (exit " + run.exitCode + "): " + Short(detail) };
                }
                return new CliOutcome { error = Unreadable };
            }
            object ro; string result = env.TryGetValue("result", out ro) && ro is string ? (string)ro : "";
            object ie; bool isError = env.TryGetValue("is_error", out ie) && ie is bool && (bool)ie;
            if (isError || run.exitCode != 0)
            {
                string c = Classify(result + "\n" + stderr); if (c != null) return new CliOutcome { error = c };
                return new CliOutcome { error = "Claude Code reported an error: " + Short(result.Length > 0 ? result : stderr) };
            }
            object so; Dictionary<string, object> tree = env.TryGetValue("structured_output", out so) ? so as Dictionary<string, object> : null;
            if (tree == null) tree = JsonInText(result);
            if (tree == null) return new CliOutcome { error = Unreadable };
            return new CliOutcome { step = ReadStep(tree) };
        }

        /// <summary>A reply object -> a step. A missing action means "none"; an unknown one is kept as `badAction` for the loop to report.</summary>
        public static CliStep ReadStep(Dictionary<string, object> tree)
        {
            var s = new CliStep(); object o;
            if (tree.TryGetValue("say", out o) && o is string) s.say = ((string)o).Trim();
            if (tree.TryGetValue("action", out o) && o != null)
            {
                string a = o as string;
                if (a != null && Array.IndexOf(Actions, a) >= 0) s.action = a; else { s.action = "none"; s.badAction = a != null ? Short(a, 60) : "(not text)"; }
            }
            if (tree.TryGetValue("track", out o)) s.track = o;
            if (tree.TryGetValue("id", out o)) s.id = o as string;
            return s;
        }

        /// <summary>The JSON object inside a text reply: plain, in a code fence, or between prose.</summary>
        public static Dictionary<string, object> JsonInText(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            int a = text.IndexOf('{'), b = text.LastIndexOf('}'); if (a < 0 || b <= a) return null;
            try { return MiniJson.Parse(text.Substring(a, b - a + 1)) as Dictionary<string, object>; } catch (Exception) { return null; }
        }

        /// <summary>A clear message for "not signed in" / "usage limit" output, else null.</summary>
        public static string Classify(string text)
        {
            string t = (text ?? "").ToLowerInvariant();
            if (t.Contains("not logged in") || t.Contains("not signed in") || t.Contains("/login") || t.Contains("invalid api key") || t.Contains("authentication_error") || t.Contains("please run claude")) return NotSignedIn;
            if (t.Contains("usage limit") || t.Contains("limit reached") || t.Contains("rate limit") || t.Contains("rate_limit") || t.Contains("quota")) return UsageLimit;
            return null;
        }

        public static string Short(string s, int n = 300) { s = (s ?? "").Trim(); return s.Length <= n ? s : s.Substring(0, n) + "..."; }
    }

    // ====================================================================== the real runner (desktop)
#if UNITY_EDITOR || UNITY_STANDALONE
    /// <summary>Starts the process on a worker thread and reads stdout / stderr in full on two more, so a chatty child can never fill a pipe and hang. Polled from the main thread through the handle.
    /// Every live process is killed (with its children) when the game quits or leaves play mode.</summary>
    public sealed class SystemProcessRunner : IProcessRunner
    {
        static readonly List<Handle> live = new List<Handle>(); static bool hooked;

        public IProcessHandle Start(ProcessSpec spec)
        {
            if (!hooked) { hooked = true; Application.quitting += KillAll; }
            var h = new Handle(spec); lock (live) live.Add(h); h.Begin(); return h;
        }

        public static void KillAll() { Handle[] a; lock (live) a = live.ToArray(); foreach (var h in a) h.Kill(); }

        sealed class Handle : IProcessHandle
        {
            readonly ProcessSpec spec; readonly StringBuilder outSb = new StringBuilder(), errSb = new StringBuilder();
            readonly object gate = new object(); System.Diagnostics.Process proc; volatile bool done, killed; ProcessResult result;
            public Handle(ProcessSpec s) { spec = s; }
            public bool Done { get { return done; } }
            public ProcessResult Result { get { return result; } }
            public string StdoutSoFar { get { lock (outSb) return outSb.ToString(); } }
            public void Begin() { new Thread(Run) { IsBackground = true, Name = "claude-process" }.Start(); }

            public void Kill()
            {
                killed = true; System.Diagnostics.Process p; lock (gate) p = proc;
                if (p != null) KillTree(p);
            }

            static void KillTree(System.Diagnostics.Process p)
            {
                try { if (p.HasExited) return; } catch (Exception) { return; }
                if (Path.DirectorySeparatorChar == '\\')
                {
                    try
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo("taskkill", "/PID " + p.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                        using (var k = System.Diagnostics.Process.Start(psi)) { k.StandardOutput.ReadToEnd(); k.WaitForExit(4000); }
                    }
                    catch (Exception) { /* fall back to Kill below */ }
                }
                try { if (!p.HasExited) p.Kill(); } catch (Exception) { /* already gone */ }
            }

            static Thread Pump(StreamReader r, StringBuilder sb)
            {
                var t = new Thread(() =>
                {
                    var buf = new char[4096];
                    try { int n; while ((n = r.Read(buf, 0, buf.Length)) > 0) lock (sb) sb.Append(buf, 0, n); } catch (Exception) { /* the pipe closed */ }
                }) { IsBackground = true, Name = "claude-pipe" };
                t.Start(); return t;
            }

            void Run()
            {
                var res = new ProcessResult();
                try
                {
                    string file, args; ClaudeCodeCli.BuildCommandLine(spec, out file, out args);
                    var enc = new UTF8Encoding(false);
                    var psi = new System.Diagnostics.ProcessStartInfo(file, args)
                    {
                        UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                        StandardOutputEncoding = enc, StandardErrorEncoding = enc, WorkingDirectory = string.IsNullOrEmpty(spec.cwd) ? Path.GetTempPath() : spec.cwd,
                    };
                    var env = psi.EnvironmentVariables; var keys = new List<string>(); foreach (System.Collections.DictionaryEntry e in env) keys.Add((string)e.Key);
                    foreach (var k in ClaudeCodeCli.KeysToRemove(keys, spec)) env.Remove(k);
                    foreach (var kv in spec.setEnv) env[kv.Key] = kv.Value;
                    var p = System.Diagnostics.Process.Start(psi);
                    lock (gate) proc = p;
                    if (killed) KillTree(p);
                    var tOut = Pump(p.StandardOutput, outSb); var tErr = Pump(p.StandardError, errSb);
                    try
                    {
                        if (!string.IsNullOrEmpty(spec.stdin)) { var bytes = enc.GetBytes(spec.stdin); p.StandardInput.BaseStream.Write(bytes, 0, bytes.Length); p.StandardInput.BaseStream.Flush(); }
                        if (!spec.keepStdinOpen) p.StandardInput.Close();
                    }
                    catch (Exception) { /* the child exited before reading everything: its output says why */ }
                    bool exited = spec.timeoutSeconds > 0f ? p.WaitForExit((int)(spec.timeoutSeconds * 1000f)) : p.WaitForExit(int.MaxValue);
                    if (!exited) { res.timedOut = true; KillTree(p); p.WaitForExit(3000); }
                    tOut.Join(3000); tErr.Join(3000);
                    try { res.exitCode = p.HasExited ? p.ExitCode : -1; } catch (Exception) { res.exitCode = -1; }
                    res.killed = killed && !res.timedOut;
                    try { p.Dispose(); } catch (Exception) { /* ignore */ }
                }
                catch (Exception e) { res.startError = e.Message; res.exitCode = -1; }
                lock (outSb) res.stdout = outSb.ToString(); lock (errSb) res.stderr = errSb.ToString();
                spec.Cleanup(); lock (live) live.Remove(this);
                result = res; done = true;
            }
        }
    }
#else
    /// <summary>Phones cannot start processes: this stub only reports that.</summary>
    public sealed class SystemProcessRunner : IProcessRunner
    {
        public IProcessHandle Start(ProcessSpec spec) { return FinishedHandle.Failed("Claude Code cannot run on this platform."); }
        public static void KillAll() { }
    }
#endif
}
