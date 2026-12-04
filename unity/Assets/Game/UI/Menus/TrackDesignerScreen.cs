// Track Designer screen ("designer"): chat with the AI designer on the left, the current draft (outline preview, numbers, check results) on the right.
//   Chat      DesignerSession.Current (static: the conversation and the draft survive a test drive). Enter sends, Shift+Enter inserts a newline.
//   Draft     Test drive (saves, then a 1-lap quick race on it; the results panel / pause menu come back here), Save, New, My tracks.
//   Connect   nothing chosen yet (or "Connection" pressed): a panel with two choices, the Claude subscription (the Claude Code app's sign-in on this PC, Windows only: ClaudeCodeAuth) and
//             an API key (DesignerKey); the choice is remembered in DesignerBackend. Default when nothing was chosen: subscription if Claude Code is signed in, else the key, else the panel.
//   My tracks an overlay layer: open / delete the player's tracks, or start from a built-in.
// While the chat field has focus MenuNav ignores the keyboard (see MenuNav.TextEditing); Esc blurs the field.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;
using DriftwoodGP.Data;
using DriftwoodGP.Designer;

namespace DriftwoodGP.Menus
{
    public static class TrackDesignerScreen
    {
        public static readonly string[] Examples =
        {
            "A fast beach loop with one big jump",
            "An icy track with a hairpin, about 1 km",
            "Make Coconut Cove longer and harder",
            "A twisty night track with lots of coins",
        };

        public static ScreenInst Build(Game g, MenuArgs args, ScreenCtx ctx) { return new View(g, ctx).Build(); }

        /// <summary>Debug / screenshots: a pretend signed-in Claude Code, a canned conversation and the bundled Lighthouse Point track as the draft (nothing is started or sent).</summary>
        public static void LoadDemo()
        {
            Sandbox("designer-demo", true); DesignerBackend.Set(DesignerBackend.ClaudeCode);
            var s = new DesignerSession(); DesignerSession.Current = s;
            var ta = Resources.Load<TextAsset>("Tracks/lighthouse_point"); var def = ta != null ? TrackJson.FromJson(ta.text, null) : null;
            s.LoadCanned(def, new[]
            {
                new ChatLine { role = "user", text = "A beach lap round a lighthouse, with a pier across the bay and one big jump" },
                new ChatLine { role = "status", text = "Checking the track..." },
                new ChatLine { role = "status", text = "Track accepted: 1,268 m, AI lap 46 s." },
                new ChatLine { role = "assistant", text = "Here is Lighthouse Point: a long start straight with a jump, a sweeping left up the east shore, a pier right under the lighthouse, then a left-right-left run home. Want a hairpin to make it harder?" },
                new ChatLine { role = "user", text = "Love it! Make the jump bigger and add a second one on the pier." },
            });
        }

        /// <summary>Debug / screenshots: the connect panel with a pretend Claude Code that is installed and signed in (nothing is started, nothing is stored outside the scratch folder).</summary>
        public static void LoadConnectDemo() { Sandbox("designer-connect-demo", true); DesignerSession.Current = new DesignerSession(); }

