// In-race HUD (UI Toolkit; look ported from styles/ui.css, behaviour from src/ui/hud.js). Created by Game for each race.
//   var hud = new HudView(root, handlers);  hud.Attach(race);  hud.Update(dt) each frame;  hud.Dispose()
//
// EXTENSION POINTS for the item HUD (milestone 3) and other modules:
//   hud.itemSlot        the item box VisualElement (top-left); hud.itemIcon its content label; hud.itemRenderer = (kart, slot) => ...  draws real icons
//   hud.root            full-screen overlay (inside the safe area): add absolutely positioned child elements
//   hud.AddModule(IHudModule)   Attach(hud, race) / Update(dt) / Dispose() - e.g. the ability button, item warnings, sand / ink overlays
//   hud.Toast(text, kind) / hud.Banner(...)  one-line messages
// Layout adapts to touch / tilt play (compact: position badge moves to the top, speed hides, tilt indicator shows).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.UI
{
    public interface IHudModule { void Attach(HudView hud, Race race); void Update(float dt); void Dispose(); }

    public sealed class HudHandlers { public Action onAgain, onMenu; public Action<RaceResults, VisualElement> renderResults; }

    public sealed class HudView : IDisposable
    {
        public readonly VisualElement root; public readonly HudHandlers handlers;
        public VisualElement itemSlot; public Label itemIcon; public Action<Kart, VisualElement> itemRenderer;
        public Race race; readonly List<Action> unsubs = new List<Action>(); readonly List<IHudModule> modules = new List<IHudModule>();
        readonly VisualElement host;
        Label lapL, timeL, posN, posOf, speedN, coinN, countL, wrongL, toastL, bannerTitle, bannerSub, bannerSkip, tiltLabel;
        VisualElement coinsBox, posBox, speedBox, speedBar, bannerBox, fade, results, tiltBar, tiltMark, topBox, mapBox;
        MinimapView minimap; bool compact;
        // animations
        float countT = -1f, toastT = -1f, coinPop = 1f, posPop = 1f, fadeTarget; float fadeCur; float bannerT = -1f;
        int lastPos, lastLap = -1, lastCentis = -1, lastCount = -1, lastKmh = -1; float lastBar = -1f; string lastItem; string toastKind = "";
        float resultsShownAt = -1f;

        public HudView(VisualElement panelRoot, HudHandlers handlers)
        {
            this.handlers = handlers ?? new HudHandlers();
            host = new VisualElement { name = "hud-host", pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute; host.style.left = 0; host.style.top = 0; host.style.right = 0; host.style.bottom = 0;
            panelRoot.Add(host);
            root = new VisualElement { name = "hud", pickingMode = PickingMode.Ignore };
            root.style.position = Position.Absolute; root.style.left = 0; root.style.top = 0; root.style.right = 0; root.style.bottom = 0;
            host.Add(root);
            Build();
            host.RegisterCallback<GeometryChangedEvent>(e => ApplySafeArea());
        }

        void ApplySafeArea() { SafeArea.Apply(host, root); }

        void Build()
        {
            // item slot
            itemSlot = Ui.Sticker(18f).Abs(18f, 18f).Size(92f, 92f).Rot(-3f);
            itemSlot.style.alignItems = Align.Center; itemSlot.style.justifyContent = Justify.Center;
            itemIcon = Ui.Text("?", 40f, Hex.Srgb(0x9aa7b8)); itemSlot.Add(itemIcon);
            var itemLabel = Ui.Text("ITEM", 12f, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.6f)); itemSlot.Add(itemLabel);
            root.Add(itemSlot);
            // coins
            coinsBox = Ui.Sticker(18f).Abs(28f, 124f).Rot(2f); coinsBox.style.flexDirection = FlexDirection.Row; coinsBox.style.alignItems = Align.Center; coinsBox.Pad(3f, 14f, 3f, 10f);
            var coinIco = Ui.Box().Size(22f, 22f).Border(3f, Ui.Ink, 11f); coinIco.style.backgroundColor = Hex.Srgb(0xffc72c); coinIco.style.marginRight = 8f; coinsBox.Add(coinIco);
            coinN = Ui.Text("0", 24f, Ui.Ink); coinsBox.Add(coinN); root.Add(coinsBox);
            // lap / time
            topBox = Ui.Sticker(18f).Abs(null, 14f).Size(200f, 66f).Rot(-1f); topBox.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); topBox.style.marginLeft = -100f;
            topBox.style.alignItems = Align.Center; topBox.style.justifyContent = Justify.Center;
            lapL = Ui.Text("LAP 1/3", 26f, Ui.Ink); timeL = Ui.Text("0:00.00", 22f, Ui.Muted); topBox.Add(lapL); topBox.Add(timeL); root.Add(topBox);
            // minimap
            mapBox = Ui.Box().Abs(null, 16f, 16f).Size(168f, 168f).Border(4f, Ui.Ink, 22f); mapBox.style.backgroundColor = new Color(1f, 0.97f, 0.88f, 0.82f); mapBox.style.borderBottomWidth = 8f; root.Add(mapBox);
            // position
            posBox = Ui.Sticker(18f).Abs(22f, null, null, 24f).Rot(-2f); posBox.style.flexDirection = FlexDirection.Row; posBox.style.alignItems = Align.Center; posBox.Pad(0f, 22f, 4f, 18f);
            posN = Ui.Text("8TH", 70f, Ui.Coral, true, 3f); posOf = Ui.Text("/ 8", 26f, Ui.Muted); posOf.style.marginLeft = 8f; posBox.Add(posN); posBox.Add(posOf); root.Add(posBox);
            // speed
            speedBox = Ui.Sticker(18f).Abs(null, null, 22f, 26f).Rot(1.5f); speedBox.style.minWidth = 170f; speedBox.style.alignItems = Align.FlexEnd; speedBox.Pad(4f, 20f, 8f, 20f);
            var row = Ui.Box(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.FlexEnd;
            speedN = Ui.Text("0", 54f, Ui.Ink); var kmh = Ui.Text("km/h", 18f, Ui.Muted); kmh.style.marginLeft = 6f; kmh.style.marginBottom = 8f; row.Add(speedN); row.Add(kmh);
            speedBox.Add(row);
            var barBg = Ui.Box().Size(130f, 10f).Border(3f, Ui.Ink, 6f); barBg.style.backgroundColor = Hex.Srgb(0xd9d2bd); barBg.style.overflow = Overflow.Hidden;
            speedBar = Ui.Box(); speedBar.style.height = 10f; speedBar.style.width = new StyleLength(new Length(0f, LengthUnit.Percent)); speedBar.style.backgroundColor = Hex.Srgb(0x35d07f);
            barBg.Add(speedBar); speedBox.Add(barBg); root.Add(speedBox);
            // tilt indicator (bottom centre)
            var tilt = Ui.Box().Abs(null, null, null, 18f).Size(240f, 46f); tilt.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); tilt.style.marginLeft = -120f; tilt.style.alignItems = Align.Center;
            tiltLabel = Ui.Text("TILT TO STEER", 13f, Color.white, true, 2f); tilt.Add(tiltLabel);
            tiltBar = Ui.Box().Size(200f, 14f).Border(3f, Ui.Ink, 8f); tiltBar.style.backgroundColor = new Color(1f, 0.97f, 0.88f, 0.85f); tiltBar.style.marginTop = 4f;
            var tick = Ui.Box().Abs(null, 0f).Size(3f, 8f); tick.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); tick.style.backgroundColor = Ui.Ink; tiltBar.Add(tick);
            tiltMark = Ui.Box().Abs(null, -4f).Size(18f, 18f).Border(3f, Ui.Ink, 9f); tiltMark.style.backgroundColor = Ui.Sun; tiltMark.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); tiltMark.style.marginLeft = -9f; tiltBar.Add(tiltMark);
            tilt.Add(tiltBar); tilt.style.display = DisplayStyle.None; tilt.name = "tilt"; root.Add(tilt);
            // countdown / wrong way / toast / banner
            countL = Ui.Text("", 190f, Ui.Sun, true, 8f).Abs(null, null); countL.style.left = 0; countL.style.right = 0; countL.style.top = new StyleLength(new Length(14f, LengthUnit.Percent)); countL.style.opacity = 0f; root.Add(countL);
            wrongL = Ui.Text("WRONG WAY!", 46f, Color.white, true, 2f).Abs(null, null); wrongL.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); wrongL.style.marginLeft = -170f; wrongL.style.top = new StyleLength(new Length(22f, LengthUnit.Percent));
            wrongL.style.backgroundColor = Ui.Coral; wrongL.Border(5f, Ui.Ink, 18f); wrongL.Pad(2f, 30f, 6f, 30f); wrongL.Rot(-2f); wrongL.style.display = DisplayStyle.None; root.Add(wrongL);
            toastL = Ui.Text("", 56f, Color.white, true, 7f).Abs(null, null); toastL.style.left = 0; toastL.style.right = 0; toastL.style.top = new StyleLength(new Length(33f, LengthUnit.Percent)); toastL.style.opacity = 0f; root.Add(toastL);
            bannerBox = Ui.Box().Abs(null, null); bannerBox.style.left = 0; bannerBox.style.right = 0; bannerBox.style.top = new StyleLength(new Length(30f, LengthUnit.Percent)); bannerBox.style.alignItems = Align.Center; bannerBox.style.opacity = 0f;
            bannerTitle = Ui.Text("FINISH!", 120f, Ui.Sun, true, 8f); bannerSub = Ui.Text("", 44f, Color.white, true, 6f); bannerBox.Add(bannerTitle); bannerBox.Add(bannerSub);
            bannerSkip = Ui.Text("", 22f, Color.white, true, 3f); bannerSkip.name = "finish-skip"; bannerSkip.style.marginTop = 10f; bannerBox.Add(bannerSkip); root.Add(bannerBox);
            // fade + results
            fade = Ui.Box().Abs(0f, 0f, 0f, 0f); fade.style.backgroundColor = Color.black; fade.style.opacity = 0f; root.Add(fade);
            results = Ui.Box().Abs(0f, 0f, 0f, 0f); results.style.backgroundColor = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.45f); results.style.alignItems = Align.Center; results.style.justifyContent = Justify.Center;
            results.style.display = DisplayStyle.None; results.pickingMode = PickingMode.Position; root.Add(results);
        }

        public void AddModule(IHudModule m) { modules.Add(m); if (race != null) m.Attach(this, race); }

        public void SetCompact(bool on)
        {
            compact = on;
            speedBox.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            if (on) { posBox.style.left = 204f; posBox.style.bottom = StyleKeyword.Auto; posBox.style.top = 14f; posN.style.fontSize = 38f; posOf.style.fontSize = 15f; posBox.Pad(0f, 12f, 3f, 10f); }
            else { posBox.style.left = 22f; posBox.style.top = StyleKeyword.Auto; posBox.style.bottom = 24f; posN.style.fontSize = 70f; posOf.style.fontSize = 26f; posBox.Pad(0f, 22f, 4f, 18f); }
        }

        /// <summary>Show / hide the position badge (time trial is solo: "1ST / 1" is meaningless).</summary>
        public void SetPositionVisible(bool on) { posBox.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        public void ShowTilt(bool on) { ShowSteer(on ? ControlScheme.Tilt : ControlScheme.KeyboardPad); }

        /// <summary>The steering indicator (bottom centre): "TILT TO STEER" on the tilt scheme, "STEER" for the arrow buttons (shows how far a tap / hold
        /// has turned); hidden for the slider (its knob shows it) and keys / pad.</summary>
        public void ShowSteer(ControlScheme scheme)
        {
            bool on = scheme == ControlScheme.Tilt || scheme == ControlScheme.Touch;
            root.Q("tilt").style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) tiltLabel.text = scheme == ControlScheme.Tilt ? "TILT TO STEER" : "STEER";
            if (!on) SetTiltValue(0f);
        }

        public void Attach(Race race)
        {
            this.race = race;
            minimap = new MinimapView(race.track, 160f); minimap.SetRace(race); minimap.style.marginLeft = 0; mapBox.Add(minimap);
            minimap.style.position = Position.Absolute; minimap.style.left = 4f; minimap.style.top = 4f;
            Func<string, Action<EvData>, Action> on = (n, fn) => Events.Bus.On(n, d => { if (d.race == race) fn(d); });
            unsubs.Add(on("countdown", d => ShowCount(d.n.ToString(), Ui.Sun, 190f)));
            unsubs.Add(on("go", d => ShowCount("GO!", Hex.Srgb(0x7cff6b), 220f)));
            unsubs.Add(on("lap", d => { if (!d.racer.isPlayer) return; if (d.racer.lapsDone < race.laps) Toast(d.final ? "FINAL LAP!" : "LAP " + (d.racer.lapsDone + 1), d.final ? "gold" : ""); }));
            unsubs.Add(on("finish", d => { if (d.racer.isPlayer) ShowBanner(d.position); }));
            unsubs.Add(on("wrongway", d => { if (d.racer.isPlayer) wrongL.style.display = d.on ? DisplayStyle.Flex : DisplayStyle.None; }));
            unsubs.Add(on("coin", d => { coinN.text = d.total.ToString(); coinPop = 0f; }));
            unsubs.Add(on("miniturbo", d => { if (d.kart.isPlayer) Toast(new[] { "", "MINI-TURBO", "SUPER TURBO", "ULTRA TURBO!" }[Mathf.Clamp(d.tier, 0, 3)], "tier" + d.tier); }));
            unsubs.Add(on("startboost", d => { if (d.kart.isPlayer) Toast(d.perfect ? "ROCKET START!" : "GOOD START", "gold"); }));
            unsubs.Add(on("boostpad", d => { if (d.kart.isPlayer) Toast("BOOST!", ""); }));
            unsubs.Add(on("respawn", d => { if (d.kart.isPlayer) fadeTarget = 0.85f; }));
            unsubs.Add(on("results", d => ShowResults(d.results)));
            foreach (var m in modules) m.Attach(this, race);
            Update(0f);
        }

        Color KindColor(string kind)
        {
            switch (kind)
            {
                case "gold": return Ui.Sun;
                case "tier1": return Hex.Srgb(0x45b6ff);
                case "tier2": return Hex.Srgb(0xff9a1f);
                case "tier3": return Hex.Srgb(0xc566ff);
                default: return Color.white;
            }
        }

        void ShowCount(string text, Color c, float size) { countL.text = text; countL.style.color = c; countL.style.fontSize = size; countT = 0f; }
        public void Toast(string text, string kind = "") { toastL.text = text; toastL.style.color = KindColor(kind); toastKind = kind; toastT = 0f; }
        void ShowBanner(int pos) { bannerSub.text = Ui.OrdText(pos).Substring(0, Ui.OrdText(pos).Length) + " place"; bannerSkip.text = SkipHint(); bannerT = 0f; }
        /// <summary>The rivals are still racing after the player's finish: how to skip the wait, for whatever the player is holding.</summary>
        string SkipHint()
        {
            if (race == null || race.results != null) return "";
            if (Game.Instance != null && Game.Instance.touch != null && Game.Instance.touch.Visible) return "Tap pause to skip";
            return UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Keyboard.current == null ? "A / Start: skip" : "Enter / Esc: skip";
        }

        public void ShowResults(RaceResults res)
        {
            bannerBox.style.opacity = 0f; bannerT = -1f;
            results.Clear(); results.style.display = DisplayStyle.Flex; resultsShownAt = Time.unscaledTime;
            if (handlers.renderResults != null) { handlers.renderResults(res, results); return; }
            var card = Ui.Sticker(26f, 5f).Pad(18f, 28f, 22f, 28f).Rot(-0.8f); card.style.minWidth = 540f; card.style.borderBottomWidth = 13f;
            var title = Ui.Text(res.trackName, 36f, Ui.Coral, true, 2f, TextAnchor.MiddleLeft); card.Add(title);
            var sub = Ui.Text(res.laps + (res.laps == 1 ? " lap" : " laps") + "  -  " + Tiers.Label(res.difficulty), 16f, Ui.Muted, true, 0f, TextAnchor.MiddleLeft); sub.style.marginBottom = 6f; card.Add(sub);
            card.Add(ResultRow(null, "", "Racer", "Time", "Best lap", "Pts", true));
            foreach (var e in res.entries)
                card.Add(ResultRow(e, e.position.ToString(), e.name + (e.isPlayer ? "  YOU" : ""), e.finished ? Ui.ClockText(e.time) : "DNF", Ui.ClockText(e.bestLap), "+" + e.points, false));
            if (res.player != null)
            {
                var coins = Ui.Text(res.player.coinsCollected + " coins collected + " + res.player.coinBonus + " finish bonus = " + res.player.coinsTotal, 20f, Ui.Ink, true, 0f, TextAnchor.MiddleLeft); coins.style.marginTop = 10f; card.Add(coins);
            }
            var btns = Ui.Box(); btns.style.flexDirection = FlexDirection.Row; btns.style.justifyContent = Justify.Center; btns.style.marginTop = 14f; btns.pickingMode = PickingMode.Ignore;
            var again = Ui.Btn("Race again", Ui.Coral, 24f, () => { if (handlers.onAgain != null) handlers.onAgain(); }); again.name = "again"; again.style.marginRight = 14f;
            var menu = Ui.Btn("Menu", Ui.Sea, 24f, () => { if (handlers.onMenu != null) handlers.onMenu(); }); menu.name = "menu";
            btns.Add(again); btns.Add(menu); card.Add(btns);
            results.Add(card);
        }

        VisualElement ResultRow(RaceResultEntry e, string pos, string name, string time, string best, string pts, bool header)
        {
            var r = Ui.Box(); r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.paddingTop = 1f; r.style.paddingBottom = 1f;
            bool me = e != null && e.isPlayer;
            if (me) { r.style.backgroundColor = Hex.Srgb(0xfff0a8); r.style.borderTopWidth = 2f; r.style.borderTopColor = Ui.Ink; }
            else if (!header) { r.style.borderTopWidth = 2f; r.style.borderTopColor = Hex.Srgb(0xd3c9ad); }
            float fs = header ? 14f : 20f; var gray = header ? Hex.Srgb(0x6b7d92) : Ui.Ink;
            Func<string, float, Color, TextAnchor, Label> cell = (t, w, c, a) => { var l = Ui.Text(t, fs, c, true, 0f, a); l.style.width = w; return l; };
            r.Add(cell(pos, 34f, header ? gray : Ui.Coral, TextAnchor.MiddleLeft)); r.Add(cell(name, 190f, gray, TextAnchor.MiddleLeft));
            r.Add(cell(time, 100f, gray, TextAnchor.MiddleLeft)); r.Add(cell(best, 100f, gray, TextAnchor.MiddleLeft)); r.Add(cell(pts, 60f, header ? gray : Ui.Leaf, TextAnchor.MiddleRight));
            return r;
        }

        public bool ResultsShowing { get { return results.style.display == DisplayStyle.Flex; } }

        public void Update(float dt)
        {
            if (race == null || race.player == null) return;
            var p = race.player; var k = p.kart;
            // text is only rebuilt when the value changes (no per-frame string garbage on phones)
            int lapNow = Mathf.Min(race.laps, p.lapsDone + 1); if (lapNow != lastLap) { lastLap = lapNow; lapL.text = "LAP " + lapNow + "/" + race.laps; }
            float tShow = race.phase == RacePhase.Countdown ? 0f : (p.finished ? p.finishTime : race.time);
            int centis = Mathf.FloorToInt(tShow * 100f); if (centis != lastCentis) { lastCentis = centis; timeL.text = Ui.ClockText(tShow); }
            if (p.position != lastPos) { lastPos = p.position; posN.text = Ui.OrdText(p.position); posPop = 0f; }
            if (race.racers.Count != lastCount) { lastCount = race.racers.Count; posOf.text = "/ " + lastCount; }
            int kmh = Mathf.RoundToInt(Mathf.Abs(k.vF) * 3.6f); if (kmh != lastKmh) { lastKmh = kmh; speedN.text = kmh.ToString(); }
            float barPct = Mathf.Round(Mathf.Min(100f, Mathf.Abs(k.vF) / 40f * 100f)); if (barPct != lastBar) { lastBar = barPct; speedBar.style.width = new StyleLength(new Length(barPct, LengthUnit.Percent)); float u = barPct / 100f; speedBar.style.backgroundColor = u < 0.5f ? Color.Lerp(Hex.Srgb(0x35d07f), Ui.Sun, u * 2f) : Color.Lerp(Ui.Sun, Ui.Coral, (u - 0.5f) * 2f); }
            string id = k.heldItem != null ? k.heldItem.id : null;
            if (id != lastItem)
            {
                lastItem = id;
                if (itemRenderer != null) itemRenderer(k, itemSlot);
                else { itemIcon.text = id != null ? id.ToUpperInvariant().Substring(0, Mathf.Min(3, id.Length)) : "?"; itemIcon.style.fontSize = id != null ? 30f : 40f; itemIcon.style.color = id != null ? Ui.Coral : Hex.Srgb(0x9aa7b8); }
            }
            Animate(dt);
            for (int i = 0; i < modules.Count; i++) modules[i].Update(dt);
            if (minimap != null) minimap.Redraw();
        }

        public void SetTiltValue(float steer)
        {
            tiltMark.style.marginLeft = -9f + Mathf.Clamp(steer, -1f, 1f) * 90f;
        }

        void Animate(float dt)
        {
            if (countT >= 0f)
            {
                countT += dt;
                float t = countT, a = Mathf.Clamp01(t / 0.2f), s = t < 0.35f ? Mathf.Lerp(2.2f, 1f, t / 0.35f) : Mathf.Lerp(1f, 0.9f, (t - 0.35f) / 0.65f);
                countL.style.opacity = countL.text == "GO!" && t > 0.9f ? Mathf.Clamp01(1f - (t - 0.9f) * 10f) : a; countL.Scl(s);
                if (t > 1.0f && countL.text == "GO!") { countT = -1f; countL.style.opacity = 0f; }
            }
            if (toastT >= 0f)
            {
                toastT += dt; float t = toastT / 1.1f;
                float op = t < 0.15f ? t / 0.15f : t < 0.8f ? 1f : Mathf.Clamp01(1f - (t - 0.8f) / 0.2f);
                float s = t < 0.15f ? Mathf.Lerp(0.7f, 1.08f, t / 0.15f) : t < 0.3f ? Mathf.Lerp(1.08f, 1f, (t - 0.15f) / 0.15f) : 1f;
                toastL.style.opacity = op; toastL.Scl(s); toastL.style.translate = new Translate(0f, Mathf.Lerp(14f, -18f, t));
                if (t >= 1f) { toastT = -1f; toastL.style.opacity = 0f; }
            }
            if (bannerT >= 0f)
            {
                bannerT = Mathf.Min(bannerT + dt, 1f); float t = Mathf.Clamp01(bannerT / 0.35f);
                float s = Mathf.Lerp(0.5f, 1f, 1f - Mathf.Pow(1f - t, 3f) * (1f + 0.6f * (1f - t)));
                bannerBox.style.opacity = t; bannerBox.Scl(s); bannerBox.Rot(-3f * t);
            }
            if (coinPop < 1f) { coinPop = Mathf.Min(1f, coinPop + dt / 0.3f); coinsBox.Scl(1f + 0.25f * (1f - coinPop)); }
            if (posPop < 1f) { posPop = Mathf.Min(1f, posPop + dt / 0.35f); posBox.Scl(1f + 0.25f * (1f - posPop)); }
            if (fadeTarget > 0f) { fadeCur = Mathf.MoveTowards(fadeCur, fadeTarget, dt / 0.3f * 0.85f); if (fadeCur >= fadeTarget - 0.01f) fadeTarget = 0f; }
            else if (fadeCur > 0f) fadeCur = Mathf.MoveTowards(fadeCur, 0f, dt / 0.3f * 0.85f);
            fade.style.opacity = fadeCur;
        }

        public void Dispose()
        {
            foreach (var u in unsubs) u(); unsubs.Clear();
            foreach (var m in modules) m.Dispose(); modules.Clear();
            if (host != null && host.parent != null) host.RemoveFromHierarchy();
        }
    }
}
