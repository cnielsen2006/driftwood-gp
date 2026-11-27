// ItemHudModule: the item HUD (port of src/ui/itemHud.js + styles/items.css) as an IHudModule of the game's HudView:
//   item slot (vector icon, roulette animation + slide-in, use-count badge, label) - re-uses HudView.itemSlot
//   driver-ability button (icon, Q key badge, READY pulse / USED strike-through)
//   incoming-attack warning ("SEAGULL INBOUND! 42m", "ANCHOR INCOMING!") + red danger vignette
//   hit messages (HIT / BLOCKED / ability name) and the hit flash
//   sandstorm overlay (scrolling sand tiles) and ink splats (vector blobs) over the whole screen while the player is blinded / inked
// Installed automatically: the ItemSystemView adds it to Game.hud the first time it sees it (ItemHudModule.Install). Reads only the sim state
// (ItemSystem) and the global item events; icons are painted with Painter2D (ItemIconElement), the animations that were CSS keyframes are driven by Update(dt).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.Data;

namespace DriftwoodGP.UI
{
    public sealed class ItemHudModule : IHudModule
    {
        public static void Install(HudView hud) { if (hud != null) hud.AddModule(new ItemHudModule()); }

        static readonly Dictionary<string, string> Short = new Dictionary<string, string>
        {
            { "chili", "CHILI" }, { "coconut", "COCONUT" }, { "gull", "GULL" }, { "crab", "CRAB TRAP" }, { "slick", "SLICK" }, { "bubble", "BUBBLE" }, { "jelly", "JELLY" }, { "storm", "SANDSTORM" }, { "triple", "TRIPLE" }, { "anchor", "ANCHOR" },
        };
        static readonly Dictionary<string, string> HitText = new Dictionary<string, string>
        {
            { "coconut", "COCONUT!" }, { "gull", "SEAGULL ATTACK!" }, { "parrot", "PARROT PECK!" }, { "crab", "CRAB PINCH!" }, { "slick", "SLIPPED!" }, { "jelly", "ZAPPED!" }, { "storm", "SANDSTORM!" },
            { "anchor", "ANCHORED!" }, { "foghorn", "FOGHORNED!" }, { "big_wave", "WIPED OUT!" }, { "ink_cloud", "INKED!" }, { "hot_pie", "PIE FACE!" }, { "magnet", "ITEM STOLEN!" },
        };

        HudView hud; Race race; ItemSystem sys; readonly List<Action> unsubs = new List<Action>(); bool disposed;
        // slot
        ItemIconElement slotIcon; Label slotLabel, badge; VisualElement rollGlow; string lastShown; float shownT, rollPulse, gotT = -1f; bool wasRolling;
        // ability
        VisualElement ab, abGlow, abStrike; ItemIconElement abIcon; Label abName; string abKey = ""; float abT;
        // warning
        VisualElement warnWrap, warn, warnTri; Label warnText; Image danger; bool warnOn; float warnT, warnShow; string warnShown = "", warnKind; int warnDist = -1; bool warnBehind;
        // messages + overlays
        Label msg; float msgT = -1f; bool msgSmall; Color msgColor; VisualElement flash; float flashT = -1f;
        Image sand, sandShade; VisualElement sandWrap; Rect sandUv; float sandA; float blindSeen;
        InkElement ink; float inkSeen;
        readonly List<Threat> threats = new List<Threat>();

