using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Tests
{
    /// <summary>Tilt steering maths: pure functions, so the whole chain (gravity vector -> roll -> neutral / calibration -> dead zone / curve -> steer)
    /// is verified here without a phone. See TiltMath.cs for the sensor conventions.</summary>
    public class TiltTests
    {
        static readonly ScreenOrientation[] Orientations = { ScreenOrientation.Portrait, ScreenOrientation.PortraitUpsideDown, ScreenOrientation.LandscapeLeft, ScreenOrientation.LandscapeRight };

        [Test]
        public void GravityRollIsRecoveredInEveryOrientationAndAtAnyPitch()
        {
            foreach (var o in Orientations)
                foreach (float pitch in new[] { 0f, 20f, 45f, 60f, 70f })
                    for (float roll = -80f; roll <= 80f; roll += 10f)
                    {
                        float conf;
                        float got = TiltMath.GravityRollDeg(TiltMath.SynthGravity(roll, pitch, o), o, out conf);
                        Assert.AreEqual(roll, got, 0.01f, o + " pitch " + pitch + " roll " + roll);
                        Assert.Greater(conf, 0.5f, "confident while the screen is not nearly flat (pitch " + pitch + ")");
                    }
        }

        [Test]
        public void NearlyFlatDeviceHasNoRollConfidence()
        {
            float conf;
            TiltMath.GravityRollDeg(TiltMath.SynthGravity(10f, 89f, ScreenOrientation.LandscapeLeft), ScreenOrientation.LandscapeLeft, out conf);
            Assert.Less(conf, 0.1f, "lying flat: gravity says nothing about roll");
            TiltMath.GravityRollDeg(TiltMath.SynthGravity(10f, 90f, ScreenOrientation.LandscapeLeft), ScreenOrientation.LandscapeLeft, out conf);
            Assert.AreEqual(0f, conf, 1e-3f);
        }

        [Test]
        public void ConventionsMatchTheInputSystemSensors()
        {
            float c;
            // phone upright in landscape-left (top of the device pointing to the player's left): gravity along the device's -x ... as the Input System reports it
            // (pull-down convention): the reading for a level landscape-left device is (-1, 0, 0)
            Assert.AreEqual(0f, TiltMath.GravityRollDeg(new Vector3(-1, 0, 0), ScreenOrientation.LandscapeLeft, out c), 1e-4f);
            Assert.AreEqual(0f, TiltMath.GravityRollDeg(new Vector3(1, 0, 0), ScreenOrientation.LandscapeRight, out c), 1e-4f);
            Assert.AreEqual(0f, TiltMath.GravityRollDeg(new Vector3(0, -1, 0), ScreenOrientation.Portrait, out c), 1e-4f);
            // turning the wheel clockwise (as the player sees it) by 30 degrees in portrait: the screen's up vector tilts right => gravity gets a +x component
            Assert.AreEqual(30f, TiltMath.GravityRollDeg(new Vector3(Mathf.Sin(30 * Mathf.Deg2Rad), -Mathf.Cos(30 * Mathf.Deg2Rad), 0), ScreenOrientation.Portrait, out c), 1e-3f);
            // the same physical turn in landscape-left: device x axis is the screen's up, device -y is the screen's right
            Assert.AreEqual(30f, TiltMath.GravityRollDeg(new Vector3(-Mathf.Cos(30 * Mathf.Deg2Rad), -Mathf.Sin(30 * Mathf.Deg2Rad), 0), ScreenOrientation.LandscapeLeft, out c), 1e-3f);
            // compensated sensor (the Input System rotated the data into screen axes) == uncompensated data with the matching orientation
            var uncomp = TiltMath.SynthGravity(25f, 30f, ScreenOrientation.LandscapeLeft);
            var comp = Quaternion.Euler(0, 0, 90) * uncomp;           // CompensateDirectionProcessor for LandscapeLeft
            Assert.AreEqual(TiltMath.GravityRollDeg(uncomp, ScreenOrientation.LandscapeLeft, out c), TiltMath.GravityRollDeg(comp, ScreenOrientation.Portrait, out c), 1e-3f);
            uncomp = TiltMath.SynthGravity(-35f, 10f, ScreenOrientation.LandscapeRight);
            comp = Quaternion.Euler(0, 0, 270) * uncomp;
            Assert.AreEqual(TiltMath.GravityRollDeg(uncomp, ScreenOrientation.LandscapeRight, out c), TiltMath.GravityRollDeg(comp, ScreenOrientation.Portrait, out c), 1e-3f);
        }

        [Test]
        public void SteerMappingDeadZoneFullLockCurveAndInvert()
        {
            var s = TiltSettings.Default;
            Assert.AreEqual(0f, TiltMath.MapSteer(0f, s)); Assert.AreEqual(0f, TiltMath.MapSteer(1.9f, s)); Assert.AreEqual(0f, TiltMath.MapSteer(-2f, s));
            Assert.AreEqual(1f, TiltMath.MapSteer(28f, s), 1e-4f); Assert.AreEqual(-1f, TiltMath.MapSteer(-28f, s), 1e-4f);
            Assert.AreEqual(1f, TiltMath.MapSteer(80f, s)); Assert.AreEqual(-1f, TiltMath.MapSteer(-80f, s));
            float prev = 0f; for (float a = 3f; a <= 28f; a += 1f) { float v = TiltMath.MapSteer(a, s); Assert.Greater(v, prev, "monotonic at " + a); prev = v; }
            for (float a = 3f; a <= 60f; a += 3.7f) Assert.AreEqual(-TiltMath.MapSteer(a, s), TiltMath.MapSteer(-a, s), 1e-5f, "odd symmetric");
            Assert.Less(TiltMath.MapSteer(15f, s), 15f / 28f, "gentle curve: less steering than linear near the centre");
            s.invert = true; Assert.AreEqual(-1f, TiltMath.MapSteer(28f, s), 1e-4f);
            s = TiltSettings.Default; s.fullLockDeg = 14f; Assert.AreEqual(1f, TiltMath.MapSteer(14f, s), 1e-4f, "sensitivity = full lock angle");
        }

        [Test]
        public void SteeringIsRelativeToTheCalibratedNeutralNotTheAbsoluteRoll()
        {
            var t = new TiltSteering(); var o = ScreenOrientation.LandscapeLeft;
            // the player holds the phone rolled 12 degrees at race start: that is "straight"
            for (int i = 0; i < 30; i++) t.Update(1f / 60f, true, TiltMath.SynthGravity(12f, 30f, o), o, false, 0f);
            Assert.AreEqual(0f, t.steer, 0.02f, "neutral captured on the first frames");
            for (int i = 0; i < 60; i++) t.Update(1f / 60f, true, TiltMath.SynthGravity(12f + 20f, 30f, o), o, false, 0f);
            Assert.Greater(t.steer, 0.6f, "20 degrees clockwise from neutral steers right");
            for (int i = 0; i < 60; i++) t.Update(1f / 60f, true, TiltMath.SynthGravity(12f - 20f, 30f, o), o, false, 0f);
            Assert.Less(t.steer, -0.6f, "counter-clockwise steers left");
            // Calibrate button: re-centre at the current pose
            t.Calibrate();
            for (int i = 0; i < 60; i++) t.Update(1f / 60f, true, TiltMath.SynthGravity(12f - 20f, 30f, o), o, false, 0f);
            Assert.AreEqual(0f, t.steer, 0.03f);
        }

        [Test]
        public void SmoothingHasNoVisibleLag()
        {
            var t = new TiltSteering(); var o = ScreenOrientation.LandscapeRight;
            for (int i = 0; i < 20; i++) t.Update(1f / 60f, true, TiltMath.SynthGravity(0f, 30f, o), o, false, 0f);
            for (int i = 0; i < 6; i++) t.Update(1f / 60f, true, TiltMath.SynthGravity(30f, 30f, o), o, false, 0f);   // a sudden full-lock turn
            Assert.Greater(t.steer, 0.6f, "reaches > 60 % of the target within 100 ms");
        }

        [Test]
        public void GyroKeepsSteeringWhenTheDeviceIsNearlyFlat()
        {
            var f = new TiltFilter(); var o = ScreenOrientation.LandscapeLeft;
            float conf; float ga = TiltMath.GravityRollDeg(TiltMath.SynthGravity(0f, 30f, o), o, out conf);
            f.Update(1f / 60f, true, ga, conf, true, 0f);
            // the phone is laid back until nearly flat while turning clockwise at 60 deg/s for 0.5 s: gravity confidence collapses, the gyro carries the angle
            for (int i = 0; i < 30; i++)
            {
                float ga2 = TiltMath.GravityRollDeg(TiltMath.SynthGravity(0f, 89.5f, o), o, out conf);     // junk roll, ~0 confidence
                f.Update(1f / 60f, true, ga2 + 40f * ((i % 2) * 2 - 1), conf, true, 60f);
            }
            Assert.AreEqual(30f, f.angle, 4f, "integrated gyro (60 deg/s * 0.5 s) survives noisy low-confidence gravity");
        }

        [Test]
        public void GravityCorrectsGyroDrift()
        {
            var f = new TiltFilter(); var o = ScreenOrientation.Portrait; float conf;
            var g = TiltMath.SynthGravity(20f, 20f, o); float ga = TiltMath.GravityRollDeg(g, o, out conf);
            f.Update(1f / 60f, true, ga, conf, true, 0f);
            for (int i = 0; i < 600; i++) f.Update(1f / 60f, true, ga, conf, true, 3f);      // a gyro that claims a constant 3 deg/s rotation (bias)
            Assert.AreEqual(20f, f.angle, 2f, "absolute gravity roll holds the estimate (bias does not run away)");
        }

        [Test]
        public void GyroSignConventionIsLearnedFromGravity()
        {
            // a device whose gyro uses the opposite sign: rate = +ω_z while the true clockwise rate is -ω_z... feed a consistent wrong sign and expect inversion
            var t = new TiltSteering(); var o = ScreenOrientation.Portrait;
            float roll = 0f; float dt = 1f / 60f;
            for (int i = 0; i < 240; i++)
            {
                float trueRateCw = 90f * Mathf.Cos(i * 0.05f);                // oscillating wheel turns (deg/s, + = clockwise)
                roll += trueRateCw * dt;
                float wzCcw = +trueRateCw * Mathf.Deg2Rad;                    // WRONG sign on purpose: the correct reading would be -trueRate
                t.Update(dt, true, TiltMath.SynthGravity(roll, 20f, o), o, true, wzCcw);
            }
            Assert.AreEqual(-1f, t.gyroSign.sign, "learned that this gyro's sign is inverted");
            // with the default (correct) convention the sign stays +1
            var t2 = new TiltSteering(); roll = 0f;
            for (int i = 0; i < 240; i++)
            {
                float trueRateCw = 90f * Mathf.Cos(i * 0.05f); roll += trueRateCw * dt;
                t2.Update(dt, true, TiltMath.SynthGravity(roll, 20f, o), o, true, -trueRateCw * Mathf.Deg2Rad);
            }
            Assert.AreEqual(1f, t2.gyroSign.sign);
            Assert.AreEqual(roll, t2.rollDeg, 3f, "fused roll tracks the true roll");
        }

        [Test]
        public void GameInputResolvesTheSchemeFromHardware()
        {
            Assert.AreEqual(ControlScheme.Tilt, GameInput.Resolve("auto", true, true));
            Assert.AreEqual(ControlScheme.Touch, GameInput.Resolve("auto", false, true));
            Assert.AreEqual(ControlScheme.KeyboardPad, GameInput.Resolve("auto", true, false));
            Assert.AreEqual(ControlScheme.Touch, GameInput.Resolve("tilt", false, true), "no sensor: fall back to touch buttons");
            Assert.AreEqual(ControlScheme.Touch, GameInput.Resolve("touch", true, true));
            Assert.AreEqual(ControlScheme.KeyboardPad, GameInput.Resolve("gamepad", true, true));
        }

        [Test]
        public void DebugTiltInjectionDrivesTheSteer()
        {
            var tilt = new TiltInput(); tilt.SetDebugRoll(0f);
            for (int i = 0; i < 30; i++) tilt.Update(1f / 60f);
            tilt.SetDebugRoll(20f); for (int i = 0; i < 60; i++) tilt.Update(1f / 60f);
            Assert.Greater(tilt.steer, 0.5f);
            tilt.SetDebugRoll(-20f); for (int i = 0; i < 90; i++) tilt.Update(1f / 60f);
            Assert.Less(tilt.steer, -0.5f);
        }
    }
}
