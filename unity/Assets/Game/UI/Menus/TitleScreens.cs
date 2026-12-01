// Title screen (logo, Play / Garage / Settings) and the mode-select screen (port of src/ui/menus/title.js).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public static class TitleScreens
    {
        static readonly float[] Tilts = { -5, 3, -2, 5, -4, 2, -5, 4, -2 };

        public static VisualElement BuildLogo()
        {
            var logo = MK.Col(0, Align.Stretch); logo.style.width = 496f; logo.style.maxWidth = new StyleLength(new Length(100f, LengthUnit.Percent)); logo.Tilt(-3f); logo.Popp();
            const string word = "DRIFTWOOD";
            var row = MK.Row(0, Align.Center, Justify.Center); row.style.height = 78.4f * 1.05f;
            for (int i = 0; i < word.Length; i++)
            {
                var l = MK.Title(word[i].ToString(), 78.4f, i < 5 ? MK.Sun : MK.Paper, 0.15f, 0.09f);
                l.style.marginLeft = -1.2f; l.style.marginRight = -1.2f;
                float r = Tilts[i]; l.style.rotate = new Rotate(Angle.Degrees(r)); l.style.translate = new Translate(0f, -r * 0.06f * 78.4f * 0.2f);
                l.style.opacity = 0f; int idx = i;
                Anim.Add(0.7f, k =>
                {
                    l.style.opacity = Mathf.Clamp01(k * 4f); l.style.translate = new Translate(0f, (-19f * (1f - k)) - r * 0.06f * 78.4f * 0.2f * k); float s = Mathf.LerpUnclamped(0.4f, 1f, k); l.style.scale = new Scale(new Vector3(s, s, 1f));
                    l.style.rotate = new Rotate(Angle.Degrees(Mathf.LerpUnclamped(r * 4f, r, k)));
                }, idx * 0.05f, Anim.BackOut, () => { l.style.scale = StyleKeyword.Null; });
                row.Add(l);
            }
            logo.Add(row);
            var line = MK.Row(0, Align.Center, Justify.Center); line.style.marginTop = 4f;
            Func<VisualElement> check = () => { var c = new CheckerView(6.4f); c.style.flexGrow = 1f; c.style.maxWidth = 51f; c.style.height = 12.8f; c.Border(1.9f, MK.Ink, 3.2f); c.style.backgroundColor = Color.white; return c; };
            var c1 = check(); c1.style.marginRight = 9.6f; line.Add(c1);
            var sub = MK.Title("GRAND PRIX", 27.2f, Color.white, 0.16f, 0.08f); sub.style.letterSpacing = 6.5f; sub.style.marginRight = -6f; line.Add(sub);
            var gp = MK.Row(0, Align.Center, Justify.Center); gp.style.width = 57f; gp.style.height = 57f; gp.style.marginLeft = 12f; gp.style.marginRight = 9.6f; gp.style.backgroundColor = MK.Coral; gp.Border(3.3f, MK.Ink, 60f); gp.style.borderBottomWidth = 3.3f + 2.7f;
            gp.style.rotate = new Rotate(Angle.Degrees(9f)); gp.Add(MK.Txt("GP", 27.2f, Color.white, 0.1f)); line.Add(gp);
            var c2 = check(); line.Add(c2);
            logo.Add(line);
            var wave = new SvgIcon(Icons.Wave); wave.style.width = new StyleLength(new Length(100f, LengthUnit.Percent)); wave.style.height = 36.8f; wave.style.marginTop = 1.6f; wave.Stretch = true; logo.Add(wave);
            return logo;
        }

        public static ScreenInst Title(Game g, MenuArgs a, ScreenCtx ctx)
        {
            var save = Save.Instance; Action onBackQuit = null;
            var el = MK.Div();
            var top = MK.Row(0, Align.FlexStart, Justify.FlexEnd); top.style.flexShrink = 0f;
            var cp = MK.CoinPill(ctx); cp.Popp(); top.Add(cp); el.Add(top);
            var main = MK.Col(0, Align.FlexStart); main.style.flexGrow = 1f; main.style.minHeight = 0f; main.style.justifyContent = Justify.Center; main.style.paddingLeft = 22.4f;
            var logo = BuildLogo(); logo.style.marginBottom = 25.6f; main.Add(logo);

            var btns = MK.Col(0, Align.Stretch); btns.style.minWidth = 272f; btns.style.alignSelf = Align.FlexStart; btns.style.marginBottom = 25.6f;
            var play = MK.Btn("Play", MK.Sun, 43.2f, () => { if (save.TierChosen) g.ShowScreen("mode"); else g.ShowScreen("tier", new MenuArgs { from = "title" }); }, "play", Parts.Icon(Icons.Play, 43.2f), "ui_select"); play.Default().Popp(); play.style.marginBottom = 14.4f;
            btns.Add(play);
            var row = MK.Row(0, Align.Stretch);
            var garage = MK.Btn("Garage", MK.Sea, 24.8f, () => g.ShowScreen("garage"), "garage", Parts.Icon(Icons.Garage, 24.8f)); garage.Popp(); garage.style.width = 160f; garage.style.flexShrink = 0f; garage.style.paddingLeft = 8f; garage.style.paddingRight = 8f; garage.style.marginRight = 12.8f;
            var settings = MK.Btn("Settings", MK.Leaf, 24.8f, () => g.ShowScreen("settings", new MenuArgs { from = "title" }), "settings", Parts.Icon(Icons.Gear, 24.8f)); settings.Popp(); settings.style.width = 160f; settings.style.flexShrink = 0f; settings.style.paddingLeft = 8f; settings.style.paddingRight = 8f;
            row.Add(garage); row.Add(settings); btns.Add(row);
            Action askQuit = () => MenuSystem.Confirm("Quit game?", "Leave Driftwood GP and close the window?", ok => { if (ok) Game.QuitApplication(); }, "Quit", "Stay", true);
            if (!Application.isMobilePlatform)       // phones leave through the OS; desktop gets a Quit button and Esc / B ask the same question
            {
                var quit = MK.Btn("Quit", Hex.Srgb(0x6b7d92), 19.2f, askQuit, "quit"); quit.Popp(); quit.style.marginTop = 12.8f; quit.style.width = 160f; quit.style.flexShrink = 0f; btns.Add(quit);
                onBackQuit = askQuit;
            }
            main.Add(btns);

            var st = save.state.stats;
            var stats = MK.Row(); stats.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.7f); stats.Radius(40f); stats.Pad(4f, 16f, 5f, 16f); stats.Popp();
            stats.Add(Parts.Trophy("gold", 24f));
            Func<string, VisualElement> t = s => MK.Txt(s, 16f, Color.white);
            Func<string, VisualElement> bold = s => { var l = MK.Txt(s, 16f, Color.white); l.style.marginLeft = 7f; return l; };
            stats.Add(bold(save.TrophyCount().ToString())); stats.Add(bold("trophies")); stats.Add(bold("•")); stats.Add(bold(st.races + " races")); stats.Add(bold("•")); stats.Add(bold(st.wins + " wins"));
            main.Add(stats);
            el.Add(main); el.Add(Parts.Hints(ctx, "move", "select"));
            return new ScreenInst
            {
                el = el, onBack = onBackQuit,
                backdrop = new BackdropCfg { mode = "diorama", x = 0.74f, y = 0.52f, zoom = 0.78f, focus = "kart" },
            };
        }

        public static ScreenInst Mode(Game g, MenuArgs a, ScreenCtx ctx)
        {
            var save = Save.Instance; var meta = MenuSystem.Instance.meta;
            int trophies = save.TrophyCount(), maxTrophies = Cups.All.Length * 3 * 0 + 6;
            maxTrophies = Cups.All.Length * 3;
            Func<string, Color, string, string, string, VisualElement, Action, string, Button> card = (key, bg, icon, title, blurb, foot, go, tiltKey) => null;
            var cards = new List<VisualElement>();
            Func<string, Color, string, string, string, string, string, Action, float, Button> mk = (key, bg, icon, title, blurb, footBold, footRest, go, tilt) =>
            {
                var c = MK.Card(key, go, 16f, 17.6f, "mode-card"); c.style.backgroundColor = bg; c.style.alignItems = Align.Center; c.style.minHeight = 272f; c.Tilt(tilt); c.Popp();
                var ic = new SvgIcon(icon).Box(83f, 83f); ic.style.marginBottom = 8f; c.Add(ic);
                var h = MK.Title(title, 27.5f, Color.white, 0.1f, 0.07f); h.style.marginBottom = 8f; c.Add(h);
                var p = MK.Txt(blurb, 17.6f, MK.Ink2, 0f, TextAnchor.MiddleCenter, true); p.style.maxWidth = 280f; c.Add(p);
                var foot = MK.Row(0, Align.Center, Justify.Center); foot.style.marginTop = StyleKeyword.Auto; foot.style.backgroundColor = Color.white; foot.Border(2.2f, MK.Ink, 40f); foot.Pad(1.6f, 14.4f, 3.2f, 14.4f); foot.style.alignSelf = Align.Center;
                if (footBold != null) { var b = MK.Txt(footBold, 16.8f, MK.Ink); b.style.marginRight = 5f; foot.Add(b); }
                foot.Add(MK.Txt(footRest, 16.8f, MK.Ink)); c.Add(foot); return c;
            };
            int records = 0; foreach (var t in TrackRegistry.List) if (save.Records(t.id).tt.time.HasValue) records++;
            var cup = mk("cup", Hex.Srgb(0xffe1db), Icons.Trophy("gold"), "Championship", "Race a full cup against seven rivals and fight for the trophy.", trophies.ToString(), " / " + maxTrophies + " trophies", () => { meta.draft.mode = "cup"; g.ShowScreen("cups"); }, -1.2f);
            var quick = mk("quick", Hex.Srgb(0xd9f4fb), Icons.Flag, "Quick Race", "Pick any unlocked track, set the laps, and go.", null, "Any track • 1–5 laps", () => { meta.draft.mode = "quick"; g.ShowScreen("tracks", new MenuArgs { mode = "quick" }); }, 0.8f);
            var tt = mk("tt", Hex.Srgb(0xfff0a6), Icons.Stopwatch, "Time Trial", "Solo against the clock with three chilis. Beat your own ghost.", records.ToString(), " records set", () => { meta.draft.mode = "tt"; g.ShowScreen("tracks", new MenuArgs { mode = "tt" }); }, -0.6f);
            int mine = Designer.CustomTracks.UserIds.Count;
            var designer = mk("designer", Hex.Srgb(0xe9dcff), Icons.Wrench, "Track Designer", "Chat with an AI designer to build a track of your own, then race it.", mine.ToString(), mine == 1 ? " track of yours" : " tracks of yours", () => g.ShowScreen("designer"), 1.0f);
            cup.Default();
            cards.Add(cup); cards.Add(quick); cards.Add(tt); cards.Add(designer);
            var grid = MK.Row(0, Align.Center); grid.style.flexGrow = 1f; grid.style.minHeight = 0f; grid.style.paddingLeft = 8f; grid.style.paddingRight = 8f;
            for (int i = 0; i < cards.Count; i++) { var c = cards[i]; c.style.flexGrow = 1f; c.style.flexBasis = 0f; c.style.minWidth = 0f; if (i > 0) c.style.marginLeft = 17.6f; grid.Add(c); }
            Action back = () => g.ShowScreen("title");
            // the driver level every race is set up for, and the way to change it
            var lvl = MK.Btn("Level: " + Tiers.Name(save.Tier), save.Tier == Tiers.Novice ? MK.Leaf : save.Tier == Tiers.Pro ? MK.Coral : MK.Sun, 20f, () => g.ShowScreen("tier", new MenuArgs { from = "mode" }), "tier", Parts.Icon(Icons.Gear, 20f));
            lvl.style.alignSelf = Align.Center; lvl.style.flexShrink = 0f; lvl.style.marginBottom = 6.4f; lvl.Popp();
            var el = MK.Div();
            el.Add(Parts.Header(ctx, "Choose a mode", back)); el.Add(grid); el.Add(lvl); el.Add(Parts.Hints(ctx, "move", "select", "back"));
            return new ScreenInst { el = el, onBack = back, backdrop = BackdropCfg.Plain };
        }
    }
}