        public void Attach(HudView h, Race r)
        {
            hud = h; race = r; sys = ItemSystem.Of(r);
            var root = h.root;
            // ---- item slot: our icon replaces the placeholder "?" label
            var slot = h.itemSlot; h.itemRenderer = (k, s) => { };
            if (h.itemIcon != null) h.itemIcon.style.display = DisplayStyle.None;
            slotIcon = new ItemIconElement(null); slotIcon.style.width = 66f; slotIcon.style.height = 66f; slotIcon.style.marginTop = -4f; slot.Add(slotIcon);
            foreach (var c in slot.Children()) { var l = c as Label; if (l != null && l != h.itemIcon) { slotLabel = l; break; } }
            if (slotLabel != null) { slotLabel.style.fontSize = 11f; slotLabel.style.marginTop = -2f; slotLabel.style.maxWidth = 86f; }
            badge = Ui.Text("", 20f, Ui.Ink); badge.style.position = Position.Absolute; badge.style.right = -8f; badge.style.bottom = -10f; badge.style.minWidth = 34f; badge.style.height = 30f;
            badge.style.backgroundColor = Ui.Sun; badge.Border(3f, Ui.Ink, 15f); badge.style.borderBottomWidth = 6f; badge.style.display = DisplayStyle.None; slot.Add(badge);
            rollGlow = Ui.Box().Abs(-2f, -2f, -2f, -2f); rollGlow.Border(5f, Ui.Sun, 22f); rollGlow.style.opacity = 0f; slot.Add(rollGlow);
            slot.style.overflow = Overflow.Visible;

            // ---- ability button
            abGlow = Ui.Box().Abs(124f - 9f, 30f - 9f).Size(66f + 18f, 66f + 18f); abGlow.style.backgroundColor = new Color(1f, 0.84f, 0.04f, 0.45f); abGlow.style.borderTopLeftRadius = abGlow.style.borderTopRightRadius = abGlow.style.borderBottomLeftRadius = abGlow.style.borderBottomRightRadius = 42f; abGlow.style.opacity = 0f;
            ab = Ui.Sticker(33f, 4f).Abs(124f, 30f).Size(66f, 66f).Rot(3f); ab.style.alignItems = Align.Center; ab.style.justifyContent = Justify.Center; ab.style.display = DisplayStyle.None;
            abIcon = new ItemIconElement(null); abIcon.style.width = 50f; abIcon.style.height = 50f; abIcon.style.marginBottom = 4f; ab.Add(abIcon);
            var key = Ui.Box().Abs(-6f, -8f).Size(26f, 26f); key.style.backgroundColor = Ui.Ink; key.style.borderTopLeftRadius = key.style.borderTopRightRadius = key.style.borderBottomLeftRadius = key.style.borderBottomRightRadius = 8f; key.Rot(-8f);
            key.style.alignItems = Align.Center; key.style.justifyContent = Justify.Center; key.Add(Ui.Text("Q", 16f, Color.white)); ab.Add(key);
            abName = Ui.Text("", 11f, Color.white, true, 3f); abName.Abs(null, 70f); abName.style.left = -20f; abName.style.right = -20f; ab.Add(abName);
            abStrike = Ui.Box().Abs(10f, 29f).Size(46f, 5f); abStrike.style.backgroundColor = Ui.Ink; abStrike.style.borderTopLeftRadius = abStrike.style.borderTopRightRadius = abStrike.style.borderBottomLeftRadius = abStrike.style.borderBottomRightRadius = 3f; abStrike.Rot(-35f); abStrike.style.display = DisplayStyle.None; ab.Add(abStrike);
            root.Add(abGlow); root.Add(ab);

            // ---- overlays (under the stickers: inserted first)
            danger = new Image { image = ItemTextures.Vignette(), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore }; Stretch(danger); danger.style.opacity = 0f;
            sandWrap = Ui.Box().Abs(0f, 0f, 0f, 0f); sandWrap.style.opacity = 0f; sandWrap.style.display = DisplayStyle.None; sandWrap.style.overflow = Overflow.Hidden;
            sand = new Image { image = ItemTextures.Sand(), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore }; Stretch(sand);
            sandShade = new Image { image = ItemTextures.SandVignette(), scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore }; Stretch(sandShade);
            sandWrap.Add(sand); sandWrap.Add(sandShade);
            ink = new InkElement(); Stretch(ink); ink.style.opacity = 0f;
            flash = Ui.Box().Abs(0f, 0f, 0f, 0f); flash.style.opacity = 0f;
            root.Insert(0, flash); root.Insert(0, ink); root.Insert(0, sandWrap); root.Insert(0, danger);

            // ---- warning + hit message (on top)
            warnWrap = Ui.Box().Abs(0f, 96f, 0f); warnWrap.style.alignItems = Align.Center; warnWrap.style.height = 70f;
            warn = Ui.Box(); warn.style.flexDirection = FlexDirection.Row; warn.style.alignItems = Align.Center; warn.Pad(0f, 22f, 4f, 10f); warn.Border(5f, Ui.Ink, 18f); warn.style.borderBottomWidth = 11f; warn.style.backgroundColor = Ui.Coral; warn.style.opacity = 0f;
            warnTri = new VisualElement { pickingMode = PickingMode.Ignore }; warnTri.style.width = 44f; warnTri.style.height = 40f; warnTri.style.marginRight = 12f; warnTri.generateVisualContent += PaintTriangle;
            warnTri.Add(Ui.Text("!", 28f, Ui.Ink).Abs(0f, 6f, 0f, 0f));
            warnText = Ui.Text("", 34f, Color.white, true, 3f); warn.Add(warnTri); warn.Add(warnText); warnWrap.Add(warn); root.Add(warnWrap);
            msg = Ui.Text("", 54f, Color.white, true, 7f).Abs(null, null); msg.style.left = 0; msg.style.right = 0; msg.style.top = new StyleLength(new Length(47f, LengthUnit.Percent)); msg.style.opacity = 0f; root.Add(msg);

            Func<string, Action<EvData>, Action> on = (n, fn) => Events.Bus.On(n, d => { if (d.race == race) fn(d); });
            Func<Kart> me = () => race.player != null ? race.player.kart : null;
            unsubs.Add(on("item:hit", d =>
            {
                var p = me(); if (p == null) return;
                if (d.target == p)
                {
                    string t; Message(HitText.TryGetValue(d.item ?? "", out t) ? t : "HIT!", Hex.Srgb(0xff7a5a), false);
                    Flash(d.item == "jelly" ? Hex.Srgb(0xffe14d) : d.item == "ink_cloud" ? Hex.Srgb(0x2a1a55) : Color.white);
                }
                else if (d.sourceKart == p && d.type != "slow") Message("HIT " + d.target.name.ToUpperInvariant() + "!", Hex.Srgb(0x7cff6b), true);
            }));
            unsubs.Add(on("item:block", d => { if (d.target == me()) Message("BLOCKED!", Hex.Srgb(0x7cff6b), false); }));
            unsubs.Add(on("item:ready", d => { if (d.kart == me()) gotT = 0f; }));
            unsubs.Add(on("ability:use", d => { if (d.kart == me()) Message((d.name ?? "").Replace('_', ' ').ToUpperInvariant() + "!", Ui.Sun, false); }));
            Update(0f);
        }