        /// <summary>Debug / screenshots: `-screen designer` never reads or writes the real key / choice files and never starts a real Claude Code process.</summary>
        public static void Sandbox(string name, bool pretendSignedIn)
        {
            string dir = Path.Combine(Application.temporaryCachePath, name);
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); } catch (Exception) { /* ignore */ }
            DesignerKey.PathOverride = Path.Combine(dir, "designer-key.txt"); DesignerKey.EnvReader = () => null; DesignerBackend.PathOverride = Path.Combine(dir, "designer-backend.txt");
            if (pretendSignedIn) { ClaudeCodeCli.Locator = () => new ClaudeLauncher { file = "claude-demo.exe" }; ClaudeCodeCli.RunnerOverride = new DemoRunner(); }
            else { ClaudeCodeCli.Locator = () => null; ClaudeCodeCli.RunnerOverride = new DemoRunner(); }
        }

        sealed class DemoRunner : IProcessRunner
        {
            public IProcessHandle Start(ProcessSpec spec) { return new FinishedHandle(new ProcessResult { stdout = "{\"loggedIn\":true,\"authMethod\":\"claude.ai\",\"subscriptionType\":\"max\"}" }); }
        }

        /// <summary>Style a TextField like the menu panels (paper, ink border, big readable text).</summary>
        public static void StyleField(TextField tf, float font, float minHeight)
        {
            tf.style.marginLeft = 0; tf.style.marginRight = 0; tf.style.marginTop = 0; tf.style.marginBottom = 0; tf.style.flexGrow = 1f; tf.style.flexShrink = 1f; tf.style.minHeight = minHeight;
            var input = tf.Q<VisualElement>(className: TextField.inputUssClassName);
            if (input != null)
            {
                var s = input.style; s.backgroundColor = Color.white; s.color = MK.Ink; s.fontSize = font; s.unityFontStyleAndWeight = FontStyle.Normal; s.whiteSpace = WhiteSpace.Normal; s.unityTextAlign = TextAnchor.UpperLeft;
                s.paddingLeft = 11f; s.paddingRight = 11f; s.paddingTop = 6f; s.paddingBottom = 6f; s.marginLeft = 0; s.marginRight = 0; s.marginTop = 0; s.marginBottom = 0; s.minHeight = minHeight;
                input.Border(2.6f, MK.Ink, 14f);
            }
            tf.AddToClassList("designer-field");      // cursor + selection colours live in DriftwoodMenus.uss
        }

        sealed class View
        {
            readonly Game g; readonly ScreenCtx ctx; readonly MenuSystem sys = MenuSystem.Instance; DesignerSession session;
            VisualElement left, right, rightBody, inputHost, inputRow, busyRow, inputBox; ScrollView chat; TextField field, keyField; Label busyLabel;
            Button sendBtn, cancelBtn, testBtn, saveBtn; TrackThumb thumb; VisualElement thumbEmpty;
            bool keyMode, wasBusy, deciding; int settle, shownVersion = -1, shownDraft = -1, shownSaved = -1, shownAuth = -1;
            ClaudeCodeAuth auth; string active, tab = "api";         // active: the brain in use (DesignerBackend.Api | ClaudeCode | null = nothing usable yet); tab: the choice shown in the connect panel (sub | api)
            Action closeOverlay;

            public View(Game g, ScreenCtx ctx) { this.g = g; this.ctx = ctx; }

            public ScreenInst Build()
            {
                session = DesignerSession.Current; auth = new ClaudeCodeAuth();
                InitBackend(); keyMode = !Ready;
                Action back = () => g.ShowScreen("title");
                var el = MK.Div();
                el.Add(Parts.Header(ctx, "Track Designer", back));
                var body = MK.Row(0, Align.Stretch); body.style.flexGrow = 1f; body.style.minHeight = 0f; body.style.paddingTop = 14f; body.style.paddingBottom = 6f;
                left = MK.Panel(); left.style.flexGrow = 3f; left.style.flexBasis = 0f; left.style.minWidth = 0f; left.Pad(12f, 14f, 14f, 14f); left.Popp();
                var gap = MK.Div(); gap.style.width = 20f; gap.style.flexShrink = 0f;
                right = MK.Panel(); right.style.flexGrow = 2f; right.style.flexBasis = 0f; right.style.minWidth = 0f; right.Pad(12f, 14f, 14f, 14f); right.Popp();
                body.Add(left); body.Add(gap); body.Add(right); el.Add(body); el.Add(Parts.Hints(ctx, "move", "select", "back"));
                BuildRight(); RenderLeft();
                ctx.Own(() => { if (closeOverlay != null) closeOverlay(); });
                return new ScreenInst { el = el, onBack = back, backdrop = BackdropCfg.Plain, update = Tick, dispose = () => { if (session.Busy) session.Cancel(); auth.Dispose(); } };
            }

            /// <summary>After the controls were rebuilt: put the focus on the layer's default control again.</summary>
            void Refocus() { var t = sys.nav.Top; if (t != null) { t.pendingFocus = true; t.waitFrames = 0; } }

            // ------------------------------------------------------------------ per frame
            void Tick(float dt)
            {
                session.Update(dt);
                // never rebuild the draft panel and the chat in the same frame: UI Toolkit's render chain trips an internal Debug.Assert when the chat's rebuild coincides with the preview first getting a track
                if (session.DraftVersion != shownDraft || (session.DraftSaved ? 1 : 0) != shownSaved) { RenderDraft(); settle = 4; return; }
                if (settle > 0) { settle--; return; }       // and leave the chat alone for a few frames more: the editor's own repaints are not in step with ours
                TickAuth();
                bool busy = session.Busy;
                if (!keyMode)
                {
                    if (session.Version != shownVersion) RenderChat();
                    if (busy != wasBusy) { wasBusy = busy; ApplyBusy(); }
                    if (busy && busyLabel != null) { busyLabel.text = session.StatusText; busyLabel.style.opacity = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 5f); }
                }
            }

            // ------------------------------------------------------------------ left: chat or key panel
            void RenderLeft()
            {
                left.Clear(); chat = null; field = null; keyField = null; busyLabel = null; shownVersion = -1; wasBusy = false;
                if (keyMode || !Ready) { keyMode = true; shownAuth = auth.Version; left.Add(BuildKeyPanel()); return; }
                var top = MK.Row(0, Align.Center, Justify.SpaceBetween); top.style.flexShrink = 0f; top.style.marginBottom = 6f;
                var ttl = MK.Row(0, Align.Center); ttl.style.flexShrink = 1f; ttl.style.minWidth = 0f;
                ttl.Add(MK.Txt("Chat with the designer", 21f, MK.Ink2, 0f, TextAnchor.MiddleLeft));
                var via = MK.Txt(active == DesignerBackend.ClaudeCode ? "via your Claude subscription" : "via your API key", 15f, MK.Sea, 0f, TextAnchor.MiddleLeft, false, false); via.name = "designer-via"; via.style.marginLeft = 10f; ttl.Add(via);
                top.Add(ttl);
                var keyBtn = MK.Btn("Connection", MK.Sea, 15f, OpenConnection, "connection"); keyBtn.style.flexShrink = 0f; top.Add(keyBtn);
                left.Add(top);
                chat = MK.Scroll(6f); chat.style.flexGrow = 1f; chat.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.06f); chat.Radius(14f); chat.contentContainer.style.paddingRight = 10f;
                left.Add(chat);
                inputHost = MK.Col(0, Align.Stretch); inputHost.style.flexShrink = 0f; inputHost.style.marginTop = 10f;
                // the input row: field + Send
                inputRow = MK.Row(0, Align.Stretch);
                inputBox = MK.Div(); inputBox.style.flexGrow = 1f; inputBox.style.flexShrink = 1f; inputBox.style.minWidth = 0f; inputBox.style.flexDirection = FlexDirection.Row; inputBox.style.alignItems = Align.Stretch;
                field = new TextField { multiline = true, name = "designer-input", maxLength = 2000 };
                StyleField(field, 19f, Mathf.Max(54f, MK.MinTouch));
                field.style.maxHeight = 110f;
                field.RegisterCallback<KeyDownEvent>(e =>
                {
                    if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && !e.shiftKey) { e.StopPropagation(); DoSend(field.value); }
                }, TrickleDown.TrickleDown);
                inputBox.Add(field);
                inputBox.MakeNav("chat-input", () => field.Focus(), "none"); inputBox.delegatesFocus = true;
                if (!MK.TouchUi) inputBox.Default();
                inputRow.Add(inputBox);
                sendBtn = MK.Btn("Send", MK.Sun, 24f, () => DoSend(field.value), "send"); sendBtn.style.marginLeft = 10f; sendBtn.style.flexShrink = 0f; inputRow.Add(sendBtn);
                inputHost.Add(inputRow);
                // the busy row: "Thinking..." + Cancel
                busyRow = MK.Row(0, Align.Center, Justify.SpaceBetween); busyRow.style.display = DisplayStyle.None; busyRow.style.minHeight = 54f;
                busyLabel = MK.Txt("Thinking...", 22f, MK.Ink2, 0f, TextAnchor.MiddleLeft); busyLabel.style.flexGrow = 1f; busyRow.Add(busyLabel);
                cancelBtn = MK.Btn("Cancel", MK.Coral, 22f, () => session.Cancel(), "cancel", null, "ui_back"); busyRow.Add(cancelBtn);
                inputHost.Add(busyRow);
                left.Add(inputHost);
                RenderChat(); ApplyBusy(); wasBusy = session.Busy;
            }

            void ApplyBusy()
            {
                bool busy = session.Busy; inputRow.style.display = busy ? DisplayStyle.None : DisplayStyle.Flex; busyRow.style.display = busy ? DisplayStyle.Flex : DisplayStyle.None;
                var nav = sys.nav;
                if (busy) { busyLabel.text = session.StatusText; if (nav.Top != null && nav.Current() == null) nav.Focus(cancelBtn, true); }
                else if (!MK.TouchUi && nav.mode != "pad" && nav.Top != null && (nav.Current() == null || nav.Current() == cancelBtn)) nav.Focus(inputBox, true);
                UpdateButtons();
            }

            void DoSend(string text)
            {
                if (session.Busy) return;
                if (string.IsNullOrWhiteSpace(text)) { MK.Sfx("ui_error"); return; }
                if (!Ready) { keyMode = true; RenderLeft(); Refocus(); return; }
                if (session.Send(text)) { field.value = ""; shownVersion = -1; Tick(0f); }
            }

            void RenderChat()
            {
                if (chat == null) return;
                shownVersion = session.Version; var box = chat.contentContainer; box.Clear();
                if (session.transcript.Count == 0) { BuildEmptyState(box); return; }
                foreach (var l in session.transcript) box.Add(Line(l));
                var sv = chat; Action toEnd = () => sv.scrollOffset = new Vector2(0f, Mathf.Max(0f, sv.contentContainer.layout.height - sv.contentViewport.layout.height));
                sv.schedule.Execute(toEnd).ExecuteLater(30); sv.schedule.Execute(toEnd).ExecuteLater(120);
            }

            void BuildEmptyState(VisualElement box)
            {
                var col = MK.Col(0, Align.Center); col.style.paddingTop = 14f;
                var hi = MK.Title("Let's design a track!", 30f, MK.Coral, 0.08f, 0f); hi.style.marginBottom = 6f; col.Add(hi);
                var t = MK.Txt("Tell the designer what kind of track you want, or change one that exists. Then test drive it and save it.", 18f, MK.Ink2, 0f, TextAnchor.MiddleCenter, true, false); t.style.marginBottom = 12f; t.style.maxWidth = 560f; col.Add(t);
                for (int i = 0; i < Examples.Length; i++)
                {
                    string ex = Examples[i];
                    var b = MK.Btn(ex, i % 2 == 0 ? MK.Paper2 : Color.white, 18f, () => DoSend(ex), "example-" + i); b.style.marginBottom = 8f; b.Popp(); col.Add(b);
                }
                box.Add(col);
            }

            static VisualElement Line(ChatLine l)
            {
                if (l.role == "status")
                {
                    var r = MK.Row(0, Align.Center); r.style.marginBottom = 6f; r.style.marginLeft = 6f;
                    var dot = MK.Div(); dot.style.width = 7f; dot.style.height = 7f; dot.style.backgroundColor = MK.Sea; dot.Radius(7f); dot.style.marginRight = 8f; dot.style.flexShrink = 0f; r.Add(dot);
                    var s = MK.Txt(l.text, 15.5f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); s.style.flexShrink = 1f; r.Add(s); return r;
                }
                bool user = l.role == "user", err = l.role == "error";
                var row = MK.Row(0, Align.FlexStart, user ? Justify.FlexEnd : Justify.FlexStart); row.style.marginBottom = 9f;
                var b = MK.Div(); b.style.maxWidth = new StyleLength(new Length(84f, LengthUnit.Percent)); b.style.flexShrink = 1f;
                b.style.backgroundColor = err ? Hex.Srgb(0xffd9d4) : user ? Hex.Srgb(0xfff0a8) : Color.white; b.Border(2.4f, MK.Ink, 15f); b.style.borderBottomWidth = 4f; b.Pad(6f, 13f, 8f, 13f);
                b.Add(MK.Txt(l.text, 19f, MK.Ink, 0f, TextAnchor.MiddleLeft, true, false));
                row.Add(b); return row;
            }

            // ------------------------------------------------------------------ the brain in use, and the connect panel
            bool Ready { get { return (active == DesignerBackend.ClaudeCode && ClaudeCodeCli.Supported) || (active == DesignerBackend.Api && DesignerKey.Has); } }

            static bool CliInstalled() { try { return ClaudeCodeCli.Locator() != null; } catch (Exception) { return false; } }

            /// <summary>Which brain to start with: the saved choice when it still works; else (nothing chosen) the default rule, which needs to ask Claude Code if it is signed in (so the panel shows "Checking" first).</summary>
            void InitBackend()
            {
                bool sup = ClaudeCodeCli.Supported, located = sup && CliInstalled(); string stored = DesignerBackend.Stored;
                active = null; deciding = false;
                if (located && stored == DesignerBackend.ClaudeCode) active = DesignerBackend.ClaudeCode;
                else if (stored == DesignerBackend.Api && DesignerKey.Has) active = DesignerBackend.Api;
                else if (!located) active = DesignerKey.Has ? DesignerBackend.Api : null;
                else { deciding = true; auth.Refresh(); }
                if (active != null) session.SetBackend(active);
                tab = active == DesignerBackend.Api || !sup ? "api" : active == DesignerBackend.ClaudeCode || located ? "sub" : "api";
            }

            void Choose(string backend, bool remember)
            {
                if (session.Busy) session.Cancel();
                active = backend; deciding = false; session.SetBackend(backend); if (remember) DesignerBackend.Set(backend);
                keyMode = false; RenderLeft(); Refocus();
            }

            void OpenConnection()
            {
                keyMode = true; tab = active == DesignerBackend.Api || !ClaudeCodeCli.Supported ? "api" : active == DesignerBackend.ClaudeCode ? "sub" : tab;
                if (tab == "sub") auth.Refresh();
                RenderLeft(); Refocus();
            }

            /// <summary>Per frame: pump the sign-in helper; settle the default choice when its first answer arrives; redraw the subscription tab when its status changed.</summary>
            void TickAuth()
            {
                auth.Update(Time.unscaledDeltaTime);
                if (deciding && auth.Checked && !auth.Checking)
                {
                    deciding = false; string d = DesignerBackend.Default(true, auth.State == CliState.SignedIn, DesignerKey.Has);
                    if (d != null) Choose(d, false); else { tab = "sub"; RenderLeft(); Refocus(); }
                    return;
                }
                if (keyMode && tab == "sub" && auth.Version != shownAuth) { RenderLeft(); Refocus(); }
            }

            VisualElement BuildKeyPanel()
            {
                var col = MK.Col(0, Align.Stretch); col.style.flexGrow = 1f; col.style.justifyContent = Justify.Center; col.style.paddingLeft = 14f; col.style.paddingRight = 14f;
                var h = MK.Title("Connect Claude", 31f, MK.Coral, 0.08f, 0f, TextAnchor.MiddleLeft); h.style.marginBottom = 8f; col.Add(h);
                bool sup = ClaudeCodeCli.Supported;
                if (sup)
                {
                    var tabs = MK.Row(0, Align.Stretch); tabs.style.marginBottom = 12f;
                    tabs.Add(TabButton("Claude subscription", "sub", "tab-sub", DesignerBackend.ClaudeCode)); tabs.Add(TabButton("API key", "api", "tab-api", DesignerBackend.Api));
                    col.Add(tabs);
                }
                else { var p = MK.Txt("Signing in with a Claude subscription needs the Windows version of the game. Here the designer uses your own Anthropic API key.", 17f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); p.style.marginBottom = 8f; col.Add(p); tab = "api"; }
                if (tab == "sub" && sup) BuildSubscription(col); else BuildApiKey(col);
                return col;
            }

            Button TabButton(string label, string which, string key, string backend)
            {
                bool on = tab == which, inUse = active == backend;
                var b = MK.Btn(label + (inUse ? " (in use)" : ""), on ? MK.Sun : MK.Paper2, 18f, () => { tab = which; if (which == "sub") auth.Refresh(); deciding = false; RenderLeft(); Refocus(); }, key);
                b.style.flexGrow = 1f; b.style.flexBasis = 0f; b.style.marginRight = which == "sub" ? 10f : 0f; if (on) b.Popp(); return b;
            }

            Label Para(VisualElement col, string txt, float mb, float size = 18f, Color? color = null)
            {
                var p = MK.Txt(txt, size, color ?? MK.Ink, 0f, TextAnchor.MiddleLeft, true, false); p.style.marginBottom = mb; col.Add(p); return p;
            }

            static Button Gap(Button b) { b.style.marginRight = 10f; b.style.marginBottom = 6f; return b; }

            // ---- the Claude subscription choice
            void BuildSubscription(VisualElement col)
            {
                string status; Color c = MK.Ink;
                bool installed = auth.State != CliState.NotInstalled;
                if (!auth.Checked || (auth.Checking && auth.State == CliState.Unknown)) status = "Checking Claude Code...";
                else if (auth.LoggingIn) status = "Waiting for you to sign in in your browser...";
                else if (auth.State == CliState.NotInstalled) { status = "Claude Code is not installed on this PC."; c = MK.Red; }
                else if (auth.State == CliState.SignedIn) { status = "Signed in" + (auth.Plan != null ? " with " + auth.Plan : "") + "."; c = MK.Green; }
                else if (auth.State == CliState.SignedOut) { status = "Not signed in yet."; c = MK.Gold; }
                else { status = "Could not check Claude Code's sign-in."; c = MK.Red; }
                var st = Para(col, status, 8f, 22f, c); st.name = "sub-status";
                Para(col, "Uses the Claude Code app's sign-in on this PC: no API key needed. Your messages and track data are sent to Anthropic under your account, and they count against your plan's usage limits.", 10f);
                if (!installed) Para(col, "Install Claude Code from claude.com/claude-code and sign in once, then press Check again.", 10f, 17f, MK.Ink2);
                else if (auth.LoggingIn) Para(col, "A sign-in page opened in your browser. Finish there; this panel carries on by itself.", 10f, 17f, MK.Ink2);
                else if (auth.Detail != null) Para(col, auth.Detail, 10f, 17f, MK.Ink2);
                var row = MK.Row(0, Align.Center); row.style.marginTop = 6f; row.style.flexWrap = Wrap.Wrap;
                bool busyLogin = auth.LoggingIn;
                if (!installed) { row.Add(Gap(MK.Btn("Get Claude Code", MK.Sea, 19f, () => Application.OpenURL(ClaudeCodeCli.InstallUrl), "sub-get"))); row.Add(Gap(MK.Btn("Check again", MK.Leaf, 19f, () => { auth.Refresh(); }, "sub-check"))); }
                else if (busyLogin)
                {
                    row.Add(Gap(MK.Btn("Cancel", MK.Coral, 19f, () => { auth.CancelLogin(); RenderLeft(); Refocus(); }, "sub-cancel", null, "ui_back")));
                    if (auth.LoginUrl != null) { string url = auth.LoginUrl; row.Add(Gap(MK.Btn("Open sign-in page", MK.Sea, 19f, () => Application.OpenURL(url), "sub-open"))); }
                }
                else if (auth.State == CliState.SignedIn)
                {
                    row.Add(Gap(MK.Btn(active == DesignerBackend.ClaudeCode ? "Keep using it" : "Use it", MK.Leaf, 22f, () => Choose(DesignerBackend.ClaudeCode, true), "sub-use")));
                    row.Add(Gap(MK.Btn("Sign in again", MK.Sea, 17f, () => auth.StartLogin(), "sub-signin")));
                }
                else
                {
                    row.Add(Gap(MK.Btn("Sign in", MK.Leaf, 22f, () => auth.StartLogin(), "sub-signin")));
                    row.Add(Gap(MK.Btn("Check again", MK.Sea, 17f, () => { auth.Refresh(); }, "sub-check")));
                }
                if (Ready && !busyLogin) row.Add(Gap(MK.Btn("Back to chat", MK.Sun, 19f, () => { keyMode = false; RenderLeft(); Refocus(); }, "sub-back")));
                col.Add(row);
            }

            // ---- the API key choice
            void BuildApiKey(VisualElement col)
            {
                Action<string, float> para = (txt, mb) => { var p = MK.Txt(txt, 18f, MK.Ink, 0f, TextAnchor.MiddleLeft, true, false); p.style.marginBottom = mb; col.Add(p); };
                para("The designer can use your own Anthropic API key to call the Claude API; you can make one at console.anthropic.com.", 6f);
                para("When you chat, your messages and the track data are sent to Anthropic. The key stays on this device, outside your save file, and is never shown in full.", 10f);
                string src = DesignerKey.Source, key = DesignerKey.Get();
                if (src == "env") para("Using the key from the ANTHROPIC_API_KEY environment variable (ends in " + DesignerKey.Last4(key) + ").", 10f);
                else
                {
                    if (src == "file") para("A key ending in " + DesignerKey.Last4(key) + " is saved on this device. Paste a new one to replace it.", 8f);
                    var line = MK.Row(0, Align.Stretch);
                    keyField = new TextField { name = "designer-key", isPasswordField = true, maxLength = 300 }; keyField.maskChar = '*';
                    StyleField(keyField, 19f, Mathf.Max(46f, MK.MinTouch)); keyField.style.maxHeight = 60f;
                    var kbox = MK.Div(); kbox.style.flexGrow = 1f; kbox.style.minWidth = 0f; kbox.style.flexDirection = FlexDirection.Row; kbox.style.alignItems = Align.Stretch; kbox.Add(keyField);
                    kbox.MakeNav("key-input", () => keyField.Focus(), "none"); kbox.delegatesFocus = true; if (!MK.TouchUi) kbox.Default();
                    keyField.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { e.StopPropagation(); SaveKey(); } }, TrickleDown.TrickleDown);
                    line.Add(kbox);
                    var save = MK.Btn("Save key", MK.Leaf, 22f, SaveKey, "key-save"); save.style.marginLeft = 10f; save.style.flexShrink = 0f; line.Add(save);
                    col.Add(line);
                }
                var row = MK.Row(0, Align.Center); row.style.marginTop = 14f; row.style.flexWrap = Wrap.Wrap;
                var get = MK.Btn("Get a key", MK.Sea, 19f, () => Application.OpenURL("https://console.anthropic.com/settings/keys"), "key-get"); get.style.marginRight = 10f; get.style.marginBottom = 6f; row.Add(get);
                if (src != "none" && active != DesignerBackend.Api) row.Add(Gap(MK.Btn("Use this key", MK.Leaf, 19f, () => Choose(DesignerBackend.Api, true), "key-use")));
                if (src == "file") { var forget = MK.Btn("Forget key", MK.Coral, 19f, () => { DesignerKey.Clear(); MenuSystem.Toast("Key forgotten", "good"); if (active == DesignerBackend.Api) active = null; keyMode = true; RenderLeft(); Refocus(); }, "key-forget"); forget.style.marginRight = 10f; forget.style.marginBottom = 6f; row.Add(forget); }
                if (Ready) { var back = MK.Btn("Back to chat", MK.Sun, 19f, () => { keyMode = false; RenderLeft(); Refocus(); }, "key-back"); back.style.marginBottom = 6f; row.Add(back); }
                col.Add(row);
            }

            void SaveKey()
            {
                if (keyField == null) return;
                if (!DesignerKey.Set(keyField.value)) { MK.Sfx("ui_error"); MenuSystem.Toast("That does not look like an Anthropic key (it starts with sk-ant-)", "warn"); return; }
                keyField.value = ""; MenuSystem.Toast("Key saved", "good"); Choose(DesignerBackend.Api, true);
            }

            // ------------------------------------------------------------------ right: the draft
            void BuildRight()
            {
                thumb = new TrackThumb((TrackDef)null); thumb.style.width = 304f; thumb.style.height = 190f; thumb.style.alignSelf = Align.Center; thumb.Border(2.4f, MK.Ink, 11.2f); thumb.style.flexShrink = 0f;
                thumbEmpty = MK.Col(0, Align.Center); thumbEmpty.Inset(); thumbEmpty.style.justifyContent = Justify.Center; thumbEmpty.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.5f);
                thumbEmpty.Add(MK.Title("No track yet", 22f, Color.white, 0f, 0.08f)); thumb.Add(thumbEmpty);
                right.Add(thumb);
                var sv = MK.Scroll(0f); sv.style.marginTop = 6f; rightBody = sv.contentContainer; right.Add(sv);
                var b1 = MK.Row(0, Align.Stretch); b1.style.flexShrink = 0f; b1.style.marginTop = 8f;
                testBtn = MK.Btn("Test drive", MK.Leaf, 22f, TestDrive, "test-drive"); testBtn.style.flexGrow = 1f; testBtn.style.marginRight = 8f;
                saveBtn = MK.Btn("Save", MK.Sun, 22f, SaveTrack, "save"); saveBtn.style.flexGrow = 1f;
                b1.Add(testBtn); b1.Add(saveBtn); right.Add(b1);
                var b2 = MK.Row(0, Align.Stretch); b2.style.flexShrink = 0f; b2.style.marginTop = 8f;
                var nw = MK.Btn("New", MK.Coral, 20f, NewTrack, "new"); nw.style.flexGrow = 1f; nw.style.marginRight = 8f;
                var mine = MK.Btn("My tracks", MK.Sea, 20f, ShowTracks, "my-tracks"); mine.style.flexGrow = 1f;
                b2.Add(nw); b2.Add(mine); right.Add(b2);
                RenderDraft();
            }

            static void SetOn(Button b, bool on) { var ni = MK.Info(b); if (ni != null) ni.disabled = !on; b.EnableInClassList("dim", !on); }
            void UpdateButtons() { if (testBtn == null) return; SetOn(testBtn, session.DraftOk && !session.Busy); SetOn(saveBtn, session.draft != null && !session.Busy); }

            void RenderDraft()
            {
                shownDraft = session.DraftVersion; shownSaved = session.DraftSaved ? 1 : 0;
                var def = session.draft; var rep = session.draftReport;
                thumb.SetDef(def); if (def == null) { if (thumbEmpty.parent == null) thumb.Add(thumbEmpty); } else thumbEmpty.RemoveFromHierarchy();
                rightBody.Clear();
                if (def == null)
                {
                    var t = MK.Txt("Ask the designer for a track and it shows up here, ready to test drive and save.", 17f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); t.style.marginTop = 8f; rightBody.Add(t);
                    UpdateButtons(); return;
                }
                var pal = ThemePals.Get(def.theme);
                var name = MK.Title(def.name, 29f, MK.Coral, 0.08f, 0f, TextAnchor.MiddleLeft); name.style.marginTop = 4f; rightBody.Add(name);
                var chips = MK.Row(); chips.style.flexWrap = Wrap.Wrap; chips.Add(MK.Chip(pal.name, pal.accent, 13.6f));
                if (session.DraftSaved) { var sc = MK.Chip("Saved", MK.Sea, 13.6f, false, true); sc.style.marginLeft = 6f; chips.Add(sc); }
                rightBody.Add(chips);
                var rows = MK.Col(0, Align.Stretch); rows.style.marginTop = 6f;
                Action<string, string, Color> add = (l, val, c) =>
                {
                    var r = MK.Row(0, Align.Center, Justify.SpaceBetween); r.style.borderTopWidth = 1.6f; r.style.borderTopColor = MK.Dash; r.style.paddingTop = 2f; r.style.paddingBottom = 1f;
                    r.Add(MK.Txt(l, 16.5f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, false)); var v = MK.Txt(val, 16.5f, c); v.style.flexShrink = 1f; r.Add(v); rows.Add(r);
                };
                if (rep != null)
                {
                    add("Lap length", Fmt.Coins(Mathf.RoundToInt(rep.length)) + " m", MK.Ink);
                    add("AI lap time", rep.simulated ? Fmt.Time(rep.aiLapSeconds) : "not checked", MK.Ink);
                    int e = rep.ErrorCount, w = rep.WarningCount;
                    add("Check", e + (e == 1 ? " error, " : " errors, ") + w + (w == 1 ? " warning" : " warnings"), e > 0 ? MK.Red : w > 0 ? MK.Gold : MK.Green);
                }
                else add("Check", "not run", MK.Ink2);
                rightBody.Add(rows);
                if (rep != null)
                {
                    int shown = 0;
                    foreach (int pass in new[] { 0, 1 })
                        foreach (var i in rep.issues)
                        {
                            bool isErr = i.severity == "error"; if ((pass == 0) != isErr || shown >= 3) continue; shown++;
                            string m = i.message ?? ""; if (m.Length > 110) m = m.Substring(0, 107) + "...";
                            var t = MK.Txt((isErr ? "Error: " : "Note: ") + m, 14.5f, isErr ? MK.Red : MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); t.style.marginTop = 3f; rightBody.Add(t);
                        }
                }
                UpdateButtons();
            }

            void TestDrive()
            {
                if (!session.DraftOk) { MK.Sfx("ui_error"); MenuSystem.Toast("There is no valid track to drive yet", "warn"); return; }
                string err; if (!session.SaveDraft(out err)) { MK.Sfx("ui_error"); MenuSystem.Toast("Could not save the track: " + err, "warn"); return; }
                sys.meta.draft.mode = "quick"; sys.meta.StartQuick(session.draft.id, 1, null, "designer");
            }

            void SaveTrack()
            {
                if (session.draft == null) { MK.Sfx("ui_error"); return; }
                string err;
                if (session.SaveDraft(out err)) { MK.Sfx("ui_buy"); MenuSystem.Toast("Saved " + session.draft.name + " - find it in Quick Race", "good"); }
                else { MK.Sfx("ui_error"); MenuSystem.Toast("Could not save: " + err, "warn"); }
            }

            void NewTrack()
            {
                if (!session.HasConversation) { session.Reset(); RenderAll(); return; }
                MenuSystem.Confirm("Start a new track?", "The chat and the current draft will be cleared. Tracks you saved are kept.", ok => { if (ok) { session.Reset(); RenderAll(); } }, "Start new", "Keep it", true);
            }

            void RenderAll() { keyMode = !Ready; RenderLeft(); RenderDraft(); Refocus(); }

            void OpenFrom(TrackDef def)
            {
                Action go = () => { session.StartFrom(def); RenderAll(); };
                if (!session.HasConversation) { go(); return; }
                MenuSystem.Confirm("Open " + def.name + "?", "The current chat and draft will be replaced. Tracks you saved are kept.", ok => { if (ok) go(); }, "Open it", "Keep working", false, true);
            }

            // ------------------------------------------------------------------ overlay: my tracks + built-ins
            void ShowTracks()
            {
                if (closeOverlay != null) return;
                var layer = new ScaledLayer(g.ui, "designer-tracks"); NavLayer nl = null; bool closed = false;
                Action close = null;
                close = () =>
                {
                    if (closed) return; closed = true; closeOverlay = null; sys.nav.Remove(nl); layer.Remove();
                };
                closeOverlay = close;
                var dim = MK.Div(); dim.Inset(); dim.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.55f); dim.pickingMode = PickingMode.Position; layer.root.Insert(0, dim);
                var wrap = MK.Div(); wrap.Inset(); wrap.style.alignItems = Align.Center; wrap.style.justifyContent = Justify.Center; wrap.pickingMode = PickingMode.Ignore;
                var card = MK.Panel(); card.style.width = 900f; card.style.maxWidth = new StyleLength(new Length(94f, LengthUnit.Percent)); card.style.maxHeight = new StyleLength(new Length(92f, LengthUnit.Percent)); card.Pad(14f, 20f, 18f, 20f); card.Tilt(-0.5f);
                card.Add(MK.Title("My tracks", 32f, MK.Coral, 0.08f, 0f));
                var sv = MK.Scroll(4f); sv.style.flexGrow = 1f; sv.style.flexShrink = 1f; sv.style.marginTop = 6f; card.Add(sv);
                var foot = MK.Row(0, Align.Center, Justify.Center); foot.style.marginTop = 10f; foot.style.flexShrink = 0f;
                var closeBtn = MK.Btn("Close", MK.Sea, 22f, close, "tracks-close", null, "ui_back"); foot.Add(closeBtn); card.Add(foot);
                wrap.Add(card); layer.content.Add(wrap);
                Action fill = null;
                fill = () =>
                {
                    var box = sv.contentContainer; box.Clear();
                    box.Add(MK.Txt("Your tracks", 22f, MK.Ink2, 0f, TextAnchor.MiddleLeft));
                    var ids = CustomTracks.UserIds;
                    if (ids.Count == 0) { var none = MK.Txt("Nothing saved yet. Ask the designer for a track, then press Save.", 17f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); none.style.marginTop = 4f; none.style.marginBottom = 6f; box.Add(none); }
                    foreach (var id in new List<string>(ids))
                    {
                        var info = TrackRegistry.Info(id); if (info == null) continue; string tid = id, tname = info.name;
                        var r = MK.Row(0, Align.Center); r.style.borderTopWidth = 1.6f; r.style.borderTopColor = MK.Dash; r.style.paddingTop = 5f; r.style.paddingBottom = 4f;
                        var nm = MK.Txt(info.name, 21f, MK.Ink, 0f, TextAnchor.MiddleLeft); nm.style.flexGrow = 1f; nm.style.flexShrink = 1f; r.Add(nm);
                        var pal = ThemePals.Get(info.theme); var chip = MK.Chip(pal.name, pal.accent, 13.6f); chip.style.marginRight = 10f; r.Add(chip);
                        var open = MK.Btn("Open", MK.Leaf, 18f, () => { var def = TrackRegistry.Get(tid); close(); OpenFrom(def); }, "open-" + id); open.style.marginRight = 8f; r.Add(open);
                        var del = MK.Btn("Delete", MK.Coral, 18f, () => MenuSystem.Confirm("Delete " + tname + "?", "The track file is removed from this device.", ok => { if (ok) { CustomTracks.Delete(tid); MenuSystem.Toast("Deleted " + tname, "good"); fill(); } }, "Delete", "Keep it", true), "delete-" + id); r.Add(del);
                        box.Add(r);
                    }
                    var h2 = MK.Txt("Start from a built-in track", 22f, MK.Ink2, 0f, TextAnchor.MiddleLeft); h2.style.marginTop = 12f; h2.style.marginBottom = 6f; box.Add(h2);
                    var cells = new List<VisualElement>();
                    foreach (var t in TrackRegistry.List)
                    {
                        if (!TrackRegistry.IsBuiltIn(t.id) || !TrackRegistry.Has(t.id)) continue; string tid = t.id;
                        var b = MK.Btn(t.name, Color.white, 16f, () => { var def = TrackRegistry.Get(tid); close(); OpenFrom(def); }, "built-" + t.id); b.style.marginRight = 0f; cells.Add(b);
                    }
                    box.Add(MK2.Grid(cells, 3, 10f, 8f));
                };
                fill();
                layer.root.BringToFront();
                nl = sys.nav.Push(layer.root, close, null, null, false, true);
                MK.Sfx("ui_move", 0.5f);
            }
        }
    }
}
