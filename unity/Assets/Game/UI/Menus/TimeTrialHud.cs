// Time-trial overlay (record, best lap, live lap time, live gap to the ghost, lap-split flashes); port of src/ui/menus/ttHud.js.
// An IHudModule: Meta adds it to the HUD when a time-trial race starts; it lives in hud.root (the safe-area overlay) in HUD pixels, like the web .tt-hud.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    public sealed class TimeTrialHud : IHudModule
    {
        readonly Race race; readonly GhostPlayer ghost; readonly TimeTrialRecord rec; readonly bool hasGhostData;
        VisualElement el, flash; Label recL, bestL, lapL, gapL, flashSmall, flashBig; float acc; Action off1, off2; Tween flashTween; HudView hud;

        public TimeTrialHud(Race race, GhostPlayer ghost, TimeTrialRecord rec, bool hasGhostData)
        {
            this.race = race; this.ghost = ghost; this.rec = rec ?? new TimeTrialRecord(); this.hasGhostData = hasGhostData;
        }

        static Label Row(VisualElement parent, string label, string value, float valueSize, out Label val, bool now = false)
        {
            var r = MK.Row(0, Align.FlexEnd, Justify.SpaceBetween);
            r.Add(MK.Txt(label, 11f, Hex.Srgb(0x6b7d92), 0f, TextAnchor.LowerLeft)); var l = r.ElementAt(0); (l as Label).style.letterSpacing = 1f;
            val = MK.Txt(value, valueSize, Ui(MK.Ink), 0f, TextAnchor.LowerRight); r.Add(val); parent.Add(r); return val;
        }
        static Color Ui(Color c) { return c; }

        public void Attach(HudView hud, Race r)
        {
            this.hud = hud;
            el = MK.Div(); el.style.position = Position.Absolute; el.style.left = 18f; el.style.top = Game.Instance != null && Game.Instance.input.scheme != ControlScheme.KeyboardPad ? 128f : 176f; el.style.width = 196f;
            el.style.backgroundColor = MK.Paper; el.Border(4f, MK.Ink, 16f); el.style.borderBottomWidth = 9f; el.Pad(6f, 12f, 8f, 12f); el.style.rotate = new Rotate(Angle.Degrees(-1.5f));
            double? best = rec.laps == race.laps ? rec.time : null;
            var tr = MK.Row(0, Align.Center, Justify.SpaceBetween);
            var tl = MK.Txt("TIME TRIAL", 13f, MK.Coral, 0f, TextAnchor.MiddleLeft); tl.style.letterSpacing = 2f; tr.Add(tl);
            if (ghost != null) tr.Add(new SvgIcon(Icons.Ghost).Box(20f, 20f));
            el.Add(tr);
            Row(el, "RECORD", best.HasValue ? Fmt.Time(best) : "--:--.--", 15f, out recL);
            Row(el, "BEST LAP", Fmt.Time(rec.bestLap), 15f, out bestL);
            Row(el, "THIS LAP", "0:00.00", 18f, out lapL, true);
            Row(el, ghost != null ? "VS GHOST" : "GHOST", ghost != null ? "0.00" : "none yet", 15f, out gapL);
            hud.root.Add(el);
            flash = MK.Col(0, Align.Center); flash.style.position = Position.Absolute; flash.style.left = 0; flash.style.right = 0; flash.style.top = new StyleLength(new Length(24f, LengthUnit.Percent)); flash.style.opacity = 0f;
            flashSmall = MK.Title("", 28f, Color.white, 0.18f, 0.14f); flashBig = MK.Title("", 40f, MK.Sun, 0.15f, 0.13f); flash.Add(flashSmall); flash.Add(flashBig); hud.root.Add(flash);
            hud.SetPositionVisible(false);
            off1 = Events.Bus.On("lap", d =>
            {
                if (d.race != race || d.racer == null || !d.racer.isPlayer) return;
                double? b = rec.bestLap; float t = d.lapTime; bool better = !b.HasValue || t < b.Value;
                string txt = Fmt.Time(t); if (b.HasValue) txt += "  (" + Fmt.Delta(t - (float)b.Value) + ")";
                Show(txt, better ? "good" : "bad", better && b.HasValue ? "BEST LAP!" : "LAP " + d.lap);
                if (better) MK.Sfx("item_ready", 0.6f);
            });
            off2 = Events.Bus.On("results", d => { if (d.race == race) { if (flashTween != null) flashTween.Cancel(); flash.style.opacity = 0f; } });
        }

        void Show(string text, string cls, string title)
        {
            flashSmall.text = title; flashBig.text = text; flashBig.style.color = cls == "good" ? Hex.Srgb(0x8ef0b8) : Hex.Srgb(0xffb3ac);
            if (flashTween != null) flashTween.Cancel();
            flashTween = Anim.Add(2.6f, k =>
            {
                float op = k < 0.1f ? k / 0.1f : k < 0.85f ? 1f : 1f - (k - 0.85f) / 0.15f;
                float s = k < 0.1f ? Mathf.Lerp(0.6f, 1.1f, k / 0.1f) : k < 0.18f ? Mathf.Lerp(1.1f, 1f, (k - 0.1f) / 0.08f) : 1f;
                flash.style.opacity = op; flash.style.scale = new Scale(new Vector3(s, s, 1f)); flash.style.translate = new Translate(0f, k > 0.85f ? -14f * (k - 0.85f) / 0.15f : 0f);
            }, 0f, Anim.Linear);
        }

        public void Update(float dt)
        {
            var p = race.player; if (p == null || el == null) return;
            acc += dt; if (acc < 0.09f) return; acc = 0f;
            float lap = p.finished ? 0f : (race.phase == RacePhase.Countdown ? 0f : race.time - p.lapStart);
            lapL.text = Fmt.Time(lap);
            if (ghost != null && race.phase == RacePhase.Racing && !p.finished)
            {
                float gap = ghost.GapAt(p.dist, race.time); gapL.text = Fmt.Delta(gap); gapL.style.color = gap <= 0f ? MK.Green : Hex.Srgb(0xd63a2e);
            }
        }

        public void Dispose()
        {
            if (off1 != null) off1(); if (off2 != null) off2(); off1 = off2 = null;
            if (flashTween != null) flashTween.Cancel();
            if (el != null) el.RemoveFromHierarchy(); if (flash != null) flash.RemoveFromHierarchy();
        }
    }
}