        static void Stretch(VisualElement e) { e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0; e.pickingMode = PickingMode.Ignore; }

        static void PaintTriangle(MeshGenerationContext mgc)
        {
            var p = mgc.painter2D; p.fillColor = Ui.Sun; p.BeginPath(); p.MoveTo(new Vector2(22f, 0f)); p.LineTo(new Vector2(44f, 40f)); p.LineTo(new Vector2(0f, 40f)); p.ClosePath(); p.Fill();
        }

        void Message(string text, Color c, bool small) { msg.text = text; msgColor = c; msgSmall = small; msgT = 0f; msg.style.fontSize = small ? 34f : 54f; msg.style.unityTextOutlineWidth = small ? 5f : 7f; msg.style.top = new StyleLength(new Length(small ? 52f : 47f, LengthUnit.Percent)); msg.style.color = c; }
        void Flash(Color c) { flash.style.backgroundColor = c; flashT = 0f; }

        public void Update(float dt)
        {
            if (disposed || race == null) return;
            var p = race.player; if (p == null) return;
            sys = sys ?? ItemSystem.Of(race); if (sys == null) return;
            var k = p.kart; var S = sys.S(k);

            // ---- item slot
            string shown; float rt, rd; bool rolling = sys.Roulette(k, out shown, out rt, out rd); var held = k.heldItem;
            if (rolling)
            {
                if (shown != lastShown) { lastShown = shown; shownT = 0f; }
                shownT += dt; float slide = Mathf.Max(0f, 1f - shownT / 0.07f);
                slotIcon.SetIcon(shown); slotIcon.style.translate = new Translate(0f, -slide * 17.5f); slotIcon.style.opacity = 1f - slide * 0.5f;
                rollPulse += dt; float f = (rollPulse / 0.5f) % 1f;
                rollGlow.style.opacity = 0.8f * (1f - f); float gs = 1f + 0.22f * f; rollGlow.Scl(gs);
                hud.itemSlot.style.backgroundColor = Color.Lerp(Hex.Srgb(0xfff7e0), Hex.Srgb(0xffe9a8), 0.5f + 0.5f * Mathf.Sin(rollPulse * 12f));
            }
            else
            {
                lastShown = null; slotIcon.SetIcon(held != null ? held.id : null); slotIcon.style.translate = new Translate(0f, 0f); slotIcon.style.opacity = 1f;
                if (wasRolling) { rollGlow.style.opacity = 0f; hud.itemSlot.style.backgroundColor = Ui.Paper; rollPulse = 0f; }
            }
            wasRolling = rolling;
            if (gotT >= 0f)
            {
                gotT += dt; float u = Mathf.Clamp01(gotT / 0.55f), e = 1f - Mathf.Pow(1f - u, 3f) * (1f + 1.7f * (1f - u)); hud.itemSlot.Scl(Mathf.Lerp(1.45f, 1f, e));
                if (u >= 1f) { gotT = -1f; hud.itemSlot.Scl(1f); }
            }
            string label = rolling ? "ROLLING..." : (held != null ? ShortName(held.id) : (sys.enabled ? "ITEM" : "NO ITEMS"));
            if (slotLabel != null && slotLabel.text != label) { slotLabel.text = label; }
            if (slotLabel != null) { slotLabel.style.color = held != null && !rolling ? Ui.Coral : new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.75f); }
            int n = held != null && !rolling && held.max > 1 ? held.uses : 0;
            if (n > 0) { string bt = "×" + n; if (badge.text != bt) badge.text = bt; badge.style.display = DisplayStyle.Flex; } else badge.style.display = DisplayStyle.None;

