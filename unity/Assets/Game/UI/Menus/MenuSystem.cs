// MenuSystem: registers every menu screen with the Game and owns the shared pieces (navigation, meta flow, toast layer, 3D backdrop control).
//
//   MenuSystem.Register(game)           called by Game's constructor (replaces the milestone-1 title / pause screens)
//   MenuSystem.Tick(game, dt)           called by Game.Update every frame; returns true when a menu layer (pause menu, results panel, ...) owns the keys
//   MenuSystem.Instance.meta            the Meta flow object (game.meta in the web game): startQuick / startTimeTrial / startCup / startNextCupRace / quitCup
//   MenuSystem.Toast(text, kind) / MenuSystem.Confirm(...)
// Screens: title, mode, settings, tracks (quick + time trial), select, garage, cups, tier, cupIntro, cupStandings, cupPodium, paused.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    /// <summary>Per-screen subscriptions (disposed when the screen hides).</summary>
    public sealed class ScreenCtx
    {
        readonly List<Action> unsubs = new List<Action>();
        /// <summary>Logical canvas size (1 em = 16 px) of the screen being built.</summary>
        public Vector2 canvas = new Vector2(1280f, 720f);
        public void On(string ev, Action<EvData> fn) { unsubs.Add(Events.Bus.On(ev, fn)); }
        public void Own(Action undo) { unsubs.Add(undo); }
        public void OnMode(Action<string> fn) { var nav = MenuNav.I; if (nav == null) return; nav.ModeChanged += fn; unsubs.Add(() => nav.ModeChanged -= fn); }
        public void Dispose() { foreach (var u in unsubs) u(); unsubs.Clear(); }
    }

    public sealed class BackdropCfg
    {
        public string mode = "diorama"; public float x = 0.5f, y = 0.5f, zoom = 1f; public string focus = "kart"; public bool hero = true;
        public string kartId, driverId; public VisualElement slot;
        public static BackdropCfg Plain { get { return new BackdropCfg { hero = false }; } }
    }

    public sealed class ScreenInst
    {
        public VisualElement el; public Action onBack; public Action<int> onTab; public Action<string> onAlt; public Action dispose;
        public BackdropCfg backdrop; public bool keepBackdrop; public string music = "menu"; public bool escIgnore;
        /// <summary>Optional per-frame hook (dt = seconds) while the screen is up and no race is running (the Track Designer pumps its API requests here).</summary>
        public Action<float> update;
    }

    public sealed class MenuArgs { public string mode, next, from, tab; }

    public delegate ScreenInst ScreenBuilder(Game g, MenuArgs args, ScreenCtx ctx);

    /// <summary>One registered menu screen (the web's defineScreen).</summary>
    public sealed class MenuScreen : IGameScreen, IUpdatableScreen
    {
        public readonly string name; readonly ScreenBuilder build; ScaledLayer layer; ScreenInst inst; ScreenCtx ctx; NavLayer nav;
        static readonly Dictionary<string, string> memory = new Dictionary<string, string>();
        public ScreenInst Instance { get { return inst; } }
        public ScaledLayer Layer { get { return layer; } }

        public MenuScreen(string name, ScreenBuilder build) { this.name = name; this.build = build; }

        public void Show(Game g, object data)
        {
            Hide(g);
            var sys = MenuSystem.Instance;
            ctx = new ScreenCtx();
            layer = new ScaledLayer(g.ui, "screen-" + name); ctx.canvas = layer.logicalSize;
            inst = build(g, data as MenuArgs ?? new MenuArgs(), ctx);
            var el = inst.el; el.AddToClassList("menu");
            el.style.position = Position.Absolute; el.style.left = 0; el.style.top = 0; el.style.right = 0; el.style.bottom = 0;
            el.style.flexDirection = FlexDirection.Column; el.style.paddingTop = 20.8f; el.style.paddingRight = 35.2f; el.style.paddingBottom = 17.6f; el.style.paddingLeft = 35.2f;
            el.pickingMode = PickingMode.Ignore;
            layer.content.Add(el);
            int pi = 0; el.Query<VisualElement>(className: "pop").ForEach(p => Anim.Pop(p, pi++));
            nav = sys.nav.Push(layer.root, inst.onBack, inst.onTab, inst.onAlt, inst.escIgnore);
            // focus: the remembered element of this screen, else the declared default (done by MenuNav once the layout exists)
            string want; if (memory.TryGetValue(name, out want)) nav.wantKey = want;
            nav.pendingFocus = true;
            if (!inst.keepBackdrop) sys.SetBackdrop(inst.backdrop ?? BackdropCfg.Plain);
            if (inst.music != null) { try { GameAudio.PlayMusic(inst.music); } catch (Exception) { /* optional */ } }
        }

        public void Hide(Game g)
        {
            if (inst == null) return;
            var sys = MenuSystem.Instance;
            var cur = sys.nav.Current(nav); var ni = cur != null ? cur.userData as NavInfo : null;
            if (ni != null && ni.key != null) memory[name] = ni.key;
            sys.nav.Remove(nav); nav = null;
            ctx.Dispose(); ctx = null;
            try { if (inst.dispose != null) inst.dispose(); } catch (Exception e) { Debug.LogError(e); }
            layer.Remove(); layer = null; inst = null;
        }

        public void Update(Game g, float dt) { if (inst != null && inst.update != null) inst.update(dt); }
        public static void ForgetFocus(string n = null) { if (n != null) memory.Remove(n); else memory.Clear(); }
    }

    public sealed class MenuSystem
    {
        public static MenuSystem Instance;
        public readonly Game game; public readonly MenuNav nav; public readonly Meta meta;
        public ScaledLayer toastLayer;
        readonly Dictionary<string, MenuScreen> screens = new Dictionary<string, MenuScreen>();
        public static Rect? SafeAreaOverride;

        /// <summary>Screen safe area in screen pixels (origin bottom-left). -notch debug option simulates a camera cut-out.</summary>
        public static Rect SafeAreaPx()
        {
            if (SafeAreaOverride.HasValue) return SafeAreaOverride.Value;
            return SafeArea.Current();
        }

        public static bool CapturesInput { get { return Instance != null && Instance.nav.Active; } }

        MenuSystem(Game g)
        {
            game = g; MK.TouchUi = Application.isMobilePlatform || LaunchOptions.Current.touch || LaunchOptions.Current.slider || GameInput.IsTouchDevice;
            nav = new MenuNav(); meta = new Meta(g);
        }

        public static void Register(Game g)
        {
            if (Instance != null) { try { Instance.meta.Dispose(); } catch (Exception) { /* previous game */ } }
            var sys = new MenuSystem(g); Instance = sys;
            MK.Sheet = Resources.Load<StyleSheet>("DriftwoodMenus");
            if (MK.Sheet == null) Debug.LogError("DriftwoodMenus.uss missing from Resources");
            else g.ui.styleSheets.Add(MK.Sheet);
            var tr = ScreenCatalog.All(sys);
            foreach (var kv in tr) { sys.screens[kv.Key] = kv.Value; g.RegisterScreen(kv.Key, kv.Value); }
            g.RegisterScreen("paused", new PauseMenu());
            // pointer type -> nav mode (touch hides the keyboard hints and the hover focus)
            g.ui.RegisterCallback<PointerDownEvent>(e => sys.nav.SetMode(e.pointerType == PointerType.touch ? "touch" : "mouse"), TrickleDown.TrickleDown);
            g.ui.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerType == PointerType.mouse && sys.nav.mode != "mouse") sys.nav.SetMode("mouse"); }, TrickleDown.TrickleDown);
            sys.toastLayer = new ScaledLayer(g.ui, "toasts");
        }

        /// <summary>Called by Game.Update each frame (before the race branch). Returns whether menus owned the input at the START of the frame.</summary>
        public static bool Tick(Game g, float dt)
        {
            var s = Instance; if (s == null || s.game != g) return false;
            bool captured = s.nav.Active;
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Anim.Tick(udt);
            s.nav.Update(udt);
            if (s.toastLayer != null && s.toastLayer.root.parent != null && s.toastLayer.root.parent.IndexOf(s.toastLayer.root) != s.toastLayer.root.parent.childCount - 1) s.toastLayer.root.BringToFront();
            s.meta.Tick(udt); Portraits.Tick();
            return captured;
        }

        public MenuScreen ScreenByName(string n) { MenuScreen s; return screens.TryGetValue(n, out s) ? s : null; }

        // ------------------------------------------------------------------ backdrop
        public void SetBackdrop(BackdropCfg cfg)
        {
            var g = game;
            if (g.backdrop == null) g.backdrop = new MenuBackdrop(g.camera);
            var bd = g.backdrop;
            bd.Show(cfg.mode); bd.SetHero(cfg.hero); bd.slot = cfg.slot; bd.panelRoot = g.ui;
            if (cfg.mode != "podium") bd.SetKart(cfg.kartId ?? Save.Instance.selectedKart, cfg.driverId ?? Save.Instance.selectedDriver);
            bd.SetView(cfg.x, cfg.y, cfg.zoom, cfg.focus);
        }

        // ------------------------------------------------------------------ toast + confirm
        public static void Toast(string text, string kind = "")
        {
            var s = Instance; if (s == null) return;
            var l = s.toastLayer; if (l == null) return;
            var t = MK.Div(); t.style.position = Position.Absolute; t.style.left = 0; t.style.right = 0; t.style.bottom = new StyleLength(new Length(12f, LengthUnit.Percent)); t.style.alignItems = Align.Center;
            var card = MK.Div(); card.style.backgroundColor = kind == "good" ? Hex.Srgb(0xc6f5dc) : kind == "warn" ? Hex.Srgb(0xffd9d4) : MK.Paper; card.Border(3.2f, MK.Ink, 16f); card.style.borderBottomWidth = 3.2f + 3.2f;
            card.Pad(5.6f, 17.6f, 7.2f, 17.6f); card.Tilt(-1f); card.Add(MK.Txt(text, 20f, MK.Ink)); t.Add(card);
            l.content.Add(t); l.root.BringToFront();
            Anim.Add(0.35f, k => { t.style.opacity = Mathf.Clamp01(k * 3f); t.style.translate = new Translate(0f, 19f * (1f - k)); float sc = Mathf.LerpUnclamped(0.8f, 1f, k); t.style.scale = new Scale(new Vector3(sc, sc, 1f)); }, 0f, Anim.BackOut);
            Anim.Add(0.4f, k => { t.style.opacity = 1f - k; t.style.translate = new Translate(0f, 10f * k); }, 1.7f, Anim.Linear, () => t.RemoveFromHierarchy());
        }

        /// <summary>Modal yes / no dialog on its own navigation layer; callback receives the choice.</summary>
        public static void Confirm(string title, string text, Action<bool> cb, string yes = "Yes", string no = "Cancel", bool danger = false, bool defaultYes = false)
        {
            var s = Instance; if (s == null) { cb(false); return; }
            var layer = new ScaledLayer(s.game.ui, "confirm");
            NavLayer nl = null; bool closed = false; var back = layer.root;
            Action<bool> close = v =>
            {
                if (closed) return; closed = true; s.nav.Remove(nl);
                Anim.Add(0.18f, k => back.style.opacity = 1f - k, 0f, Anim.Linear, () => layer.Remove());
                cb(v);
            };
            var dim = MK.Div(); dim.Inset(); dim.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.55f); dim.pickingMode = PickingMode.Position; layer.root.Insert(0, dim);
            var wrap = MK.Div(); wrap.Inset(); wrap.style.alignItems = Align.Center; wrap.style.justifyContent = Justify.Center; wrap.pickingMode = PickingMode.Position;
            var card = MK.Panel(); card.style.width = 480f; card.style.maxWidth = new StyleLength(new Length(92f, LengthUnit.Percent)); card.Pad(20.8f, 25.6f, 24f, 25.6f); card.style.alignItems = Align.Center; card.Tilt(-0.8f);
            var h = MK.Title(title, 32f, MK.Coral, 0.08f, 0f); h.style.marginBottom = 9.6f; card.Add(h);
            var p = MK.Txt(text, 18.4f, MK.Ink2, 0f, TextAnchor.MiddleCenter, true); p.style.marginBottom = 16f; card.Add(p);
            var btns = MK.Row(); btns.style.justifyContent = Justify.Center;
            var yesB = MK.Btn(yes, danger ? MK.Coral : MK.Leaf, 24f, () => close(true), "confirm-yes", null, "ui_select");
            var noB = MK.Btn(no, MK.Sea, 24f, () => close(false), "confirm-no", null, "ui_back");
            noB.style.marginRight = 14f;
            if (defaultYes) yesB.Default(); else noB.Default();
            btns.Add(noB); btns.Add(yesB); card.Add(btns); wrap.Add(card); layer.content.Add(wrap);
            layer.root.BringToFront();
            Anim.Add(0.45f, k => { float sc = Mathf.LerpUnclamped(0.6f, 1f, k); card.style.scale = new Scale(new Vector3(sc, sc, 1f)); card.style.opacity = Mathf.Clamp01(k * 3f); }, 0f, Anim.BackOut);
            nl = s.nav.Push(layer.root, () => close(false), null, null, false, true);
            MK.Sfx("ui_move", 0.5f);
        }

        // ------------------------------------------------------------------ results panel (hooked into HudHandlers.renderResults)
        public static void RenderResults(Game g, RaceResults res, VisualElement host) { ResultsPanel.Render(g, res, host); }
    }
}
