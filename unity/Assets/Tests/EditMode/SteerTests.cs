using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Tests
{
    /// <summary>Steering helpers of the touch schemes (SteerMath.cs): the editable response curve, the tap / hold arrow buttons and the slider mapping,
    /// plus how tilt uses the curve.</summary>
    public class SteerTests
    {
        static void AssertMonotone(float[] p, string what)
        {
            float prev = 0f;
            for (int i = 0; i <= 200; i++)
            {
                float v = ResponseCurve.Evaluate(p, i / 200f);
                Assert.GreaterOrEqual(v, prev - 1e-5f, what + ": never decreasing (x " + i / 200f + ")");
                Assert.That(v, Is.InRange(0f, 1f), what + ": stays in 0..1"); prev = v;
            }
        }

        [Test]
        public void PresetsAreValidMonotoneAndStandardIsTheOldTiltCurve()
        {
            foreach (var pr in ResponseCurve.Presets)
            {
                Assert.IsTrue(ResponseCurve.IsValid(pr.pts), pr.id); AssertMonotone(pr.pts, pr.id);
                Assert.AreEqual(pr.id, ResponseCurve.PresetOf(pr.pts));
                Assert.AreEqual(0f, ResponseCurve.Evaluate(pr.pts, 0f), 1e-5f); Assert.AreEqual(1f, ResponseCurve.Evaluate(pr.pts, 1f), 1e-5f);
                for (int i = 0; i < ResponseCurve.Count; i++) Assert.AreEqual(pr.pts[i * 2 + 1], ResponseCurve.Evaluate(pr.pts, pr.pts[i * 2]), 1e-4f, pr.id + ": passes through its points");
            }
            Assert.AreEqual("standard", ResponseCurve.PresetOf(ResponseCurve.Default));
            for (float x = 0f; x <= 1f; x += 0.05f)
            {
                Assert.AreEqual(Mathf.Pow(x, 1.35f), ResponseCurve.Evaluate(ResponseCurve.Default, x), 0.02f, "default keeps the feel of the old n^1.35 tilt curve at " + x);
                Assert.AreEqual(x, ResponseCurve.Evaluate(ResponseCurve.PresetPoints("linear"), x), 1e-3f, "linear is linear");
            }
            Assert.Less(ResponseCurve.Evaluate(ResponseCurve.PresetPoints("progressive"), 0.3f), ResponseCurve.Evaluate(ResponseCurve.Default, 0.3f), "progressive: gentler near the centre");
            Assert.Greater(ResponseCurve.Evaluate(ResponseCurve.PresetPoints("quick"), 0.3f), 0.3f, "quick: sharper than linear near the centre");
            Assert.AreNotSame(ResponseCurve.Default, ResponseCurve.Default, "Default hands out copies (settings must not share one array)");
        }

        [Test]
        public void InvalidCurvesAreRejectedAndSanitizedToTheDefault()
        {
            Assert.IsFalse(ResponseCurve.IsValid(null)); Assert.IsFalse(ResponseCurve.IsValid(new float[4]));
            Assert.IsFalse(ResponseCurve.IsValid(new[] { 0.5f, 0.5f, 0.25f, 0.3f, 0.75f, 0.8f }), "x out of order");
            Assert.IsFalse(ResponseCurve.IsValid(new[] { 0.25f, 0.6f, 0.5f, 0.3f, 0.75f, 0.8f }), "y going down");
            Assert.IsFalse(ResponseCurve.IsValid(new[] { 0.25f, 0.2f, 0.27f, 0.3f, 0.75f, 0.8f }), "points closer than MinGap");
            Assert.IsFalse(ResponseCurve.IsValid(new[] { 0.25f, float.NaN, 0.5f, 0.5f, 0.75f, 0.8f }), "NaN");
            Assert.IsFalse(ResponseCurve.IsValid(new[] { 0.25f, 0.2f, 0.5f, 0.5f, 0.75f, 1.4f }), "y above 1");
            Assert.IsFalse(ResponseCurve.IsValid(new[] { 0.25f, 0.2f, 0.5f, 0.5f, 0.98f, 0.9f }), "too close to the fixed end");
            Assert.AreEqual("standard", ResponseCurve.PresetOf(ResponseCurve.Sanitize(new[] { 1f, 2f, 3f })));
            var ok = new[] { 0.1f, 0.05f, 0.4f, 0.2f, 0.9f, 0.95f };
            var s = ResponseCurve.Sanitize(ok); Assert.AreEqual(ok, s); Assert.AreNotSame(ok, s);
            Assert.AreEqual("custom", ResponseCurve.PresetOf(ok));
            Assert.AreEqual(0.5f, ResponseCurve.Evaluate(null, 0.5f), "no curve = linear");
        }

        [Test]
        public void MovingAPointAlwaysLeavesAValidMonotoneCurve()
        {
            var rng = new System.Random(7); var p = ResponseCurve.Default;
            for (int n = 0; n < 2000; n++)
            {
                int i = rng.Next(-1, ResponseCurve.Count + 1);
                p = ResponseCurve.MovePoint(p, i, (float)rng.NextDouble() * 1.4f - 0.2f, (float)rng.NextDouble() * 1.4f - 0.2f);
                Assert.IsTrue(ResponseCurve.IsValid(p), "valid after move " + n + ": " + string.Join(",", p));
                if (n % 50 == 0) AssertMonotone(p, "random curve " + n);
            }
            // a free move lands exactly where asked
            var q = ResponseCurve.MovePoint(ResponseCurve.Default, 1, 0.45f, 0.3f);
            Assert.AreEqual(0.45f, q[2], 1e-6f); Assert.AreEqual(0.3f, q[3], 1e-6f);
            // y is held between the neighbours, x keeps MinGap
            q = ResponseCurve.MovePoint(ResponseCurve.Default, 1, 0.1f, 0.99f);
            Assert.AreEqual(ResponseCurve.Default[0] + ResponseCurve.MinGap, q[2], 1e-5f); Assert.AreEqual(ResponseCurve.Default[5], q[3], 1e-5f);
        }

        [Test]
        public void ArrowButtonsTapForASmallTurnHoldForFullLock()
        {
            var b = new ButtonSteer { rampTime = 0.3f }; const float dt = 1f / 60f;
            float peak = 0f; for (int i = 0; i < 5; i++) peak = b.Update(dt, false, true);          // ~83 ms tap
            Assert.That(peak, Is.InRange(0.15f, 0.4f), "a tap is a partial turn");
            int frames = 0; while (b.value > 0f && frames < 60) { b.Update(dt, false, false); frames++; }
            Assert.Less(frames, 5, "letting go returns faster than the turn built up");
            for (int i = 0; i < 17; i++) b.Update(dt, false, true);
            Assert.Less(b.value, 1f); Assert.Greater(b.value, 0.9f, "nearly full lock just before rampTime");
            for (int i = 0; i < 3; i++) b.Update(dt, false, true); Assert.AreEqual(1f, b.value, "full lock after holding rampTime");
            for (int i = 0; i < 4; i++) b.Update(dt, true, false); Assert.Greater(b.value, 0f, "the other arrow first unwinds the turn...");
            for (int i = 0; i < 30; i++) b.Update(dt, true, false); Assert.AreEqual(-1f, b.value, "...then turns the other way");
            b.Update(dt, true, true); Assert.Greater(b.value, -1f, "both arrows = straighten up");
            var fast = new ButtonSteer { rampTime = 0.05f }; for (int i = 0; i < 4; i++) fast.Update(dt, true, false);
            Assert.AreEqual(-1f, fast.value, "a short ramp time is (almost) the old instant arrows");
        }

        [Test]
        public void SliderMapsKnobOffsetThroughDeadZoneTravelAndCurve()
        {
            var lin = ResponseCurve.PresetPoints("linear");
            Assert.AreEqual(0f, SliderSteer.Map(0f, 70f, lin)); Assert.AreEqual(0f, SliderSteer.Map(3f, 70f, lin), "dead zone");
            Assert.AreEqual(1f, SliderSteer.Map(70f, 70f, lin), 1e-5f); Assert.AreEqual(-1f, SliderSteer.Map(-90f, 70f, lin), 1e-5f, "clamped beyond the travel");
            Assert.AreEqual(-SliderSteer.Map(40f, 70f, lin), SliderSteer.Map(-40f, 70f, lin), 1e-6f, "symmetric");
            Assert.AreEqual(1f, SliderSteer.Map(40f, 40f, lin), 1e-5f, "shorter travel = more sensitive");
            float prev = 0f; for (float o = 0f; o <= 70f; o += 1f) { float v = SliderSteer.Map(o, 70f, ResponseCurve.Default); Assert.GreaterOrEqual(v, prev); prev = v; }
            Assert.Less(SliderSteer.Map(35f, 70f, ResponseCurve.PresetPoints("progressive")), SliderSteer.Map(35f, 70f, lin), "the curve applies");
        }

        [Test]
        public void TiltUsesTheEditedCurve()
        {
            var s = TiltSettings.Default; s.points = ResponseCurve.PresetPoints("linear");
            Assert.AreEqual((15f - 2f) / (28f - 2f), TiltMath.MapSteer(15f, s), 1e-3f, "linear curve: straight ramp from the dead zone to full lock");
            Assert.AreEqual(0f, TiltMath.MapSteer(1.5f, s)); Assert.AreEqual(-1f, TiltMath.MapSteer(-40f, s), 1e-5f);
            float lin = TiltMath.MapSteer(12f, s);
            s.points = ResponseCurve.PresetPoints("progressive"); Assert.Less(TiltMath.MapSteer(12f, s), lin);
            s.invert = true; Assert.Less(TiltMath.MapSteer(12f, s), 0f, "invert still applies");
            Assert.AreEqual((12f - 2f) / 26f, TiltMath.InputFraction(12f, s), 1e-4f);
            var save = new SaveSettings { tiltCurve = ResponseCurve.PresetPoints("quick") };
            var t = new TiltInput(); t.ApplySettings(save); Assert.AreEqual("quick", ResponseCurve.PresetOf(t.steering.settings.points));
        }

        [Test]
        public void SliderSchemeResolvesOnTouchDevicesOnly()
        {
            Assert.AreEqual(ControlScheme.Slider, GameInput.Resolve("slider", true, true));
            Assert.AreEqual(ControlScheme.Slider, GameInput.Resolve("slider", false, true));
            Assert.AreEqual(ControlScheme.KeyboardPad, GameInput.Resolve("slider", true, false));
        }

        [Test]
        public void GameInputBlendsTheTouchSteeringInputs()
        {
            var gi = new GameInput(); gi.SetScheme(ControlScheme.Touch);
            gi.ApplySettings(new SaveSettings { buttonRamp = 0.5f });
            gi.touch.right = true; float s = 0f; for (int i = 0; i < 6; i++) s = gi.Poll(1f / 60f).steer;
            Assert.That(s, Is.InRange(0.1f, 0.3f), "arrow held 0.1 s with a 0.5 s ramp");
            gi.touch.right = false; for (int i = 0; i < 30; i++) s = gi.Poll(1f / 60f).steer; Assert.AreEqual(0f, s);
            gi.SetScheme(ControlScheme.Slider); gi.ApplySettings(new SaveSettings { sliderTravel = 80f, sliderCurve = ResponseCurve.PresetPoints("linear") });
            gi.touch.sliderHeld = true; gi.touch.sliderOffset = -80f; Assert.AreEqual(-1f, gi.Poll(1f / 60f).steer, 1e-5f);
            gi.touch.sliderOffset = 40f; Assert.AreEqual(SliderSteer.Map(40f, 80f, ResponseCurve.PresetPoints("linear")), gi.Poll(1f / 60f).steer, 1e-5f);
            gi.touch.sliderHeld = false; Assert.AreEqual(0f, gi.Poll(1f / 60f).steer, "released slider: straight");
            Assert.AreEqual(1f, gi.Poll(1f / 60f).throttle, "touch schemes auto-accelerate");
        }
    }
}