            // ---- ability button
            var ad = ItemData.AbilityOfDriver(k.driverDef);
            string state = ad == null || !sys.abilitiesEnabled ? "none" : k.abilityUsed ? "used" : "ready";
            string key = state + (ad != null ? ad.id : "");
            if (key != abKey)
            {
                abKey = key;
                ab.style.display = state == "none" ? DisplayStyle.None : DisplayStyle.Flex;
                if (ad != null) { abIcon.Gray = state == "used"; abIcon.SetIcon(ad.icon); abName.text = state == "used" ? "USED" : ad.name.ToUpperInvariant(); }
                ab.style.backgroundColor = state == "ready" ? Hex.Srgb(0xffefaa) : state == "used" ? Hex.Srgb(0xc9c9c4) : Ui.Paper;
                ab.style.opacity = state == "used" ? 0.65f : 1f; abStrike.style.display = state == "used" ? DisplayStyle.Flex : DisplayStyle.None;
                if (state != "ready") abGlow.style.opacity = 0f;
            }
            if (state == "ready") { abT += dt; float f = (abT / 1.1f) % 1f; abGlow.style.opacity = 0.45f * (1f - Mathf.Abs(2f * f - 1f)); }

            // ---- incoming attack warning
            int tn = sys.ThreatsFor(k, threats);
            if (tn > 0)
            {
                int bi = 0;
                for (int i = 1; i < tn; i++) { var a = threats[i]; var b = threats[bi]; int ka = a.kind == "anchor" ? 0 : 1, kb = b.kind == "anchor" ? 0 : 1; if (ka < kb || (ka == kb && a.dist < b.dist)) bi = i; }
                var t = threats[bi]; string txt = t.kind == "gull" ? "SEAGULL INBOUND!" : t.kind == "parrot" ? "PARROT INBOUND!" : t.kind == "anchor" ? "ANCHOR INCOMING!" : "INCOMING!";
                bool homing = t.kind != "anchor"; var he = t.entity as HomerEntity; int dm = homing ? Mathf.RoundToInt(t.dist) : 0; bool behind = he != null && he.dirSign < 0;
                if (homing && (dm != warnDist || behind != warnBehind || t.kind != warnKind)) { warnDist = dm; warnBehind = behind; warnKind = t.kind; warnShown = ""; }
                if (homing && warnShown == "") txt += " " + dm + "m" + (behind ? " BEHIND" : "");
                else if (homing) txt = warnShown;
                if (txt != warnShown) { warnShown = txt; warnText.text = txt; }
                warnOn = true;
            }
            else warnOn = false;
            warnShow = Mathf.MoveTowards(warnShow, warnOn ? 1f : 0f, dt / (warnOn ? 0.2f : 0.15f));
            if (warnOn) warnT += dt; else if (warnShow <= 0f) warnT = 0f;
            warn.style.opacity = warnShow;
            if (warnShow > 0f)
            {
                float sc = Mathf.Lerp(0.6f, 1f, 1f - Mathf.Pow(1f - warnShow, 3f) * 1.0f); warn.Scl(sc).Rot(-1.5f);
                bool alt = warnOn && Mathf.FloorToInt(warnT / 0.225f) % 2 == 1;
                warn.style.backgroundColor = alt ? Ui.Sun : Ui.Coral; warnText.style.color = alt ? Hex.Srgb(0xff3b30) : Color.white;
                danger.style.opacity = warnOn ? Mathf.Lerp(0.35f, 1f, 0.5f + 0.5f * Mathf.Sin(warnT * Mathf.PI / 0.5f - Mathf.PI / 2f)) : warnShow;
            }
            else danger.style.opacity = 0f;

