// Track Designer: the player's Claude Code sign-in, through the CLI's own subcommands (nothing else is read or written):
//   claude auth status --json     { "loggedIn": bool, "authMethod": "claude.ai", "subscriptionType": "max", ... }   -> State / Plan
//   claude auth login --claudeai  opens the browser sign-in and waits for it; the game polls `auth status` every 2 s until it says signed in (or the player cancels)
// Driven from the screen's per-frame Update; the processes run through IProcessRunner. Never logs out, never reads Claude Code's stored credentials.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace DriftwoodGP.Designer
{
    public enum CliState { Unknown, NotInstalled, SignedOut, SignedIn, Error }

    public sealed class AuthInfo { public CliState state = CliState.Unknown; public string plan, detail; }

    public sealed class ClaudeCodeAuth
    {
        public const float PollSeconds = 2f, StatusTimeout = 30f, LoginTimeout = 600f;
        public CliState State = CliState.Unknown; public string Plan, Detail, LoginUrl;
        /// <summary>A status check is running / the browser sign-in is running.</summary>
        public bool Checking, LoggingIn;
        /// <summary>At least one check has finished.</summary>
        public bool Checked;
        /// <summary>Changes whenever anything above changes (the screen redraws on it).</summary>
        public int Version;

        public IProcessRunner runner; public Func<ClaudeLauncher> locate;
        IProcessHandle statusH, loginH; float poll; bool loginExited, recheck;

        IProcessRunner Runner { get { return runner ?? ClaudeCodeCli.Runner; } }
        ClaudeLauncher Locate() { return (locate ?? ClaudeCodeCli.Locator)(); }

        public bool Installed { get { return Locate() != null; } }

        /// <summary>Ask the CLI who is signed in (async; State changes when it answers).</summary>
        public void Refresh()
        {
            if (statusH != null) return;
            ClaudeLauncher l; try { l = Locate(); } catch (Exception) { l = null; }
            if (l == null) { Apply(new AuthInfo { state = CliState.NotInstalled }); return; }
            Checking = true; Version++;
            try { statusH = Runner.Start(ClaudeCodeCli.MakeAuthSpec(l, StatusTimeout, false, "auth", "status", "--json")); }
            catch (Exception e) { statusH = null; Apply(new AuthInfo { state = CliState.Error, detail = e.GetType().Name }); }
        }

        /// <summary>Open the browser sign-in through the CLI and wait for it.</summary>
        public void StartLogin()
        {
            if (LoggingIn) return;
            ClaudeLauncher l; try { l = Locate(); } catch (Exception) { l = null; }
            if (l == null) { Apply(new AuthInfo { state = CliState.NotInstalled }); return; }
            LoginUrl = null; loginExited = false; recheck = false; poll = 0f; Detail = null;
            try { loginH = Runner.Start(ClaudeCodeCli.MakeAuthSpec(l, LoginTimeout, true, "auth", "login", "--claudeai")); }
            catch (Exception e) { loginH = null; Apply(new AuthInfo { state = CliState.Error, detail = e.GetType().Name }); return; }
            LoggingIn = true; Version++;
        }

        /// <summary>Stop waiting for the browser sign-in (and kill the login process).</summary>
        public void CancelLogin()
        {
            if (loginH != null) { try { loginH.Kill(); } catch (Exception) { /* ignore */ } loginH = null; }
            if (LoggingIn) { LoggingIn = false; Version++; }
        }

        /// <summary>Screen closed: no process of ours may outlive it.</summary>
        public void Dispose()
        {
            CancelLogin();
            if (statusH != null) { try { statusH.Kill(); } catch (Exception) { /* ignore */ } statusH = null; Checking = false; }
        }

        public void Update(float dt)
        {
            if (loginH != null)
            {
                if (LoginUrl == null) { var m = Regex.Match(loginH.StdoutSoFar ?? "", "https://[^\\s\"'<>]+"); if (m.Success) { LoginUrl = m.Value; Version++; } }
                if (loginH.Done && !loginExited) { loginExited = true; if (statusH != null) recheck = true; else Refresh(); }       // it ended (signed in, failed or timed out): one last look at the status
            }
            if (LoggingIn && !loginExited) { poll += dt; if (poll >= PollSeconds) { poll = 0f; Refresh(); } }
            if (statusH != null && statusH.Done)
            {
                var h = statusH; statusH = null; Checking = false;
                var info = ParseStatus(h.Result); Apply(info);
                if (LoggingIn && info.state == CliState.SignedIn) FinishLogin(null);
                else if (LoggingIn && loginExited) { if (recheck) { recheck = false; Refresh(); } else FinishLogin(loginH != null ? LoginFailure(loginH.Result) : null); }
            }
        }

        void FinishLogin(string failure)
        {
            if (loginH != null) { if (!loginH.Done) { try { loginH.Kill(); } catch (Exception) { /* ignore */ } } loginH = null; }
            LoggingIn = false; if (failure != null) Detail = failure; Version++;
        }

        static string LoginFailure(ProcessResult r)
        {
            if (r == null) return "The sign-in did not finish.";
            if (r.startError != null) return "Could not start the sign-in: " + ClaudeCodeCli.Short(r.startError, 120);
            if (r.timedOut) return "The sign-in took too long. Try again.";
            return "The sign-in did not finish. Try again.";
        }

        void Apply(AuthInfo i)
        {
            string detail = i.detail != null || i.state != CliState.SignedOut ? i.detail : Detail;
            if (!Checked || State != i.state || Plan != i.plan || Detail != detail) Version++;
            State = i.state; Plan = i.plan; Detail = detail; Checked = true;
        }

        // ====================================================================== reading `auth status`
        /// <summary>The JSON of `claude auth status` (loggedIn, authMethod, subscriptionType), or its text, as a state.</summary>
        public static AuthInfo ParseStatus(ProcessResult r)
        {
            if (r == null) return new AuthInfo { state = CliState.Error };
            if (r.startError != null) return new AuthInfo { state = CliState.Error, detail = "Could not start Claude Code." };
            if (r.timedOut) return new AuthInfo { state = CliState.Error, detail = "Claude Code did not answer." };
            string o = (r.stdout ?? "").Trim(); Dictionary<string, object> t = null;
            if (o.Length > 0) { try { t = MiniJson.Parse(o) as Dictionary<string, object>; } catch (Exception) { t = ClaudeCodeCli.JsonInText(o); } }
            object li;
            if (t != null && t.TryGetValue("loggedIn", out li) && li is bool)
            {
                if (!(bool)li) return new AuthInfo { state = CliState.SignedOut };
                object am, st; t.TryGetValue("authMethod", out am); t.TryGetValue("subscriptionType", out st);
                string method = (am as string ?? "").ToLowerInvariant();
                if (method.Contains("console") || method.Contains("api_key") || method.Contains("apikey"))
                    return new AuthInfo { state = CliState.SignedOut, detail = "Claude Code is signed in with an API account, not a subscription." };
                return new AuthInfo { state = CliState.SignedIn, plan = PlanName(st as string) };
            }
            string text = (o + "\n" + (r.stderr ?? "")).ToLowerInvariant();
            if (text.Contains("not logged in") || text.Contains("not signed in") || text.Contains("/login")) return new AuthInfo { state = CliState.SignedOut };
            return new AuthInfo { state = CliState.Error, detail = "Claude Code did not say who is signed in." };
        }

        /// <summary>"max" -> "Claude Max", "pro" -> "Claude Pro"; null when the CLI named no plan.</summary>
        public static string PlanName(string subscriptionType)
        {
            if (string.IsNullOrEmpty(subscriptionType)) return null;
            string s = subscriptionType.Trim(); return "Claude " + char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
