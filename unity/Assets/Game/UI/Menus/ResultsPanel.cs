// In-race results panel (rendered into the HUD's results host): positions, times, points, coin count-up, records, next actions.
// Port of src/ui/menus/results.js. Hooked in through HudHandlers.renderResults (Game.StartRace). The panel owns a navigation layer while it is up;
// Meta.OnDispose releases it when the race is torn down.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    public static class ResultsPanel
    {
        sealed class Live { public NavLayer nav; public ScaledLayer layer; public List<Parts.CountHandle> counts = new List<Parts.CountHandle>(); }
        static readonly Dictionary<Race, Live> live = new Dictionary<Race, Live>();

        public static void Release(Race race)
        {
            Live l; if (race == null || !live.TryGetValue(race, out l)) return;
            live.Remove(race);
            foreach (var c in l.counts) c.Skip();
            if (MenuSystem.Instance != null) MenuSystem.Instance.nav.Remove(l.nav);
            if (l.layer != null) l.layer.Remove();
        }

        static Button Act(string label, Color c, float font, Action a, string key, bool def = false)
        {
            var b = MK.Btn(label, c, font, a, key, null, "ui_select"); b.Popp(); if (def) b.Default(); b.style.marginLeft = 5.6f; b.style.marginRight = 5.6f; b.style.marginTop = 3f; b.style.marginBottom = 3f; return b;
        }

        public static void Render(Game g, RaceResults res, VisualElement host)
        {
            var race = g.race; if (race == null) return;
            Release(race);
            host.Clear();
            var m = Meta.ResultsOf(res) ?? new ResultsMeta { kind = "quick" };
            var meta = MenuSystem.Instance.meta; string kind = m.kind; var p = res.player; bool tt = kind == "tt";
            var lv = new Live(); live[race] = lv;
            var layer = new ScaledLayer(host, "results", false); lv.layer = layer; layer.content.pickingMode = PickingMode.Ignore;
            var wrap = MK.Div("menu"); wrap.Inset(); wrap.style.alignItems = Align.Center; wrap.style.justifyContent = Justify.Center; layer.content.Add(wrap);

            var card = MK.Panel(); card.style.width = 768f; card.style.maxWidth = new StyleLength(new Length(96f, LengthUnit.Percent)); card.style.maxHeight = new StyleLength(new Length(94f, LengthUnit.Percent)); card.style.overflow = Overflow.Hidden;
            card.style.paddingTop = 14.4f; card.style.paddingBottom = 17.6f; card.style.paddingLeft = 22.4f; card.style.paddingRight = 22.4f; card.Tilt(-0.6f);
            // title
            var title = MK.Row(); title.Popp();
            var pos = MK.Title(p != null ? Fmt.Ord[Mathf.Clamp(p.entry.position, 1, 8) - 1] : "", 52.8f, MK.Coral, 0.08f, 0.06f); pos.style.minWidth = 70f; pos.style.marginRight = 12.8f; pos.style.rotate = new Rotate(Angle.Degrees(-4f)); title.Add(pos);
            var tc = MK.Col(0, Align.FlexStart);
            tc.Add(MK.Txt(res.trackName, 32f, MK.Ink, 0f, TextAnchor.MiddleLeft));
            string sub = (tt ? "Time Trial" : kind == "cup" ? "Race " + ((m.hasCup ? m.cupRaceIndex : 0) + 1) + " of " + (m.hasCup ? m.cupRaceCount.ToString() : "") : "Quick Race") + " • " + res.laps + (res.laps == 1 ? " lap" : " laps");
            tc.Add(MK.Txt(sub, 16.8f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, true)); title.Add(tc); card.Add(title);

            if (tt) card.Add(TimeTrialBody(res, m, p)); else card.Add(RaceTable(res, kind));

            if (p != null)
            {
                var coins = MK.Row(0, Align.Center); coins.style.marginTop = 9.6f; coins.style.backgroundColor = Color.white; coins.Border(2.2f, MK.Ink, 16f); coins.Pad(5.6f, 14.4f, 5.6f, 14.4f); coins.Popp();
                var cd = MK.CoinDot(38f); cd.style.marginRight = 11f; coins.Add(cd);
                var cc = MK.Col(0, Align.FlexStart); cc.Add(MK.Txt(p.coinsCollected + " collected", 15.2f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, true));
                if (m.coinBonus > 0) cc.Add(MK.Txt("+ " + m.coinBonus + " finish bonus", 15.2f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, true));
                coins.Add(cc);
                var cn = MK.Row(0, Align.Center); cn.style.marginLeft = StyleKeyword.Auto; var plus = MK.Txt("+", 32f, MK.Gold); var n = MK.Txt("0", 32f, MK.Gold); cn.Add(plus); cn.Add(n); coins.Add(cn);
                lv.counts.Add(Parts.CountUp(v => n.text = Fmt.Coins(v), m.coinsAwarded, 0, 1.1f, true, 0.2f));
                card.Add(coins);
            }

            var btns = MK.Row(0, Align.Center, Justify.Center); btns.style.flexWrap = Wrap.Wrap; btns.style.marginTop = 4f;
            Action menu = null;
            if (kind == "cup")
            {
                var cup = meta.cup; bool fin = cup != null && cup.finished;
                btns.Add(Act(fin ? "See final results" : "Standings", MK.Sun, 28.8f, () => g.EndRace("cupStandings"), "continue", true));
            }
            else if (tt)
            {
                btns.Add(Act("Retry", MK.Sun, 28.8f, () => g.RestartRace(), "retry", true));
                btns.Add(Act("Tracks", MK.Sea, 24f, () => g.EndRace("tracks", new MenuArgs { mode = "tt" }), "tracks"));
                btns.Add(Act("Menu", MK.Coral, 24f, () => g.EndRace("mode"), "menu")); menu = () => g.EndRace("mode");
            }
            else
            {
                btns.Add(Act("Race again", MK.Sun, 28.8f, () => g.RestartRace(), "again", true));
                var rmeta = g.raceMeta as RaceMeta; string back = rmeta != null && rmeta.returnTo == "designer" ? "designer" : null;      // a Track Designer test drive goes back to the designer
                if (back != null) { btns.Add(Act("Designer", MK.Sea, 24f, () => g.EndRace("designer"), "tracks")); btns.Add(Act("Menu", MK.Coral, 24f, () => g.EndRace("mode"), "menu")); menu = () => g.EndRace("designer"); }
                else
                {
                    btns.Add(Act("Tracks", MK.Sea, 24f, () => g.EndRace("tracks", new MenuArgs { mode = "quick" }), "tracks"));
                    btns.Add(Act("Menu", MK.Coral, 24f, () => g.EndRace("mode"), "menu")); menu = () => g.EndRace("mode");
                }
            }
            card.Add(btns); wrap.Add(card);
            Anim.Add(0.5f, k => { float s = Mathf.LerpUnclamped(0.7f, 1f, k); card.style.scale = new Scale(new Vector3(s, s, 1f)); card.style.opacity = Mathf.Clamp01(k * 4f); }, 0f, Anim.BackOut, () => card.style.scale = StyleKeyword.Null);
            int pi = 0; card.Query<VisualElement>(className: "pop").ForEach(e => Anim.Pop(e, pi++));
            // android back / Esc on the panel behaves like the Menu button (not for cups: use the button)
            lv.nav = MenuSystem.Instance.nav.Push(layer.root, menu, null, null, true);
            lv.nav.pendingFocus = true;
            MK.Sfx(p != null && p.entry.position <= 3 ? "finish" : "ui_move", 0.7f);
        }

        // ------------------------------------------------------------------ race table
        static VisualElement RaceTable(RaceResults res, string kind)
        {
            var t = MK.Col(0, Align.Stretch); t.style.marginTop = 6f;
            Func<float, string, TextAnchor, Color, float, Label> cell = (w, s, a, c, f) => { var l = MK.Txt(s, f, c, 0f, a); l.style.width = w; l.style.flexShrink = 0f; return l; };
            var head = MK.Row(0, Align.Center); head.style.paddingLeft = 6.4f; head.style.paddingRight = 6.4f; head.style.paddingBottom = 3f;
            head.Add(cell(27f, "", TextAnchor.MiddleLeft, MK.Ink2, 12.5f)); head.Add(cell(45f, "", TextAnchor.MiddleLeft, MK.Ink2, 12.5f));
            var hn = cell(0f, "RACER", TextAnchor.MiddleLeft, MK.Ink2, 12.5f); hn.style.width = StyleKeyword.Auto; hn.style.flexGrow = 1f; hn.style.letterSpacing = 1f; head.Add(hn);
            head.Add(cell(83f, "TIME", TextAnchor.MiddleRight, MK.Ink2, 12.5f)); head.Add(cell(80f, "BEST LAP", TextAnchor.MiddleRight, MK.Ink2, 12.5f)); head.Add(cell(51f, kind == "cup" ? "POINTS" : "PTS", TextAnchor.MiddleRight, MK.Ink2, 12.5f));
            t.Add(head);
            foreach (var e in res.entries)
            {
                var row = MK.Row(0, Align.Center); row.Popp(); row.style.paddingLeft = 6.4f; row.style.paddingRight = 6.4f; row.style.paddingTop = 1.6f; row.style.paddingBottom = 1.6f; row.style.height = 36f;
                if (e.isPlayer) { row.style.backgroundColor = Hex.Srgb(0xfff0a8); row.Radius(9.6f); row.Border(2.1f, MK.Ink, 9.6f); row.style.marginTop = 1.6f; row.style.marginBottom = 1.6f; }
                else { row.style.borderTopWidth = 1.6f; row.style.borderTopColor = MK.Dash; }
                // rank (medal for the top three)
                var rk = MK.Row(0, Align.Center, Justify.Center); rk.style.width = 27f; rk.style.flexShrink = 0f;
                if (e.position <= 3) { var med = MK.Row(0, Align.Center, Justify.Center); med.style.width = 24f; med.style.height = 24f; med.style.backgroundColor = e.position == 1 ? Hex.Srgb(0xffd60a) : e.position == 2 ? Hex.Srgb(0xd7e0ea) : Hex.Srgb(0xf0a066); med.Border(1.6f, MK.Ink, 24f); med.Add(MK.Txt(e.position.ToString(), 15f, MK.Ink)); rk.Add(med); }
                else rk.Add(MK.Txt(e.position.ToString(), 18.4f, MK.Coral));
                row.Add(rk);
                var img = MK.Div(); img.style.width = 45f; img.style.height = 33.7f; img.style.marginRight = 6f; img.Border(1.8f, MK.Ink, 7.2f); img.style.overflow = Overflow.Hidden; img.style.backgroundColor = Hex.Srgb(0xcfeefa); MK2.SetImage(img, Portraits.Driver(e.driverId, e.kartId)); row.Add(img);
                var nm = MK.Row(); nm.style.flexGrow = 1f; nm.style.flexShrink = 1f; nm.style.minWidth = 0f; nm.Add(MK.Txt(e.name, e.isPlayer ? 18f : 16.3f, MK.Ink, 0f, TextAnchor.MiddleLeft));
                if (e.isPlayer) { var you = MK.Row(0, Align.Center, Justify.Center); you.style.backgroundColor = MK.Ink; you.Radius(10f); you.Pad(1f, 8f, 1.5f, 8f); you.style.marginLeft = 8f; you.Add(MK.Txt("YOU", 9.8f, Color.white)); nm.Add(you); }
                row.Add(nm);
                row.Add(cell(83f, e.finished ? Fmt.Time(e.time) : "DNF", TextAnchor.MiddleRight, MK.Ink, e.isPlayer ? 18f : 16.3f)); row.Add(cell(80f, Fmt.Time(e.bestLap), TextAnchor.MiddleRight, MK.Ink2, 16.3f));
                row.Add(cell(51f, e.points > 0 ? "+" + e.points : "", TextAnchor.MiddleRight, MK.Green, 16.3f));
                t.Add(row);
            }
            return t;
        }

        // ------------------------------------------------------------------ time trial body
        static VisualElement TimeTrialBody(RaceResults res, ResultsMeta m, PlayerResult p)
        {
            var body = MK.Col(0, Align.Stretch); body.style.marginTop = 8f;
            var big = MK.Col(0, Align.Center); big.style.backgroundColor = Color.white; big.Border(2.2f, MK.Ink, 16f); big.Pad(6.4f, 12.8f, 8f, 12.8f); big.Popp();
            big.Add(MK.Txt("Total time", 16f, MK.Ink2, 0f, TextAnchor.MiddleCenter, false, true));
            big.Add(MK.Txt(p != null ? Fmt.Time(p.entry.time) : "--:--.--", 54.4f, MK.Ink));
            bool hasRec = m.hasRecord; var rec = m.record;
            if (hasRec && rec.prevTime.HasValue) { float d = p.entry.time - (float)rec.prevTime.Value; big.Add(MK.Txt(Fmt.Delta(d) + " vs best " + Fmt.Time(rec.prevTime), 16.8f, rec.newTime ? MK.Green : MK.Red, 0f, TextAnchor.MiddleCenter, false, true)); }
            if (hasRec && rec.newTime)
            {
                var badge = MK.Row(0, Align.Center, Justify.Center); badge.style.position = Position.Absolute; badge.style.top = -14f; badge.style.right = -8f; badge.style.backgroundColor = MK.Coral; badge.Border(2.1f, MK.Ink, 40f); badge.style.borderBottomWidth = 4f; badge.Pad(1f, 13f, 2.5f, 13f);
                badge.Add(MK.Txt(rec.prevTime.HasValue ? "NEW RECORD!" : "FIRST RECORD!", 18.4f, Color.white, 0.07f)); badge.style.rotate = new Rotate(Angle.Degrees(6f)); big.Add(badge); badge.Popp();
            }
            body.Add(big);
            var laps = MK.Col(0, Align.Stretch); laps.style.marginTop = 9.6f;
            if (p != null)
                for (int i = 0; i < p.lapTimes.Count; i++)
                {
                    bool best = Mathf.Approximately(p.lapTimes[i], m.bestLap);
                    var r = MK.Row(0, Align.Center); r.style.borderTopWidth = 1.6f; r.style.borderTopColor = MK.Dash; r.style.paddingTop = 2.4f; r.style.paddingBottom = 2.4f; r.style.paddingLeft = 9.6f; r.style.paddingRight = 9.6f; r.Popp();
                    var l = MK.Txt("Lap " + (i + 1), 17.6f, best ? MK.Green : MK.Ink, 0f, TextAnchor.MiddleLeft); l.style.flexGrow = 1f; r.Add(l);
                    r.Add(MK.Txt(Fmt.Time(p.lapTimes[i]), 17.6f, best ? MK.Green : MK.Ink, 0f, TextAnchor.MiddleRight));
                    var tag = MK.Row(0, Align.Center, Justify.Center); tag.style.width = 48f; tag.style.marginLeft = 9.6f;
                    if (best) { var chip = MK.Row(0, Align.Center, Justify.Center); chip.style.backgroundColor = MK.Sun; chip.Border(1.2f, MK.Ink, 20f); chip.Pad(0, 7f, 1f, 7f); chip.Add(MK.Txt("BEST", 11.2f, MK.Ink)); tag.Add(chip); }
                    r.Add(tag); laps.Add(r);
                }
            body.Add(laps);
            var notes = MK.Row(0, Align.Center, Justify.Center); notes.style.flexWrap = Wrap.Wrap; notes.style.marginTop = 8f;
            float prevLap = hasRec && rec.prevLap.HasValue ? (float)rec.prevLap.Value : float.PositiveInfinity;
            if (hasRec && rec.newLap) notes.Add(MK.Chip("New best lap!", MK.Sun, 13.6f, true));
            else notes.Add(MK.Chip("Best lap " + Fmt.Time(Mathf.Min(prevLap, m.bestLap > 0f ? m.bestLap : float.PositiveInfinity)), MK.Sea, 13.6f));
            if (m.newGhost) { var gc = MK.Chip("Ghost saved", MK.Sea, 13.6f, false, true); gc.style.marginLeft = 8f; gc.Insert(0, Parts.Icon(Icons.Ghost, 17f)); notes.Add(gc); }
            body.Add(notes);
            return body;
        }
    }
}