            // ---- hit message / flash
            if (msgT >= 0f)
            {
                msgT += dt; float pr = msgT / 1.3f, op, sc, rot, ty = 0f;
                if (pr < 0.12f) { float u = pr / 0.12f, e = 1f - (1f - u) * (1f - u); op = e; sc = Mathf.Lerp(2f, 1f, e); rot = Mathf.Lerp(-6f, -3f, e); }
                else if (pr < 0.22f) { float u = (pr - 0.12f) / 0.1f; op = 1f; sc = Mathf.Lerp(1f, 1.08f, u); rot = -3f; }
                else if (pr < 0.75f) { op = 1f; sc = 1.08f; rot = -3f; }
                else { float u = Mathf.Clamp01((pr - 0.75f) / 0.25f); op = 1f - u; sc = Mathf.Lerp(1.08f, 0.95f, u); rot = -3f; ty = -24f * u; }
                msg.style.opacity = op; msg.Scl(sc).Rot(rot); msg.style.translate = new Translate(0f, ty);
                if (pr >= 1f) { msgT = -1f; msg.style.opacity = 0f; }
            }
            if (flashT >= 0f)
            {
                flashT += dt; float u = Mathf.Clamp01(flashT / 0.45f); flash.style.opacity = 0.5f * (1f - u);
                if (u >= 1f) { flashT = -1f; flash.style.opacity = 0f; }
            }

            // ---- sandstorm / ink overlays
            float blind = Mathf.Max(0f, S.blind);
            if (blind > 0f && blindSeen <= 0f) sandUv = new Rect(0f, 0f, 1f, 1f);
            blindSeen = blind;
            sandA = blind > 0f ? Mathf.Min(1f, Mathf.Min((4f - blind) * 4f + 0.15f, blind * 1.4f)) : 0f;
            if (sandA > 0.01f)
            {
                sandWrap.style.display = DisplayStyle.Flex; sandWrap.style.opacity = sandA * 0.8f;
                float w = Mathf.Max(1f, sandWrap.resolvedStyle.width), h = Mathf.Max(1f, sandWrap.resolvedStyle.height);
                sandUv.width = w / 900f; sandUv.height = h / 450f; sandUv.x += dt * (900f / 0.55f) / 900f; sandUv.y -= dt * (120f / 0.55f) / 450f; sandUv.x %= 1f; sandUv.y %= 1f;
                sand.uv = sandUv;
            }
            else if (sandWrap.style.display != DisplayStyle.None) { sandWrap.style.display = DisplayStyle.None; sandWrap.style.opacity = 0f; }
            float inkT = Mathf.Max(0f, S.ink);
            if (inkT > 0f && inkSeen <= 0f) ink.Splat((uint)(race.simSteps * 2654435761u + 17u));
            inkSeen = inkT;
            ink.style.opacity = inkT > 0f ? Mathf.Min(1f, Mathf.Min(inkT * 0.9f, (4.5f - inkT) * 6f + 0.2f)) : 0f;
        }

        static string ShortName(string id) { string s; if (Short.TryGetValue(id, out s)) return s; var d = ItemData.ById(id); return d != null ? d.name.ToUpperInvariant() : id.ToUpperInvariant(); }

