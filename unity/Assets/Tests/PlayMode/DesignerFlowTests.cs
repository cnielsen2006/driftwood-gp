using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using DriftwoodGP.Menus;
using DriftwoodGP.Data;
using DriftwoodGP.Designer;

namespace DriftwoodGP.Tests
{
    /// <summary>The Track Designer screen against the real menus with a scripted transport (no network): the mode screen cards, the key panel, chat -> draft -> save, test drive and the way back, typing without navigating.</summary>
    public class DesignerFlowTests
    {
        const string FakeKey = "sk-ant-flowtest-0123456789abcdef";
        int errors; string savePath, tmpDir; readonly List<string> errorTexts = new List<string>();
        void OnLog(string msg, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; errorTexts.Add(type + ": " + msg); } }

        sealed class ScriptedTransport : IDesignerTransport
        {
            public readonly Queue<string> replies = new Queue<string>(); public int posts; Action<long, string, string> done; string pending; public bool aborted;
            public string LastRetryAfter { get { return null; } }
            public void Post(string url, Dictionary<string, string> headers, string body, Action<long, string, string> cb) { posts++; done = cb; pending = replies.Count > 0 ? replies.Dequeue() : null; }
            public void Tick() { if (done == null) return; var d = done; done = null; if (pending == null) d(0, null, "no scripted reply"); else d(200, pending, null); }
            public void Abort() { done = null; aborted = true; }
        }

        static string Msg(string stop, params object[] content)
        {
            return MiniJson.Serialize(new Dictionary<string, object> { { "id", "msg_x" }, { "type", "message" }, { "role", "assistant" }, { "content", new List<object>(content) }, { "stop_reason", stop } });
        }

        static object LoopTrack(string id)
        {
            var ta = Resources.Load<TextAsset>("Tracks/sample_loop"); var d = (Dictionary<string, object>)MiniJson.Parse(ta.text); d["id"] = id; d["name"] = "Flow Test Loop"; return d;
        }

        static Dictionary<string, object> TextBlock(string t) { return new Dictionary<string, object> { { "type", "text" }, { "text", t } }; }
        static Dictionary<string, object> SubmitUse(string id) { return new Dictionary<string, object> { { "type", "tool_use" }, { "id", "toolu_1" }, { "name", "submit_track" }, { "input", new Dictionary<string, object> { { "track", LoopTrack(id) } } } }; }

