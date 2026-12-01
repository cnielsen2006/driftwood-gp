// Championship screens: cup select, driver level (tier), pre-race intro card, standings between races, final podium ceremony (port of src/ui/menus/championship.js).
// Cups cope with tracks that are not available yet: a cup with no available track shows "Coming soon", a cup with fewer tracks than its definition just has
// fewer races (the unavailable ones are greyed in the track strip).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public static class ChampionshipScreens
    {
        static string TrophyName(string t) { return t == "gold" ? "Gold trophy" : t == "silver" ? "Silver trophy" : "Bronze trophy"; }

        // ------------------------------------------------------------------ cup select
        static readonly int[] CupTints = { 0xfff0a6, 0xe8d9ff, 0xc9efff, 0xffd9c9, 0xd2f5c8, 0xffe0f0 };
        public static ScreenInst Cups(Game g, MenuArgs args, ScreenCtx ctx)
        {
            var meta = MenuSystem.Instance.meta; var save = Save.Instance; Action back = () => g.ShowScreen("mode");
            int cupCount = DriftwoodGP.Data.Cups.All.Length; const int PerRow = 3; bool twoRows = cupCount > PerRow;
            float F = cupCount <= 2 ? 1.12f : twoRows ? 0.6f : 0.84f; var cards = new List<VisualElement>();      // three cups side by side: smaller cards; more than three: rows of three, smaller again
            int ci = 0;
            foreach (var cup in DriftwoodGP.Data.Cups.All)
            {
                var cupL = cup; bool unlocked = save.CupUnlocked(cup.id); var avail = meta.CupTracks(cup.id); bool playable = unlocked && avail.Count > 0;
                var reqCup = cup.unlock != null ? DriftwoodGP.Data.Cups.ById(cup.unlock.cup) : null;
                var c = MK.Card("cup-" + cup.id, null, 16f * F, 14.4f * F, "cup-card", "none"); c.style.backgroundColor = playable ? Hex.Srgb(CupTints[ci % CupTints.Length]) : Hex.Srgb(0xd9d2bd);
                c.style.overflow = Overflow.Hidden; c.Tilt(cupCount > 2 ? (ci % PerRow - 1) * 0.7f : ci == 0 ? -0.9f : 0.9f); c.Popp();
                var head = MK.Row(0, Align.Center, Justify.SpaceBetween);
                head.Add(MK.Title(cup.name, 33.6f * F, Color.white, 0.1f, 0.07f)); head.Add(MK.Chip((avail.Count > 0 ? avail.Count : cup.tracks.Length) + ((avail.Count > 0 ? avail.Count : cup.tracks.Length) == 1 ? " race" : " races"), MK.Sea, 13.6f * F)); c.Add(head);
                var strip = MK.Row(0, Align.FlexStart); strip.style.marginTop = 12.8f * F;
                for (int i = 0; i < cup.tracks.Length; i++)
                {
                    string id = cup.tracks[i]; var info = TrackRegistry.Info(id); bool av = info != null && info.available;
                    var cell = MK.Col(0, Align.Stretch); cell.style.flexGrow = 1f; cell.style.flexBasis = 0f; cell.style.minWidth = 0f; if (i > 0) cell.style.marginLeft = 11.2f * F; if (!av) cell.style.opacity = 0.6f;
                    var th = new TrackThumb(id); th.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); th.Aspect(1.6f); th.Border(2.1f, MK.Ink, 9.6f); cell.Add(th);
                    var nm = MK.Txt(info != null ? info.name : id, 14.4f * F, MK.Ink); nm.style.marginTop = 4f; nm.style.whiteSpace = WhiteSpace.Normal; cell.Add(nm); strip.Add(cell);
                }
                c.Add(strip);
                var tr = MK.Row(0, Align.Center); tr.style.marginTop = 12.8f * F; tr.style.backgroundColor = new Color(1, 1, 1, 0.7f); tr.Border(2.1f, MK.Ink, 12.8f); tr.Pad(4.8f, 12.8f, 4.8f, 12.8f);
                var tl = MK.Txt("Trophies", 16f * F, MK.Ink2, 0f, TextAnchor.MiddleLeft); tl.style.flexGrow = 1f; tr.Add(tl);
                foreach (var d in Tiers.Ids)         // one trophy per level; the level being played is the dark label
                {
                    var r = save.CupResult(cup.id, d); var col = MK.Col(0, Align.Center); col.style.marginLeft = 14.4f * F; if (d != save.Tier) col.style.opacity = 0.62f;
                    col.Add(Parts.Trophy(r != null ? r.trophy : null, 40f * F)); col.Add(MK.Txt(Tiers.Name(d), 12.8f * F, d == save.Tier ? MK.Ink : MK.Ink2, 0f, TextAnchor.MiddleCenter, false, true)); tr.Add(col);
                }
                c.Add(tr);
                if (!playable)
                {
                    var lk = MK.Col(0, Align.Center); lk.Inset(); lk.style.justifyContent = Justify.Center; lk.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.95f); lk.Radius(12.8f); lk.Pad(16f, 16f, 16f, 16f);
                    lk.Add(Parts.Icon(unlocked ? Icons.Flag : Icons.Lock, 54f)); var b = MK.Title(unlocked ? "Coming soon" : "Locked", 27.2f * F, Color.white, 0f, 0.08f); lk.Add(b);
                    var em = MK.Txt(unlocked ? "Tracks are on their way" : "Finish on the podium in the " + (reqCup != null ? reqCup.name : "previous cup"), 15.2f * F, Color.white, 0f, TextAnchor.MiddleCenter, true, false); em.style.maxWidth = 320f; lk.Add(em); c.Add(lk);
                }
                var ni = MK.Info(c); ni.sfx = "none"; bool play = playable;
                ni.action = () =>
                {
                    if (!play) { MK.Sfx("ui_error"); Anim.Shake(c); MenuSystem.Toast(unlocked ? "No tracks available yet" : "Win a podium in the " + (reqCup != null ? reqCup.name : "previous cup") + " to unlock", "warn"); return; }
                    MK.Sfx("ui_select"); meta.draft.cupId = cupL.id; meta.draft.mode = "cup"; g.ShowScreen("select", new MenuArgs { next = "cup" });
                };
                c.clicked += () => ni.Fire();
                cards.Add(c); ci++;
            }
            cards[0].Default();
            VisualElement grid;
            if (!twoRows)
            {
                grid = MK.Row(0, Align.Center); grid.style.flexGrow = 1f; grid.style.minHeight = 0f; grid.style.paddingLeft = 10f; grid.style.paddingRight = 10f;
                for (int i = 0; i < cards.Count; i++) { var c = cards[i]; c.style.flexGrow = 1f; c.style.flexBasis = 0f; c.style.minWidth = 0f; if (i > 0) c.style.marginLeft = cards.Count > 2 ? 16f : 28.8f; grid.Add(c); }
            }
            else
            {
                // rows of three; every card has the width of a third of the row, a short last row is centred
                grid = MK.Col(0, Align.Stretch); grid.style.flexGrow = 1f; grid.style.minHeight = 0f; grid.style.justifyContent = Justify.Center; grid.style.paddingLeft = 70f; grid.style.paddingRight = 70f;
                VisualElement row = null;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (i % PerRow == 0) { row = MK.Row(0, Align.Center, Justify.Center); if (i > 0) row.style.marginTop = 14f; grid.Add(row); }
                    var c = cards[i]; c.style.flexGrow = 0f; c.style.flexShrink = 0f; c.style.width = new StyleLength(new Length(31.6f, LengthUnit.Percent)); c.style.minWidth = 0f; if (i % PerRow > 0) c.style.marginLeft = new StyleLength(new Length(2.6f, LengthUnit.Percent)); row.Add(c);
                }
            }
            var el = MK.Div(); el.Add(Parts.Header(ctx, "Championship", back, Tiers.Name(save.Tier) + " level  •  Pick a cup")); el.Add(grid); el.Add(Parts.Hints(ctx, "move", "select", "back"));
            return new ScreenInst { el = el, onBack = back, backdrop = BackdropCfg.Plain };
        }

        // ------------------------------------------------------------------ driver level (tier)
        /// <summary>Novice / Amateur / Pro: one profile-wide choice (Tiers.cs). Shown once before the first race (from the title) and from the mode screen;
        /// Settings and the quick-race screen have the same choice as pills.</summary>
        public static ScreenInst Tier(Game g, MenuArgs args, ScreenCtx ctx)
        {
            var save = Save.Instance; bool first = !save.TierChosen; string from = args.from ?? (first ? "title" : "mode");
            Action back = () => g.ShowScreen(from);
            var cards = new List<VisualElement>(); int i = 0;
            foreach (var d in Tiers.Ids)
            {
                var info = Meta.Diff(d); string dd = d;
                Color bg = d == Tiers.Novice ? Hex.Srgb(0xcdf5df) : d == Tiers.Pro ? Hex.Srgb(0xffd9d4) : Hex.Srgb(0xfff0a6); Color col = d == Tiers.Novice ? MK.Leaf : d == Tiers.Pro ? MK.Coral : MK.Sun;
                var c = MK.Card("tier-" + d, () => { save.SetTier(dd); g.ShowScreen("mode"); }, 16f, 17.6f, "diff-card"); c.style.backgroundColor = bg; c.style.alignItems = Align.Center; c.style.minHeight = 296f; c.Popp();
                if (i == 0) c.Tilt(-1f); else if (i == Tiers.Ids.Length - 1) c.Tilt(1f);
                var bars = MK.Row(); bars.style.marginBottom = 9.6f;
                for (int k = 0; k < Tiers.Ids.Length; k++) { var b = MK.Div(); b.style.width = 19.2f; b.style.height = 32f; b.style.marginLeft = 3.2f; b.style.marginRight = 3.2f; b.style.backgroundColor = k <= i ? col : Color.white; b.Border(2.1f, MK.Ink, 5.6f); bars.Add(b); }
                c.Add(bars);
                var h = MK.Title(info.name, 35.2f, Color.white, 0.1f, 0.07f); h.style.marginBottom = 9.6f; c.Add(h);
                var p = MK.Txt(info.blurb, 17.6f, MK.Ink2, 0f, TextAnchor.MiddleCenter, true); p.style.maxWidth = 240f; p.style.marginBottom = 12.8f; c.Add(p);
                int won = 0, cups = 0; foreach (var cup in DriftwoodGP.Data.Cups.All) { cups++; var r = save.CupResult(cup.id, d); if (r != null && r.trophy != null) won++; }
                var tp = MK.Row(0, Align.Center, Justify.Center); tp.style.marginTop = StyleKeyword.Auto; tp.style.backgroundColor = Color.white; tp.Border(2.1f, MK.Ink, 40f); tp.Pad(1.6f, 14.4f, 1.6f, 6.4f);
                var ic = Parts.Trophy(won > 0 ? "gold" : null, 32f); ic.style.marginRight = 8f; tp.Add(ic);
                tp.Add(MK.Txt(!first && d == save.Tier ? "Your level  •  " + won + " / " + cups : won + " / " + cups + " trophies", 15.2f, MK.Ink, 0f, TextAnchor.MiddleLeft, false, false));
                c.Add(tp);
                if (d == save.Tier) c.Default();
                cards.Add(c); i++;
            }
            var grid = MK.Row(0, Align.Center); grid.style.flexGrow = 1f; grid.style.minHeight = 0f; grid.style.paddingLeft = 32f; grid.style.paddingRight = 32f;
            for (int k = 0; k < cards.Count; k++) { var c = cards[k]; c.style.flexGrow = 1f; c.style.flexBasis = 0f; c.style.minWidth = 0f; if (k > 0) c.style.marginLeft = 28.8f; grid.Add(c); }
            var el = MK.Div(); el.Add(Parts.Header(ctx, "Driver level", back, first ? "Pick the one that fits you. You can change it any time." : "Every race and cup is set up for your level")); el.Add(grid); el.Add(Parts.Hints(ctx, "move", "select", "back"));
            return new ScreenInst { el = el, onBack = back, backdrop = BackdropCfg.Plain };
        }

        // ------------------------------------------------------------------ pre-race intro
        public static ScreenInst Intro(Game g, MenuArgs args, ScreenCtx ctx)
        {
            var meta = MenuSystem.Instance.meta; var cup = meta.cup; var save = Save.Instance;
            if (cup == null) { var empty = MK.Div(); empty.schedule.Execute(() => g.ShowScreen("mode")); return new ScreenInst { el = empty }; }
            var tinfo = meta.TrackInfo(cup.currentTrack) ?? new MetaTrack { id = cup.currentTrack, name = cup.currentTrack, theme = "beach" };
            var pal = ThemePals.Get(tinfo.theme); int laps = meta.TrackLaps(tinfo.id);
            Action leave = () =>
            {
                Action doLeave = () => { meta.QuitCup(); g.ShowScreen(cup.racesDone > 0 ? "mode" : "select", cup.racesDone > 0 ? null : new MenuArgs { next = "cup" }); };
                if (cup.racesDone > 0) MenuSystem.Confirm("Quit the championship?", "You will forfeit this cup: standings and rewards are lost.", ok => { if (ok) doLeave(); }, "Forfeit cup", "Keep going", true);
                else doLeave();
            };
            var card = MK.Panel(); card.style.width = 576f; card.style.maxWidth = new StyleLength(new Length(94f, LengthUnit.Percent)); card.style.paddingTop = 16f; card.style.paddingBottom = 19f; card.style.paddingLeft = 25.6f; card.style.paddingRight = 25.6f;
            card.style.alignItems = Align.Center; card.Tilt(-0.8f); card.Popp();
            var badge = MK.Row(0, Align.Center, Justify.Center); badge.style.backgroundColor = MK.Coral; badge.Border(2.1f, MK.Ink, 40f); badge.style.borderBottomWidth = 4f; badge.Pad(1f, 16f, 3f, 16f); badge.Add(MK.Txt("Race " + (cup.index + 1) + " of " + cup.raceCount, 20.8f, Color.white, 0.08f)); card.Add(badge);
            var th = new TrackThumb(tinfo.id); th.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); th.style.height = Mathf.Min(232f, 0.29f * ctx.canvas.y); th.Border(2.7f, MK.Ink, 12.8f); th.style.marginTop = 9.6f; card.Add(th);
            var h2 = MK.Title(tinfo.name, 44.8f, MK.Sun, 0.1f, 0.07f); h2.style.marginTop = 9.6f; card.Add(h2);
            var chips = MK.Row(0, Align.Center, Justify.Center); chips.style.flexWrap = Wrap.Wrap; chips.style.marginTop = 9.6f;
            Action<VisualElement> addChip = c => { c.style.marginLeft = 4f; c.style.marginRight = 4f; chips.Add(c); };
            addChip(MK.Chip(pal.name, pal.accent)); addChip(MK.Chip(laps + " laps", MK.Sea)); addChip(MK.Chip("8 racers", MK.Sea));
            double? best = null; double bv; if (save.Records(tinfo.id).race.times.TryGetValue(laps, out bv)) best = bv; if (best.HasValue) addChip(MK.Chip("Best " + Fmt.Time(best), MK.Sea, 13.6f, true));
            card.Add(chips);
            var rivalsBox = MK.Col(0, Align.Stretch); rivalsBox.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); rivalsBox.style.marginTop = 9.6f;
            var rl = MK.Txt("Your rivals", 15.2f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, false); rl.style.alignSelf = Align.Center; rivalsBox.Add(rl);
            var rrow = MK.Row(0, Align.FlexStart, Justify.Center); rrow.style.marginTop = 4f;
            foreach (var r in cup.rivals)
            {
                var cell = MK.Col(0, Align.Stretch); cell.style.width = 53f; cell.style.marginLeft = 4f; cell.style.marginRight = 4f;
                var img = MK.Div(); img.style.width = 53f; img.style.height = 40f; img.Border(1.5f, MK.Ink, 7f); img.style.overflow = Overflow.Hidden; img.style.backgroundColor = Hex.Srgb(0xcfeefa); MK2.SetImage(img, Portraits.Driver(r.driverId, r.kartId)); cell.Add(img);
                var n = MK.Txt(r.name, 11.5f, MK.Ink); n.style.marginTop = 1.5f; n.style.overflow = Overflow.Hidden; n.style.textOverflow = TextOverflow.Ellipsis; cell.Add(n); rrow.Add(cell);
            }
            rivalsBox.Add(rrow); card.Add(rivalsBox);
            var start = MK.Btn("Start race", MK.Sun, 40f, () => meta.StartNextCupRace(), "start", Parts.Icon(Icons.Flag, 40f), "ui_select"); start.Default(); start.style.marginTop = 6.4f; card.Add(start);
            var wrap = MK.Div(); wrap.style.flexGrow = 1f; wrap.style.minHeight = 0f; wrap.style.alignItems = Align.Center; wrap.style.justifyContent = Justify.Center; wrap.Add(card);
            var el = MK.Div(); el.Add(Parts.Header(ctx, cup.def.name, leave, Meta.Diff(cup.difficulty).name)); el.Add(wrap); el.Add(Parts.Hints(ctx, "move", "select", "back"));
            return new ScreenInst { el = el, onBack = leave, backdrop = BackdropCfg.Plain };
        }

        // ------------------------------------------------------------------ standings between races
        public static ScreenInst Standings(Game g, MenuArgs args, ScreenCtx ctx)
        {
            var meta = MenuSystem.Instance.meta; var cup = meta.cup;
            if (cup == null) { var empty = MK.Div(); empty.schedule.Execute(() => g.ShowScreen("mode")); return new ScreenInst { el = empty }; }
            var rows = cup.Standings(); int done = cup.racesDone; var counters = new List<(Label cell, int from, int to)>();
            var card = MK.Panel(); card.style.width = 640f; card.style.maxWidth = new StyleLength(new Length(96f, LengthUnit.Percent)); card.style.paddingTop = 14.4f; card.style.paddingBottom = 16f; card.style.paddingLeft = 19.2f; card.style.paddingRight = 19.2f; card.Tilt(-0.5f); card.Popp();
            Func<VisualElement> rowEl = () => { var r = MK.Row(0, Align.Center); r.style.paddingLeft = 6.4f; r.style.paddingRight = 6.4f; return r; };
            Func<string, float, TextAnchor, Color, float, Label> cellL = (t, w, a, c, f) => { var l = MK.Txt(t, f, c, 0f, a); l.style.width = w; l.style.flexShrink = 0f; return l; };
            var head = rowEl(); head.style.paddingBottom = 4.8f;
            head.Add(cellL("", 25.6f, TextAnchor.MiddleLeft, MK.Ink2, 12.5f)); head.Add(cellL("", 41.6f, TextAnchor.MiddleLeft, MK.Ink2, 12.5f)); head.Add(cellL("", 51.2f, TextAnchor.MiddleLeft, MK.Ink2, 12.5f));
            var hn = cellL("RACER", 0f, TextAnchor.MiddleLeft, MK.Ink2, 12.5f); hn.style.flexGrow = 1f; hn.style.width = StyleKeyword.Auto; hn.style.letterSpacing = 1f; head.Add(hn);
            head.Add(cellL("RACE", 48f, TextAnchor.MiddleRight, MK.Ink2, 12.5f)); head.Add(cellL("POINTS", 57.6f, TextAnchor.MiddleRight, MK.Ink2, 12.5f)); card.Add(head);
            int idx = 0;
            foreach (var r in rows)
            {
                int mv = r.prevRank - r.rank;
                var row = rowEl(); row.Popp(); row.style.paddingTop = 2f; row.style.paddingBottom = 2f; row.style.height = 49f;
                if (r.isPlayer) { row.style.backgroundColor = Hex.Srgb(0xfff0a8); row.Radius(9.6f); row.Border(2.1f, MK.Ink, 9.6f); row.style.marginTop = 1.6f; row.style.marginBottom = 1.6f; }
                else { row.style.borderTopWidth = 1.6f; row.style.borderTopColor = MK.Dash; }
                row.Add(cellL(r.rank.ToString(), 25.6f, TextAnchor.MiddleCenter, MK.Coral, 22.9f));
                row.Add(cellL(mv > 0 ? "▲" + mv : mv < 0 ? "▼" + (-mv) : "–", 41.6f, TextAnchor.MiddleLeft, mv > 0 ? MK.Green : mv < 0 ? MK.Red : MK.Ink2, 13.2f));
                var img = MK.Div(); img.style.width = 46f; img.style.height = 34.5f; img.style.marginRight = 5f; img.Border(1.9f, MK.Ink, 8f); img.style.overflow = Overflow.Hidden; img.style.backgroundColor = Hex.Srgb(0xcfeefa); MK2.SetImage(img, Portraits.Driver(r.driverId, r.kartId)); row.Add(img);
                var nameRow = MK.Row(); nameRow.style.flexGrow = 1f; nameRow.style.flexShrink = 1f; nameRow.style.minWidth = 0f; nameRow.Add(MK.Txt(r.name, 17.6f, MK.Ink, 0f, TextAnchor.MiddleLeft));
                if (r.isPlayer) { var you = MK.Row(0, Align.Center, Justify.Center); you.style.backgroundColor = MK.Ink; you.Radius(11f); you.Pad(1.5f, 8.8f, 2f, 8.8f); you.style.marginLeft = 8f; you.Add(MK.Txt("YOU", 10.5f, Color.white)); nameRow.Add(you); }
                row.Add(nameRow);
                row.Add(cellL(r.last > 0 ? "+" + r.last : "", 48f, TextAnchor.MiddleRight, MK.Green, 17.6f));
                var tot = cellL((r.points - r.last).ToString(), 57.6f, TextAnchor.MiddleRight, MK.Ink, 20.2f); row.Add(tot); counters.Add((tot, r.points - r.last, r.points));
                card.Add(row); idx++;
            }
            bool finished = cup.finished;
            var go = MK.Btn(finished ? "Final results" : "Next race", MK.Sun, 32f, () => g.ShowScreen(finished ? "cupPodium" : "cupIntro"), "continue", null, "ui_select");
            go.Add(Parts.Icon(Icons.ArrowR, 32f)); go.Q<Label>().style.marginRight = 8f; go.Default(); go.Popp(); go.style.marginTop = 14f;
            var wrap = MK.Col(0, Align.Center); wrap.style.flexGrow = 1f; wrap.style.minHeight = 0f; wrap.style.justifyContent = Justify.Center; wrap.Add(card); wrap.Add(go);
            var el = MK.Div(); el.Add(Parts.Header(ctx, "Standings", null, cup.def.name + " • after race " + done + " of " + cup.raceCount)); el.Add(wrap); el.Add(Parts.Hints(ctx, "select"));
            var handles = new List<Parts.CountHandle>();
            for (int i = 0; i < counters.Count; i++) { var c = counters[i]; handles.Add(Parts.CountUp(v => c.cell.text = v.ToString(), c.to, c.from, 0.7f, false, 0.45f + i * 0.06f)); }
            MK.Sfx("ui_move", 0.4f);
            return new ScreenInst { el = el, onBack = null, backdrop = BackdropCfg.Plain, music = "results", dispose = () => { foreach (var h in handles) if (h.tween != null) h.tween.Cancel(); } };
        }

        // ------------------------------------------------------------------ final podium
        public static ScreenInst Podium(Game g, MenuArgs args, ScreenCtx ctx)
        {
            var meta = MenuSystem.Instance.meta; var cup = meta.cup;
            if (cup == null || cup.final == null) { var empty = MK.Div(); empty.schedule.Execute(() => g.ShowScreen("mode")); return new ScreenInst { el = empty }; }
            var f = cup.final; int place = f.place; bool podium = place <= 3;
            string headline = place == 1 ? "Champion!" : podium ? "On the podium!" : "Race complete";
            int total = cup.coins + (f.credited ? f.bonus : 0);
            var card = MK.Panel(); card.style.width = 576f; card.style.flexShrink = 1f; card.style.paddingTop = 16f; card.style.paddingBottom = 19f; card.style.paddingLeft = 20.8f; card.style.paddingRight = 20.8f; card.Tilt(-0.7f); card.Popp();
            var head = MK.Row(); var tro = Parts.Trophy(f.trophy, 83f); tro.style.marginRight = 12.8f; head.Add(tro);
            var hc = MK.Col(0, Align.FlexStart); hc.style.flexShrink = 1f; hc.Add(MK.Title(headline, 38.4f, MK.Sun, 0.1f, 0.07f, TextAnchor.MiddleLeft));
            var sub = MK.Txt(podium ? "You finished " + Fmt.Ord[place - 1] + " in the " + cup.def.name + " • " + TrophyName(f.trophy) : "You finished " + Fmt.OrdOf(place) + " in the " + cup.def.name + ". Try again!", 16f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, true); sub.style.marginTop = 3f; hc.Add(sub);
            head.Add(hc); card.Add(head);
            var list = MK.Col(0, Align.Stretch); list.style.marginTop = 12.8f;
            for (int i = 0; i < f.standings.Count; i += 2)
            {
                var pair = MK.Row(0, Align.Stretch);
                for (int j = 0; j < 2 && i + j < f.standings.Count; j++)
                {
                    var s = f.standings[i + j]; var r = MK.Row(0, Align.Center); r.style.flexGrow = 1f; r.style.flexBasis = 0f; r.style.minWidth = 0f; r.style.paddingTop = 1.6f; r.style.paddingBottom = 1.6f; r.style.paddingLeft = 6.4f; r.style.paddingRight = 6.4f; r.style.borderTopWidth = 1.6f; r.style.borderTopColor = MK.Dash;
                    if (j == 1) r.style.marginLeft = 19.2f; if (s.isPlayer) { r.style.backgroundColor = Hex.Srgb(0xfff0a8); r.Radius(8f); }
                    var rk = MK.Txt(s.rank.ToString(), 16f, MK.Coral, 0f, TextAnchor.MiddleLeft); rk.style.width = 22f; r.Add(rk);
                    var nm = MK.Row(); nm.style.flexGrow = 1f; nm.style.flexShrink = 1f; nm.style.minWidth = 0f; nm.Add(MK.Txt(s.name, 16f, MK.Ink, 0f, TextAnchor.MiddleLeft));
                    if (s.isPlayer) { var you = MK.Row(0, Align.Center, Justify.Center); you.style.backgroundColor = MK.Ink; you.Radius(10f); you.Pad(1f, 7f, 1.5f, 7f); you.style.marginLeft = 6f; you.Add(MK.Txt("YOU", 9.6f, Color.white)); nm.Add(you); }
                    r.Add(nm); r.Add(MK.Txt(s.points + " pts", 14.4f, MK.Ink2)); pair.Add(r);
                }
                list.Add(pair);
            }
            card.Add(list);
            var rewards = MK.Row(0, Align.Center); rewards.style.flexWrap = Wrap.Wrap; rewards.style.marginTop = 12.8f; rewards.style.backgroundColor = Color.white; rewards.Border(2.2f, MK.Ink, 14.4f); rewards.Pad(6.4f, 12.8f, 6.4f, 12.8f);
            Func<string, string, VisualElement> rw = (l, v) => { var c = MK.Col(0, Align.FlexStart); c.style.marginRight = 19f; c.Add(MK.Txt(l, 14.4f, MK.Ink2, 0f, TextAnchor.MiddleLeft)); c.Add(MK.Txt(v, 20.8f, MK.Ink, 0f, TextAnchor.MiddleLeft)); return c; };
            rewards.Add(rw("Race coins", Fmt.Coins(cup.coins))); rewards.Add(rw("Cup bonus", "+" + Fmt.Coins(f.bonus)));
            var tot = MK.Row(0, Align.Center); tot.style.marginLeft = StyleKeyword.Auto; var cd = MK.CoinDot(19f); cd.style.marginRight = 6f; tot.Add(cd); var tl = MK.Txt("Total", 17f, MK.Ink2); tl.style.marginRight = 7f; tot.Add(tl);
            var coinsEl = MK.Txt("0", 28.8f, MK.Gold); tot.Add(coinsEl); rewards.Add(tot); card.Add(rewards);
            foreach (var uid in f.unlocked)
            {
                var ub = MK.Row(0, Align.Center); ub.style.backgroundColor = MK.Leaf; ub.Border(2.4f, MK.Ink, 14.4f); ub.style.borderBottomWidth = 4.8f; ub.Pad(6.4f, 12.8f, 6.4f, 12.8f); ub.style.marginTop = 11f; ub.Popp();
                var st = Parts.Icon(Icons.Star, 38f); st.style.marginRight = 11f; ub.Add(st);
                var uc = MK.Col(0, Align.FlexStart); uc.style.flexShrink = 1f; uc.Add(MK.Txt(DriftwoodGP.Data.Cups.ById(uid).name + " unlocked!", 20.8f, Color.white, 0.06f, TextAnchor.MiddleLeft)); uc.Add(MK.Txt("New tracks are open in Championship, Quick Race and Time Trial.", 14.4f, Color.white, 0.05f, TextAnchor.MiddleLeft, true, false)); ub.Add(uc); card.Add(ub);
            }
            Action done = () => { meta.QuitCup(); g.ShowScreen("mode"); };
            var go = MK.Btn("Continue", MK.Sun, 32f, done, "done", null, "ui_select"); go.Add(Parts.Icon(Icons.ArrowR, 32f)); go.Q<Label>().style.marginRight = 8f; go.Default(); go.style.alignSelf = Align.FlexEnd; go.style.marginTop = 8f; card.Add(go);
            var slot = MK.Div(); slot.style.flexGrow = 1f; slot.style.minHeight = 192f;
            var wrap = MK.Row(0, Align.Center); wrap.style.flexGrow = 1f; wrap.style.minHeight = 0f; card.style.maxHeight = new StyleLength(new Length(100f, LengthUnit.Percent));
            var cardWrap = MK.Div(); cardWrap.style.width = 576f; cardWrap.style.flexShrink = 1f; cardWrap.style.maxHeight = new StyleLength(new Length(100f, LengthUnit.Percent)); cardWrap.Add(card); card.style.width = new StyleLength(new Length(100f, LengthUnit.Percent));
            var slotWrap = MK.Div(); slotWrap.style.flexGrow = 1f; slotWrap.style.alignSelf = Align.Stretch; slotWrap.style.marginLeft = 25.6f; slotWrap.Add(slot); slot.style.flexGrow = 1f;
            wrap.Add(cardWrap); wrap.Add(slotWrap);
            var el = MK.Div(); el.Add(wrap); el.Add(Parts.Hints(ctx, "select"));
            var count = Parts.CountUp(v => coinsEl.text = "+" + Fmt.Coins(v), total, 0, 1.4f);
            MK.Sfx(podium ? "finish" : "ui_move");
            // 3D podium of the top three
            var podiumList = new List<PodiumEntry>(); for (int i = 0; i < Mathf.Min(3, f.standings.Count); i++) podiumList.Add(new PodiumEntry { kartId = f.standings[i].kartId, driverId = f.standings[i].driverId, place = i + 1, isPlayer = f.standings[i].isPlayer });
            var inst = new ScreenInst { el = el, onBack = null, music = "results", backdrop = new BackdropCfg { mode = "podium", slot = slot }, dispose = () => { if (count.tween != null) count.tween.Cancel(); } };
            el.schedule.Execute(() => { if (g.backdrop != null) g.backdrop.SetPodium(podiumList); }).StartingIn(1);
            return inst;
        }
    }
}
