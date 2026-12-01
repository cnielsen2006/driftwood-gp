// Track pick for Quick Race and Time Trial (same screen, args.mode = "quick" | "tt"); port of src/ui/menus/tracks.js.
// Tracks that are not registered yet are shown as "Coming soon", tracks of a locked cup as "Locked" - exactly like the web TRACK_LIST availability.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;
using DriftwoodGP.UI;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public static class TracksScreen
    {
        public static Button TrackCard(MetaTrack info, double? record, Action<MetaTrack> onPick)
        {
            var pal = ThemePals.Get(info.theme);
            string state = !info.available ? "soon" : info.locked ? "locked" : "ok";
            var card = MK.Card("track-" + info.id, null, 16f, 8.8f, "track-card", "none"); card.style.backgroundColor = state == "ok" ? MK.Paper : Hex.Srgb(0xe4dcc4); card.Popp();
            var thumb = new TrackThumb(info.id); thumb.style.flexGrow = 0f; thumb.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); thumb.Aspect(1.6f); thumb.Border(2.4f, MK.Ink, 11.2f);
            if (state != "ok")
            {
                var lk = MK.Col(0, Align.Center); lk.Inset(); lk.style.justifyContent = Justify.Center; lk.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.62f);
                lk.Add(Parts.Icon(state == "soon" ? Icons.Flag : Icons.Lock, 35f)); var t = MK.Title(state == "soon" ? "Coming soon" : "Locked", 16.8f, Color.white, 0f, 0.08f); lk.Add(t); thumb.Add(lk);
            }
            if (info.custom) { var cc = MK.Chip("Custom", MK.Sun, 13.6f, true); cc.style.position = Position.Absolute; cc.style.top = 7f; cc.style.left = 7f; thumb.Add(cc); }      // Track Designer track
            card.Add(thumb);
            var meta = MK.Row(0, Align.Center, Justify.SpaceBetween); meta.style.flexWrap = Wrap.Wrap; meta.style.marginTop = 6.4f; meta.style.paddingLeft = 3f; meta.style.paddingRight = 3f;
            var nm = MK.Txt(info.name, 20f, MK.Ink, 0f, TextAnchor.MiddleLeft); nm.style.marginRight = 8f; meta.Add(nm); meta.Add(MK.Chip(pal.name, pal.accent, 13.6f)); card.Add(meta);
            var rec = MK.Row(0, Align.Center); rec.style.marginTop = 6.4f; rec.style.paddingLeft = 3f; rec.style.minHeight = 20f;
            if (state == "ok")
            {
                if (record.HasValue) { var ic = Parts.Icon(Icons.Stopwatch, 20f); ic.style.marginRight = 6f; rec.Add(ic); rec.Add(MK.Txt(Fmt.Time(record), 15.2f, MK.Ink)); }
                else rec.Add(MK.Txt("No record yet", 15.2f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, false));
            }
            else rec.Add(MK.Txt(state == "locked" ? "Podium in " + Cups.ById(info.cup).name : "On its way", 15.2f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, false));
            card.Add(rec);
            var sel = MK2.AddSelRing(card, 16f, 2.9f, 2.5f, MK.Leaf);
            var badge = MK.Row(0, Align.Center, Justify.Center); badge.style.position = Position.Absolute; badge.style.top = -11f; badge.style.right = -8f; badge.style.width = 30f; badge.style.height = 30f; badge.style.backgroundColor = MK.Leaf; badge.Border(2.4f, MK.Ink, 30f);
            badge.Add(Parts.Icon(Icons.CheckWhite, 20f)); badge.style.display = DisplayStyle.None; card.Add(badge);
            card.userData = new NavInfo { key = "track-" + info.id, sfx = "none" };
            var ni = (NavInfo)card.userData;
            card.AddToClassList("nav"); card.focusable = true;
            card.RegisterCallback<PointerEnterEvent>(ev => { if (ev.pointerType == PointerType.mouse || ev.pointerType == PointerType.pen) MenuNav.I?.HoverFocus(card); });
            ni.action = () =>
            {
                if (state == "ok") { MK.Sfx("ui_select"); if (onPick != null) onPick(info); }
                else
                {
                    MK.Sfx("ui_error"); Anim.Shake(card);
                    MenuSystem.Toast(state == "soon" ? info.name + " is coming soon" : "Win a podium in the " + Cups.ById(info.cup).name + " to unlock", "warn");
                }
            };
            card.clicked += () => ni.Fire();
            card.userData = ni;
            card.SetEnabled(true);
            // marking (selected look)
            card.RegisterCallback<CustomStyleResolvedEvent>(e => { });
            SetSelected(card, false, sel, badge);
            card.viewDataKey = null;
            card.name = "track-" + info.id;
            selToggles.Remove(card); selToggles.Add(card, new SelHandle { sel = sel, badge = badge });
            return card;
        }

        sealed class SelHandle { public Action<bool> sel; public VisualElement badge; }
        // weak keys: a card (and with it its whole screen) is not kept alive after the screen is gone
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, SelHandle> selToggles = new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, SelHandle>();
        static void SetSelected(VisualElement card, bool on, Action<bool> sel, VisualElement badge)
        {
            sel(on); badge.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            card.style.backgroundColor = on ? MK.Paper2 : (card.userData is NavInfo ? card.style.backgroundColor.value : MK.Paper);
            var ni = card.userData as NavInfo; if (ni != null) ni.selected = on;
        }

        public static ScreenInst Build(Game g, MenuArgs args, ScreenCtx ctx)
        {
            var meta = MenuSystem.Instance.meta; var save = Save.Instance;
            string mode = args.mode ?? meta.draft.mode ?? "quick"; bool tt = mode == "tt";
            var draft = meta.draft; draft.mode = mode;
            var list = meta.SelectableTracks();
            bool ok = false; foreach (var t in list) if (t.id == draft.track && t.selectable) ok = true;
            if (!ok) { draft.track = null; foreach (var t in list) if (t.selectable) { draft.track = t.id; break; } if (draft.track == null && list.Count > 0) draft.track = list[0].id; }
            if (draft.laps <= 0 || draft.laps > 5) draft.laps = 3;
            Action back = () => g.ShowScreen("mode");

            var gridCells = new List<VisualElement>(); var cards = new Dictionary<string, Button>();
            var info = MK.Panel(); info.style.paddingTop = 14.4f; info.style.paddingBottom = 16f; info.style.paddingLeft = 16f; info.style.paddingRight = 16f; info.style.alignItems = Align.FlexStart; info.Tilt(0.6f); info.Popp();
            Button nextBtn = null; VisualElement lapsEl = null; Parts.Stepper stepper = null;

            Action renderInfo = () =>
            {
                info.Clear(); var t = meta.TrackInfo(draft.track);
                if (t == null) { info.Add(MK.Txt("No tracks available yet.", 18f, MK.Ink)); return; }
                var rec = save.Records(t.id); var pal = ThemePals.Get(t.theme);
                int laps = tt ? meta.TrackLaps(t.id) : draft.laps;
                double? raceBest = null; double v; if (rec.race.times.TryGetValue(laps, out v)) raceBest = v;
                double? ttBest = rec.tt.laps == laps ? rec.tt.time : null;
                var th = new TrackThumb(t.id); th.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); th.Aspect(16f / 9f, 0.27f * ctx.canvas.y); th.Border(2.4f, MK.Ink, 11.2f); info.Add(th);
                var h2 = MK.Title(t.name, 30.4f, MK.Coral, 0.08f, 0f, TextAnchor.MiddleLeft); h2.style.marginTop = 8f; info.Add(h2);
                var chip = MK.Chip(pal.name, pal.accent, 13.6f); chip.style.marginTop = 8f; info.Add(chip);
                if (t.custom) { var cust = MK.Chip("Custom track", MK.Sun, 13.6f, true); cust.style.marginTop = 6f; info.Add(cust); }
                var rows = MK.Col(0, Align.Stretch); rows.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); rows.style.marginTop = 8f;
                Action<string, string, bool> add = (l, val, good) =>
                {
                    var r = MK.Row(0, Align.Center, Justify.SpaceBetween); r.style.borderTopWidth = 1.6f; r.style.borderTopColor = MK.Dash; r.style.paddingTop = 2.4f;
                    r.Add(MK.Txt(l, 16.8f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, false)); r.Add(MK.Txt(val, 16.8f, good ? MK.Green : MK.Ink)); rows.Add(r);
                };
                add("Best lap", Fmt.Time(tt ? rec.tt.bestLap : rec.race.bestLap), false);
                add("Best " + laps + "-lap race", Fmt.Time(tt ? ttBest : raceBest), false);
                if (tt) { bool gh = save.Ghost(t.id) != null; add("Ghost", gh ? "Saved" : "None yet", gh); }
                info.Add(rows);
            };
            Action markSelected = () => { foreach (var kv in cards) { bool on = kv.Key == draft.track; SelHandle h; if (selToggles.TryGetValue(kv.Value, out h)) SetSelected(kv.Value, on, h.sel, h.badge); } };

            foreach (var t in list)
            {
                double? record = null; if (t.available)
                {
                    var r = save.Records(t.id); if (tt) record = r.tt.time; else { double v; if (r.race.times.TryGetValue(meta.TrackLaps(t.id), out v)) record = v; }
                }
                var c = TrackCard(t, record, inf => { draft.track = inf.id; markSelected(); renderInfo(); if (nextBtn != null) MenuSystem.Instance.nav.Focus(nextBtn, true); });
                cards[t.id] = c; gridCells.Add(c);
            }
            if (draft.track != null && cards.ContainsKey(draft.track)) cards[draft.track].Default();

            var side = MK.Col(0, Align.Stretch); side.style.flexGrow = 1f; side.style.flexBasis = 0f; side.style.minWidth = 0f; side.style.justifyContent = Justify.Center;
            side.Add(info);
            var opts = MK.Col(0, Align.Stretch); opts.style.marginTop = 16f;
            if (!tt)
            {
                stepper = new Parts.Stepper("laps", "Laps", 20.8f, d =>
                {
                    int nv = Mathf.Clamp(draft.laps + d, 1, 5); if (nv == draft.laps) return;
                    draft.laps = nv; stepper.value.text = nv.ToString(); MK.Sfx("ui_move", 0.5f, 0.9f + nv * 0.08f); renderInfo();
                }, draft.laps.ToString());
                stepper.Popp(); opts.Add(stepper); lapsEl = stepper;
                // the driver level: the same profile-wide setting as on the level screen and in Settings
                var pills = MK.Pills("tier", new[] { (Tiers.Novice, "Novice"), (Tiers.Amateur, "Amateur"), (Tiers.Pro, "Pro") }, save.Tier, v => { save.SetTier(v); }, 17.6f, v => v == Tiers.Novice ? MK.Leaf : v == Tiers.Pro ? MK.Coral : MK.Sun, true);
                pills.style.marginTop = 12.8f; pills.style.flexShrink = 0f; pills.Popp(); opts.Add(pills);
            }
            nextBtn = MK.Btn("Choose racer", MK.Sun, 30.4f, () =>
            {
                var t = meta.TrackInfo(draft.track);
                if (t == null || !t.selectable) { MK.Sfx("ui_error"); MenuSystem.Toast("Pick an available track first", "warn"); return; }
                g.ShowScreen("select", new MenuArgs { next = mode });
            }, "next", null, "ui_select");
            nextBtn.Add(Parts.Icon(Icons.ArrowR, 30.4f)); nextBtn.Q<Label>().style.marginRight = 9f; nextBtn.Popp(); nextBtn.style.marginTop = 16f; opts.Add(nextBtn);
            side.Add(opts);

            var scroll = MK.Scroll(12.8f); scroll.style.flexGrow = 1f; scroll.Add(MK2.Grid(gridCells, 3, 17.6f, 17.6f));
            var leftCol = MK.Div(); leftCol.style.flexGrow = 1.7f; leftCol.style.flexBasis = 0f; leftCol.style.minWidth = 0f; leftCol.style.flexDirection = FlexDirection.Column; leftCol.pickingMode = PickingMode.Ignore;
            leftCol.style.marginTop = -12.8f; leftCol.style.marginLeft = -12.8f; leftCol.Add(scroll);
            var body = MK.Row(0, Align.Stretch); body.style.flexGrow = 1f; body.style.minHeight = 0f; body.style.paddingTop = 16f;
            leftCol.style.marginRight = 3f;
            body.Add(leftCol); var gapEl = MK.Div(); gapEl.style.width = 25.6f; gapEl.style.flexShrink = 0f; body.Add(gapEl); body.Add(side);
            renderInfo(); markSelected();
            var el = MK.Div();
            el.Add(Parts.Header(ctx, tt ? "Time Trial" : "Quick Race", back)); el.Add(body); el.Add(Parts.Hints(ctx, "move", "select", "back"));
            return new ScreenInst { el = el, onBack = back, backdrop = BackdropCfg.Plain };
        }

    }
}