        [SetUp]
        public void SetUp()
        {
            savePath = Path.Combine(Application.temporaryCachePath, "designer-test-save-" + Guid.NewGuid().ToString("N") + ".json");
            tmpDir = Path.Combine(Application.temporaryCachePath, "designer-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(tmpDir);
            Save.UseFile(savePath);
            CustomTracks.DirOverride = Path.Combine(tmpDir, "tracks"); CustomTracks.Reload();
            DesignerKey.PathOverride = Path.Combine(tmpDir, "designer-key.txt"); DesignerKey.EnvReader = () => null;
            DesignerSession.Current = new DesignerSession();
            realLocator = ClaudeCodeCli.Locator; ClaudeCodeCli.Locator = () => null; ClaudeCodeCli.RunnerOverride = new ScriptedRunner(); ClaudeCodeCli.SupportedOverride = null;      // never a real claude process: not installed unless a test says so
        }

        [TearDown]
        public void TearDownAll()
        {
            Application.logMessageReceived -= OnLog;
            foreach (var b in UnityEngine.Object.FindObjectsByType<Bootstrap>()) UnityEngine.Object.DestroyImmediate(b.gameObject);
            if (kb != null && kb.added) InputSystem.QueueStateEvent(kb, new KeyboardState());
            DesignerSession.Current = new DesignerSession();
            CustomTracks.DirOverride = null; CustomTracks.Reload();
            DesignerKey.PathOverride = null; DesignerKey.EnvReader = () => Environment.GetEnvironmentVariable(DesignerKey.EnvVar);
            ClaudeCodeCli.Locator = realLocator; ClaudeCodeCli.RunnerOverride = null; ClaudeCodeCli.SupportedOverride = null;
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch (Exception) { /* ignore */ }
            try { if (File.Exists(savePath)) File.Delete(savePath); } catch (Exception) { /* ignore */ }
            Save.UseInMemory();
        }

        IEnumerator Boot()
        {
            errors = 0; errorTexts.Clear(); Application.logMessageReceived += OnLog;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            yield return SceneManager.LoadSceneAsync("Main");
            float t = 0; while (!DebugHooks.Ready && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(DebugHooks.Ready, "game became ready");
            yield return null; yield return null;
            CustomTracks.DirOverride = Path.Combine(tmpDir, "tracks"); CustomTracks.Reload();      // the game's own start-up loaded the real folder
        }

        static Game G { get { return DebugHooks.Game; } }
        static MenuSystem Sys { get { return MenuSystem.Instance; } }
        static Meta M { get { return MenuSystem.Instance.meta; } }
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        void AssertNoErrors() { Assert.AreEqual(0, errors, "no errors / exceptions logged: " + string.Join(" | ", errorTexts)); }

        IEnumerator WaitScreen(string name, float timeout = 10f)
        {
            float t = 0; while (G.screen != name && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(name, G.screen, "expected screen " + name);
            yield return Frames(8);
        }

        static void Click(string key)
        {
            var e = Sys.nav.ByKey(key); Assert.IsNotNull(e, "no control '" + key + "' on screen " + G.screen);
            var ni = e.userData as NavInfo; Assert.IsNotNull(ni, key + " has nav info"); Assert.IsFalse(ni.disabled, key + " is enabled"); ni.Fire();
        }

        static bool Enabled(string key) { var e = Sys.nav.ByKey(key); Assert.IsNotNull(e, "no control '" + key + "'"); return !((NavInfo)e.userData).disabled; }
        static TextField Field(string name) { var f = G.ui.Q<TextField>(name); Assert.IsNotNull(f, "text field " + name); return f; }

        static Keyboard kb;
        IEnumerator KeyTap(Key key) { InputSystem.QueueStateEvent(kb, new KeyboardState(key)); yield return null; InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return null; yield return null; }

        IEnumerator OpenDesignerWithAKeyAndAScript(ScriptedTransport t)
        {
            Assert.IsTrue(DesignerKey.Set(FakeKey));
            DesignerSession.Current = new DesignerSession(t) { retryDelays = new[] { 0f, 0f } };
            G.ShowScreen("designer", null, true); yield return Frames(10);
            Assert.AreEqual("designer", G.screen);
        }

        IEnumerator ChatUntilDraft(string text)
        {
            var f = Field("designer-input"); f.value = text; Click("send");
            float t = 0; while ((DesignerSession.Current.Busy || DesignerSession.Current.draft == null) && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsNotNull(DesignerSession.Current.draft, "the designer produced a draft"); Assert.IsFalse(DesignerSession.Current.Busy);
            yield return Frames(6);
        }

        // ------------------------------------------------------------------ the mode screen
        [UnityTest]
        public IEnumerator ModeScreenShowsThreeCardsThatFitAndTheTitleHasTheDesignerButton()
        {
            yield return Boot();
            G.ShowScreen("mode", null, true); yield return Frames(30);
            var cards = G.ui.Query<VisualElement>(className: "mode-card").ToList(); Assert.AreEqual(3, cards.Count, "Championship, Quick Race, Time Trial");
            foreach (var k in new[] { "cup", "quick", "tt" }) Assert.IsNotNull(Sys.nav.ByKey(k), "card " + k);
            Assert.IsNull(Sys.nav.ByKey("designer"), "the Track Designer lives on the title screen, not the mode screen");
            var panel = G.ui.worldBound;
            foreach (var c in cards) { var r = c.worldBound; Assert.GreaterOrEqual(r.xMin, panel.xMin - 1f, "card inside the screen (left)"); Assert.LessOrEqual(r.xMax, panel.xMax + 1f, "card inside the screen (right)"); Assert.Greater(r.width, 150f); }
            G.ShowScreen("title", null, true); yield return Frames(30);
            Assert.IsNotNull(Sys.nav.ByKey("designer"), "Track Designer button on the title screen");
            Click("designer"); yield return WaitScreen("designer");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ the key panel
        [UnityTest]
        public IEnumerator WithoutAKeyTheDesignerShowsTheKeyPanelAndSavesAPastedKey()
        {
            yield return Boot();
            G.ShowScreen("designer", null, true); yield return Frames(10);
            Assert.IsNotNull(Sys.nav.ByKey("key-save"), "key panel"); Assert.IsNull(Sys.nav.ByKey("send"), "no chat input without a key"); Assert.IsNotNull(Sys.nav.ByKey("key-get"));
            var kf = Field("designer-key"); Assert.IsTrue(kf.isPasswordField, "password style field");
            kf.value = "not a key"; Click("key-save"); yield return Frames(3); Assert.IsFalse(DesignerKey.Has, "a bad key is refused"); Assert.IsNotNull(Sys.nav.ByKey("key-save"));
            kf.value = "  " + FakeKey + "  "; Click("key-save"); yield return Frames(8);
            Assert.AreEqual(FakeKey, DesignerKey.Get()); Assert.IsNotNull(Sys.nav.ByKey("send"), "the chat is there now"); Assert.IsNull(Sys.nav.ByKey("key-save"));
            Click("connection"); yield return Frames(6);
            Assert.IsNotNull(Sys.nav.ByKey("key-forget"), "a stored key can be forgotten"); Assert.IsNotNull(Sys.nav.ByKey("key-back"));
            Click("key-forget"); yield return Frames(6); Assert.IsFalse(DesignerKey.Has); Assert.IsNotNull(Sys.nav.ByKey("key-save"));
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator AKeyFromTheEnvironmentIsSaidSoAndCannotBeForgotten()
        {
            yield return Boot();
            DesignerKey.EnvReader = () => FakeKey;
            G.ShowScreen("designer", null, true); yield return Frames(10);
            Assert.IsNotNull(Sys.nav.ByKey("send"), "chat directly"); Click("connection"); yield return Frames(6);
            Assert.IsNull(Sys.nav.ByKey("key-forget"), "no forget button for the environment variable"); Assert.IsNull(Sys.nav.ByKey("key-save")); Assert.IsNotNull(Sys.nav.ByKey("key-back"));
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ chat -> draft -> save
        [UnityTest]
        public IEnumerator ChattingProducesADraftThatSavesIntoTheTrackList()
        {
            yield return Boot();
            var t = new ScriptedTransport(); t.replies.Enqueue(Msg("tool_use", TextBlock("Let me build it."), SubmitUse("flow_test_loop"))); t.replies.Enqueue(Msg("end_turn", TextBlock("Your Flow Test Loop is ready!")));
            yield return OpenDesignerWithAKeyAndAScript(t);
            Assert.IsFalse(Enabled("save"), "nothing to save yet"); Assert.IsFalse(Enabled("test-drive"));
            yield return ChatUntilDraft("a loop please");
            Assert.AreEqual(2, t.posts); Assert.AreEqual("flow_test_loop", DesignerSession.Current.draft.id);
            Assert.IsTrue(Enabled("save")); Assert.IsTrue(Enabled("test-drive"));
            var s = DesignerSession.Current; Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text == "Your Flow Test Loop is ready!"));
            Assert.IsFalse(CustomTracks.IsUser("flow_test_loop")); Assert.IsFalse(M.SelectableTracks().Exists(x => x.id == "flow_test_loop"));
            Click("save"); yield return Frames(4);
            Assert.IsTrue(CustomTracks.IsUser("flow_test_loop"), "saved as a user track"); Assert.IsTrue(M.SelectableTracks().Exists(x => x.id == "flow_test_loop" && x.selectable && x.custom), "listed for Quick Race / Time Trial");
            Assert.IsTrue(File.Exists(Path.Combine(tmpDir, "tracks", "flow_test_loop.json")), "file in the (overridden) tracks folder"); Assert.IsTrue(s.DraftSaved);
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator MyTracksListsOpensAndDeletes()
        {
            yield return Boot();
            var t = new ScriptedTransport(); t.replies.Enqueue(Msg("tool_use", SubmitUse("flow_test_loop"))); t.replies.Enqueue(Msg("end_turn", TextBlock("Done.")));
            yield return OpenDesignerWithAKeyAndAScript(t);
            yield return ChatUntilDraft("go"); Click("save"); yield return Frames(3);
            Click("new"); yield return Frames(6); Click("confirm-yes"); yield return Frames(10);
            Assert.IsNull(DesignerSession.Current.draft, "New clears the draft"); Assert.IsFalse(Enabled("save"));
            Click("my-tracks"); yield return Frames(10);
            Assert.IsNotNull(Sys.nav.ByKey("open-flow_test_loop")); Assert.IsNotNull(Sys.nav.ByKey("built-coconut_cove"), "built-ins to start from"); Assert.IsNotNull(Sys.nav.ByKey("tracks-close"));
            Click("open-flow_test_loop"); yield return Frames(10);
            Assert.AreEqual("flow_test_loop", DesignerSession.Current.draft.id, "opened for editing"); Assert.IsTrue(DesignerSession.Current.HasConversation);
            Click("my-tracks"); yield return Frames(10); Click("delete-flow_test_loop"); yield return Frames(6); Click("confirm-yes"); yield return Frames(10);
            Assert.IsFalse(CustomTracks.IsUser("flow_test_loop")); Assert.IsFalse(TrackRegistry.Has("flow_test_loop"));
            Click("built-coconut_cove"); yield return Frames(6);
            if (Sys.nav.ByKey("confirm-yes") != null) { Click("confirm-yes"); yield return Frames(10); }
            Assert.AreEqual("coconut_cove", DesignerSession.Current.draft.id); Assert.IsFalse(CustomTracks.IsUser("coconut_cove"));
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ test drive and the way back
        [UnityTest]
        public IEnumerator TestDriveRacesTheDraftAndComesBackToTheDesigner()
        {
            yield return Boot();
            var t = new ScriptedTransport(); t.replies.Enqueue(Msg("tool_use", SubmitUse("flow_test_loop"))); t.replies.Enqueue(Msg("end_turn", TextBlock("Done.")));
            yield return OpenDesignerWithAKeyAndAScript(t);
            yield return ChatUntilDraft("go");
            Click("test-drive"); yield return Frames(4);
            Assert.AreEqual("race", G.screen); Assert.AreEqual("flow_test_loop", G.race.track.id); Assert.AreEqual(1, G.race.laps); Assert.AreEqual(8, G.race.racers.Count);
            Assert.IsTrue(CustomTracks.IsUser("flow_test_loop"), "the drive saved the track first"); Assert.AreEqual("designer", ((RaceMeta)G.raceMeta).returnTo);
            // finish: the results panel's first exit goes back to the designer, session intact
            DebugHooks.SetAutopilot(true); DebugHooks.SkipCountdown(); yield return Frames(2);
            int guard = 0; while (G.race != null && G.race.results == null && guard++ < 700) DebugHooks.Simulate(1f);
            Assert.IsNotNull(G.race.results, "finished"); yield return Frames(10);
            Click("tracks"); yield return WaitScreen("designer");
            Assert.AreEqual("flow_test_loop", DesignerSession.Current.draft.id, "the draft survived"); Assert.IsTrue(DesignerSession.Current.transcript.Count > 0, "and the chat"); Assert.IsTrue(Enabled("test-drive"));
            // quitting from the pause menu returns there too
            Click("test-drive"); yield return Frames(4); Assert.AreEqual("race", G.screen);
            G.Pause(); yield return Frames(8); Click("quit"); yield return Frames(6); Click("confirm-yes"); yield return WaitScreen("designer");
            Assert.AreEqual("flow_test_loop", DesignerSession.Current.draft.id);
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ typing is not navigating
        [UnityTest]
        public IEnumerator TypingInTheChatFieldDoesNotNavigateAndEscapeBlursIt()
        {
            yield return Boot();
            kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            var t = new ScriptedTransport(); yield return OpenDesignerWithAKeyAndAScript(t);
            var box = Sys.nav.ByKey("chat-input"); Assert.IsNotNull(box); Sys.nav.Focus(box, true); yield return Frames(4);
            Assert.IsTrue(Sys.nav.TextEditing, "the field has the focus"); Assert.AreSame(box, Sys.nav.Current(), "MenuNav sees the field as the current control (and does not steal the focus back)");
            var f = Field("designer-input"); f.value = "abc";
            foreach (var k in new[] { Key.Backspace, Key.A, Key.D, Key.S, Key.W, Key.Q, Key.E, Key.X, Key.Y, Key.Space, Key.Tab, Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.R, Key.P })
            {
                yield return KeyTap(k);
                Assert.AreEqual("designer", G.screen, "key " + k + " did not leave the screen"); Assert.IsTrue(Sys.nav.TextEditing, "key " + k + " did not move the focus out of the field"); Assert.IsFalse(G.paused);
            }
            Assert.AreEqual(0, t.posts, "Space / Enter did not press Send");
            // Escape blurs the field first ...
            yield return KeyTap(Key.Escape);
            Assert.AreEqual("designer", G.screen, "the first Escape only leaves the field"); Assert.IsFalse(Sys.nav.TextEditing);
            // ... and then navigation works again: the next Escape goes back
            yield return KeyTap(Key.Escape); yield return WaitScreen("title");
            AssertNoErrors();
        }


        [UnityTest]
        public IEnumerator EnterSendsAndShiftEnterDoesNot()
        {
            yield return Boot();
            var t = new ScriptedTransport(); t.replies.Enqueue(Msg("end_turn", TextBlock("ok"))); yield return OpenDesignerWithAKeyAndAScript(t);
            var f = Field("designer-input"); Sys.nav.Focus(Sys.nav.ByKey("chat-input"), true); yield return Frames(4); Assert.IsTrue(Sys.nav.TextEditing);
            f.value = "hi";
            // UI Toolkit key events (what the OS keyboard produces in a player; the Input System's queued key states do not reach UI Toolkit in a test run)
            Action<KeyCode, EventModifiers> press = (code, mods) => { using (var e = KeyDownEvent.GetPooled((char)10, code, mods)) { e.target = f; f.SendEvent(e); } };
            press(KeyCode.Return, EventModifiers.Shift); yield return Frames(3);
            Assert.AreEqual(0, t.posts, "Shift+Enter does not send"); Assert.IsFalse(DesignerSession.Current.Busy);
            press(KeyCode.Return, EventModifiers.None); yield return Frames(6);
            Assert.AreEqual(1, t.posts, "Enter sends"); Assert.AreEqual("hi", DesignerSession.Current.transcript.Find(l => l.role == "user").text); Assert.AreEqual("", f.value, "the box is empty again");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ Connect Claude: the subscription (Claude Code) and the API key
        const string SignedInJson = "{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"subscriptionType\":\"max\"}", SignedOutJson = "{\"loggedIn\":false}";

        /// <summary>Stands in for the claude command: `auth status` answers statusJson; a designer call (-p ...) answers the next queued envelope. Nothing is started.</summary>
        sealed class ScriptedRunner : IProcessRunner
        {
            public string statusJson = SignedOutJson; public readonly Queue<string> designer = new Queue<string>(); public int designerCalls, statusCalls, loginCalls;
            public IProcessHandle Start(ProcessSpec s)
            {
                if (s.args.Count > 0 && s.args[0] == "auth")
                {
                    if (s.args.Contains("login")) { loginCalls++; return new FakeLogin(); }
                    statusCalls++; return new FinishedHandle(new ProcessResult { stdout = statusJson });
                }
                designerCalls++; string env = designer.Count > 0 ? designer.Dequeue() : null;
                return env == null ? FinishedHandle.Failed("script exhausted") : new FinishedHandle(new ProcessResult { stdout = env });
            }
        }

        sealed class FakeLogin : IProcessHandle
        {
            public bool Done { get { return false; } } public ProcessResult Result { get { return null; } } public string StdoutSoFar { get { return ""; } } public void Kill() { }
        }

        static string CliReply(string say, string action, object track = null)
        {
            var o = new Dictionary<string, object> { { "say", say }, { "action", action } }; if (track != null) o["track"] = track;
            return MiniJson.Serialize(new Dictionary<string, object> { { "type", "result" }, { "is_error", false }, { "result", "" }, { "structured_output", o } });
        }

        ScriptedRunner runner; Func<ClaudeLauncher> realLocator;

        void PretendClaudeCodeIsInstalled(string statusJson)
        {
            runner = new ScriptedRunner { statusJson = statusJson }; ClaudeCodeCli.RunnerOverride = runner; ClaudeCodeCli.Locator = () => new ClaudeLauncher { file = "C:\\fake\\claude.exe" };
        }

        static bool HasText(string part) { foreach (var l in G.ui.Query<Label>().ToList()) if (l.text != null && l.text.Contains(part)) return true; return false; }

        [UnityTest]
        public IEnumerator TheConnectPanelOffersBothChoicesAndSignedInClaudeCodeCanBeUsed()
        {
            yield return Boot(); PretendClaudeCodeIsInstalled(SignedOutJson);
            G.ShowScreen("designer", null, true); yield return Frames(20);
            Assert.IsNotNull(Sys.nav.ByKey("tab-sub"), "subscription choice"); Assert.IsNotNull(Sys.nav.ByKey("tab-api"), "API key choice"); Assert.IsNull(Sys.nav.ByKey("send"), "nothing usable yet: the panel, not the chat");
            Assert.IsNotNull(Sys.nav.ByKey("sub-signin"), "subscription comes first, signed out: a Sign in button"); Assert.IsNull(Sys.nav.ByKey("sub-use")); Assert.IsTrue(HasText("Not signed in")); Assert.IsTrue(HasText("count against your plan"));
            Click("tab-api"); yield return Frames(6); Assert.IsNotNull(Sys.nav.ByKey("key-save")); Assert.IsNotNull(Sys.nav.ByKey("key-get")); Assert.IsNull(Sys.nav.ByKey("sub-signin"));
            Click("tab-sub"); yield return Frames(6); Assert.IsNotNull(Sys.nav.ByKey("sub-signin"));
            runner.statusJson = SignedInJson; Click("sub-check"); yield return Frames(12);
            Assert.IsNotNull(Sys.nav.ByKey("sub-use"), "signed in: Use it"); Assert.IsTrue(HasText("Claude Max"), "the plan is shown");
            Click("sub-use"); yield return Frames(8);
            Assert.IsNotNull(Sys.nav.ByKey("send"), "the chat"); Assert.AreEqual(DesignerBackend.ClaudeCode, DesignerBackend.Stored, "the choice is remembered"); Assert.AreEqual(DesignerBackend.ClaudeCode, DesignerSession.Current.Backend);
            Assert.AreEqual("via your Claude subscription", G.ui.Q<Label>("designer-via").text);
            Click("connection"); yield return Frames(8); Assert.IsNotNull(Sys.nav.ByKey("sub-use"), "the panel opens on the choice in use"); Assert.IsNotNull(Sys.nav.ByKey("sub-back"));
            Assert.AreEqual(0, runner.designerCalls); Assert.AreEqual(0, runner.loginCalls);
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator TheSubscriptionIsTheDefaultWhenSignedInAndAMessageGetsThroughToADraft()
        {
            yield return Boot(); PretendClaudeCodeIsInstalled(SignedInJson);
            runner.designer.Enqueue(CliReply("Let me build it.", "submit_track", LoopTrack("flow_test_loop"))); runner.designer.Enqueue(CliReply("Your Flow Test Loop is ready!", "none"));
            Assert.IsFalse(DesignerKey.Has); DesignerSession.Current = new DesignerSession();
            G.ShowScreen("designer", null, true); yield return Frames(20);
            Assert.IsNotNull(Sys.nav.ByKey("send"), "no key needed: signed-in Claude Code is the default"); Assert.AreEqual(DesignerBackend.ClaudeCode, DesignerSession.Current.Backend); Assert.IsNull(DesignerBackend.Stored, "a default is not a saved choice");
            yield return ChatUntilDraft("a loop please");
            var s = DesignerSession.Current; Assert.AreEqual(2, runner.designerCalls); Assert.AreEqual("flow_test_loop", s.draft.id); Assert.IsTrue(s.DraftOk);
            Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text == "Your Flow Test Loop is ready!")); Assert.IsTrue(s.transcript.Exists(l => l.role == "assistant" && l.text == "Let me build it."));
            Assert.IsTrue(Enabled("save")); Click("save"); yield return Frames(4); Assert.IsTrue(CustomTracks.IsUser("flow_test_loop"));
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator TheSavedChoiceIsUsedAtOnceAndTheKeyCanBeSwitchedToLater()
        {
            yield return Boot(); PretendClaudeCodeIsInstalled(SignedInJson);
            Assert.IsTrue(DesignerKey.Set(FakeKey)); Assert.IsTrue(DesignerBackend.Set(DesignerBackend.ClaudeCode));
            G.ShowScreen("designer", null, true); yield return Frames(10);
            Assert.IsNotNull(Sys.nav.ByKey("send")); Assert.AreEqual(0, runner.statusCalls, "a saved choice needs no sign-in check"); Assert.AreEqual("via your Claude subscription", G.ui.Q<Label>("designer-via").text);
            Click("connection"); yield return Frames(8); Click("tab-api"); yield return Frames(6);
            Assert.IsNotNull(Sys.nav.ByKey("key-use"), "a stored key can be switched to"); Click("key-use"); yield return Frames(8);
            Assert.AreEqual(DesignerBackend.Api, DesignerBackend.Stored); Assert.AreEqual(DesignerBackend.Api, DesignerSession.Current.Backend); Assert.AreEqual("via your API key", G.ui.Q<Label>("designer-via").text); Assert.IsNotNull(Sys.nav.ByKey("send"));
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator WhereProcessesAreUnavailableOnlyTheApiKeyIsOffered()
        {
            yield return Boot(); PretendClaudeCodeIsInstalled(SignedInJson); ClaudeCodeCli.SupportedOverride = false;
            G.ShowScreen("designer", null, true); yield return Frames(10);
            Assert.IsNull(Sys.nav.ByKey("tab-sub")); Assert.IsNull(Sys.nav.ByKey("tab-api")); Assert.IsNotNull(Sys.nav.ByKey("key-save")); Assert.IsTrue(HasText("needs the Windows version")); Assert.IsNull(Sys.nav.ByKey("send"));
            Assert.AreEqual(0, runner.statusCalls, "no process is asked anything");
            Field("designer-key").value = FakeKey; Click("key-save"); yield return Frames(8); Assert.IsNotNull(Sys.nav.ByKey("send")); Assert.AreEqual(DesignerBackend.Api, DesignerSession.Current.Backend);
            AssertNoErrors();
        }
    }
}