        public void Dispose()
        {
            if (disposed) return; disposed = true;
            foreach (var u in unsubs) u(); unsubs.Clear();
            foreach (var e in new VisualElement[] { ab, abGlow, warnWrap, msg, danger, flash, sandWrap, ink, slotIcon, badge, rollGlow }) if (e != null) e.RemoveFromHierarchy();
            if (hud != null) { hud.itemRenderer = null; if (hud.itemIcon != null) hud.itemIcon.style.display = DisplayStyle.Flex; hud.itemSlot.Scl(1f); }
        }
    }

    /// <summary>Full-screen ink splats painted with Painter2D (web itemHud._splat): dark violet blobs with satellite drops, a dripping tail and a glossy highlight.</summary>
    public sealed class InkElement : VisualElement
    {
        struct Blob { public float x, y, r, dl, dw, dx; public bool alt; public float[] sat; }
        Blob[] blobs = new Blob[0];
        public InkElement() { pickingMode = PickingMode.Ignore; generateVisualContent += Paint; }

        public void Splat(uint seed)
        {
            var rng = new Rng(seed); int n = 8 + (int)(rng.Next() * 3); blobs = new Blob[n];
            for (int i = 0; i < n; i++)
            {
                var b = new Blob { x = 0.06f + (float)rng.Next() * 0.88f, y = 0.08f + (float)rng.Next() * 0.8f, r = 0.07f + (float)rng.Next() * 0.11f, alt = i % 3 == 0 };
                b.sat = new float[13 * 3];
                for (int k = 0; k < 7; k++) { b.sat[k * 3] = (float)rng.Next() * 6.3f; b.sat[k * 3 + 1] = 0.45f + (float)rng.Next() * 0.55f; b.sat[k * 3 + 2] = 0.35f + (float)rng.Next() * 0.4f; }
                for (int k = 7; k < 13; k++) { b.sat[k * 3] = (float)rng.Next() * 6.3f; b.sat[k * 3 + 1] = 1.3f + (float)rng.Next(); b.sat[k * 3 + 2] = 0.07f + (float)rng.Next() * 0.12f; }
                b.dl = 1.0f + (float)rng.Next() * 1.6f; b.dw = 0.16f + (float)rng.Next() * 0.1f; b.dx = ((float)rng.Next() - 0.5f) * 0.8f;
                blobs[i] = b;
            }
            MarkDirtyRepaint();
        }

        void Paint(MeshGenerationContext mgc)
        {
            var p = mgc.painter2D; float w = contentRect.width, h = contentRect.height, U = Mathf.Min(w, h); if (w < 2f) return;
            foreach (var b in blobs)
            {
                float x = b.x * w, y = b.y * h, r = b.r * U; p.fillColor = b.alt ? Hex.Srgb(0x2a1858) : Hex.Srgb(0x1b0f3a);
                Disc(p, x, y, r);
                for (int k = 0; k < 13; k++) { float a = b.sat[k * 3], d = r * b.sat[k * 3 + 1], rr = r * b.sat[k * 3 + 2]; Disc(p, x + Mathf.Cos(a) * d, y + Mathf.Sin(a) * d, rr); }
                float dl = r * b.dl, dw = r * b.dw, dx = x + b.dx * r;       // dripping tail: tapered, round-ended
                p.BeginPath(); p.MoveTo(new Vector2(dx - dw, y)); p.LineTo(new Vector2(dx - dw * 0.5f, y + dl)); p.Arc(new Vector2(dx, y + dl), dw * 0.5f, Angle.Radians(Mathf.PI), Angle.Radians(0f), ArcDirection.CounterClockwise); p.LineTo(new Vector2(dx + dw, y)); p.ClosePath(); p.Fill();
                p.fillColor = new Color(200f / 255f, 170f / 255f, 1f, 0.22f); Ellipse(p, x - r * 0.3f, y - r * 0.35f, r * 0.28f, r * 0.13f);
            }
        }
        static void Disc(Painter2D p, float x, float y, float r) { p.BeginPath(); p.Arc(new Vector2(x, y), r, Angle.Radians(0f), Angle.Radians(Mathf.PI * 2f)); p.ClosePath(); p.Fill(); }
        static void Ellipse(Painter2D p, float x, float y, float rx, float ry)
        {
            const float K = 0.5522847f; p.BeginPath(); p.MoveTo(new Vector2(x + rx, y));
            p.BezierCurveTo(new Vector2(x + rx, y + ry * K), new Vector2(x + rx * K, y + ry), new Vector2(x, y + ry)); p.BezierCurveTo(new Vector2(x - rx * K, y + ry), new Vector2(x - rx, y + ry * K), new Vector2(x - rx, y));
            p.BezierCurveTo(new Vector2(x - rx, y - ry * K), new Vector2(x - rx * K, y - ry), new Vector2(x, y - ry)); p.BezierCurveTo(new Vector2(x + rx * K, y - ry), new Vector2(x + rx, y - ry * K), new Vector2(x + rx, y)); p.ClosePath(); p.Fill();
        }
    }
}
