// Tilt (steering-wheel) maths - PURE functions and small state machines, no Unity devices, unit-tested in EditMode (TiltTests).
//
// Idea: hold the phone landscape and turn it like a steering wheel. The steering angle is the roll of the device about the axis pointing out
// of the screen. Gravity (as measured in device axes) gives an absolute roll whenever the screen is not lying flat; the gyroscope rate about the
// same axis gives responsiveness and bridges the moments when the phone is nearly flat (gravity carries no roll information then).
//
//   GravityRollDeg(g, orientation, out confidence)   gravity vector -> roll in degrees, + = turned clockwise as seen by the player = steer right
//   TiltFilter                                       complementary filter: gyro rate integrates, gravity corrects (weighted by confidence)
//   MapSteer(angle - neutral, settings)              dead zone, full lock, response curve, invert -> -1..1
//   TiltSteering                                     neutral capture + calibration + light smoothing around a filter
//
// CONVENTIONS (verified against the Input System package source, Plugins/Android/AndroidSensors.cs): the Input System reports gravity as the
// direction the force PULLS (phone upright in portrait = (0,-1,0); screen up lying flat = (0,0,-1)), in units of g, in DEVICE axes
// (x right of the portrait screen, y up the portrait screen, z out of the screen) - unless InputSystem.settings.compensateForScreenOrientation
// (default true) has already rotated it into the current screen's axes; TiltInput then passes ScreenOrientation.Portrait here.
// Gyroscope.angularVelocity is rad/s, right-handed (counter-clockwise positive when looking at the screen along -z); rate about z is
// orientation independent. Clockwise-positive roll rate = -omega_z (GyroSignEstimator double-checks this against gravity at run time).
using System;
using UnityEngine;

namespace DriftwoodGP
{
    [Serializable]
    public struct TiltSettings
    {
        public float fullLockDeg;     // device roll that gives full steering lock (sensitivity)
        public float deadZoneDeg;     // roll below this is ignored
        public float curve;           // response exponent (1 = linear, >1 = gentler near the centre); used when points is null
        public float[] points;        // player-edited response curve (ResponseCurve, Settings > Steering); replaces the exponent when set
        public bool invert;
        public static TiltSettings Default { get { return new TiltSettings { fullLockDeg = 28f, deadZoneDeg = 2f, curve = 1.35f, invert = false }; } }
    }

    public static class TiltMath
    {
        /// <summary>Screen right / up axes expressed in DEVICE xy axes, for an UNcompensated sensor reading.</summary>
        public static void ScreenAxes(ScreenOrientation o, out Vector2 right, out Vector2 up)
        {
            switch (o)
            {
                case ScreenOrientation.PortraitUpsideDown: right = new Vector2(-1, 0); up = new Vector2(0, -1); break;
                case ScreenOrientation.LandscapeLeft: right = new Vector2(0, -1); up = new Vector2(1, 0); break;      // device top points to the player's left
                case ScreenOrientation.LandscapeRight: right = new Vector2(0, 1); up = new Vector2(-1, 0); break;     // device top points to the player's right
                default: right = new Vector2(1, 0); up = new Vector2(0, 1); break;                                   // Portrait / AutoRotation / unknown
            }
        }

        /// <summary>Gravity vector (pull-down convention, device axes) -> roll about the screen normal in degrees (+ = clockwise as the player sees it).
        /// confidence 0..1 falls to 0 as the screen approaches horizontal (gravity then carries no roll information).</summary>
        public static float GravityRollDeg(Vector3 g, ScreenOrientation orientation, out float confidence)
        {
            Vector2 r, u; ScreenAxes(orientation, out r, out u);
            float sx = g.x * r.x + g.y * r.y, sy = g.x * u.x + g.y * u.y;      // gravity in screen axes (x right, y up)
            float mag = g.magnitude, inPlane = Mathf.Sqrt(sx * sx + sy * sy);
            confidence = mag < 1e-4f ? 0f : MathX.Smoothstep(0.12f, 0.40f, inPlane / mag);
            if (inPlane < 1e-5f) return 0f;
            return Mathf.Atan2(sx, -sy) * Mathf.Rad2Deg;
        }

        /// <summary>Shortest signed difference a - b in degrees.</summary>
        public static float DeltaDeg(float a, float b) { float d = (a - b) % 360f; if (d > 180f) d -= 360f; else if (d < -180f) d += 360f; return d; }

        /// <summary>Roll relative to neutral -> steering -1..1 (+ = right). Dead zone, linear ramp to full lock, response curve (points, else the exponent), optional invert.</summary>
        public static float MapSteer(float relativeDeg, TiltSettings s)
        {
            float n = InputFraction(relativeDeg, s);
            if (n == 0f) return 0f;
            float v = (s.points != null ? ResponseCurve.Evaluate(s.points, n) : Mathf.Pow(n, Mathf.Max(0.5f, s.curve))) * Mathf.Sign(relativeDeg);
            return s.invert ? -v : v;
        }

        /// <summary>How far toward full lock the roll is, 0..1, before the response curve (0 inside the dead zone). The curve editor's live marker.</summary>
        public static float InputFraction(float relativeDeg, TiltSettings s)
        {
            float full = Mathf.Max(s.fullLockDeg, s.deadZoneDeg + 1f);
            float a = Mathf.Abs(relativeDeg);
            if (a <= s.deadZoneDeg) return 0f;
            return Mathf.Clamp01((a - s.deadZoneDeg) / (full - s.deadZoneDeg));
        }

        /// <summary>Gravity built from a known roll / pitch (tests, fake tilt). Pull-down convention, device axes of the given (uncompensated) orientation.</summary>
        public static Vector3 SynthGravity(float rollDeg, float pitchDeg, ScreenOrientation o)
        {
            // screen frame: roll about the screen normal (+ = clockwise), after pitching the screen back by pitchDeg (0 = upright, 90 = lying flat face up)
            float th = rollDeg * Mathf.Deg2Rad, p = pitchDeg * Mathf.Deg2Rad;
            float sx = Mathf.Sin(th) * Mathf.Cos(p), sy = -Mathf.Cos(th) * Mathf.Cos(p), sz = -Mathf.Sin(p);
            Vector2 r, u; ScreenAxes(o, out r, out u);
            // device xy = sx * right + sy * up (right / up are orthonormal)
            return new Vector3(sx * r.x + sy * u.x, sx * r.y + sy * u.y, sz);
        }
    }

    /// <summary>Complementary filter: the gyro rate integrates the angle, gravity (weighted by its confidence) pulls it toward the absolute roll.
    /// Without a gyro the gravity roll is used directly with a short low-pass.</summary>
    public sealed class TiltFilter
    {
        public float angle;              // degrees, + = clockwise
        public bool initialised;
        public float gyroTau = 0.35f, gravTau = 0.04f;

        public void Reset() { initialised = false; angle = 0f; }

        public float Update(float dt, bool hasGravity, float gravAngle, float confidence, bool hasGyro, float gyroRateCwDegPerSec)
        {
            if (!initialised)
            {
                if (hasGravity && confidence > 0.05f) { angle = gravAngle; initialised = true; }
                else if (!hasGravity && !hasGyro) return angle;
                else initialised = true;
            }
            if (hasGyro) angle += gyroRateCwDegPerSec * dt;
            if (hasGravity && confidence > 0f)
            {
                float tau = hasGyro ? gyroTau : gravTau;
                float k = confidence * (1f - Mathf.Exp(-dt / tau));
                angle += TiltMath.DeltaDeg(gravAngle, angle) * k;
            }
            return angle;
        }
    }

    /// <summary>Learns whether the gyro's clockwise sign convention matches gravity (+1) or is inverted (-1): correlates the gyro rate with changes
    /// of the (confident) gravity roll. Until there is evidence the assumed sign is used.</summary>
    public sealed class GyroSignEstimator
    {
        public float sign = 1f;
        float acc, prevAngle; bool hasPrev;
        public void Feed(float gravAngle, float confidence, float rateDegPerSec, float dt)
        {
            if (confidence < 0.8f) { hasPrev = false; return; }
            if (hasPrev && Mathf.Abs(rateDegPerSec) > 25f)
            {
                float d = TiltMath.DeltaDeg(gravAngle, prevAngle);
                acc += Mathf.Clamp(d * rateDegPerSec * dt, -50f, 50f);      // positive when gravity and the (assumed-sign) gyro agree
                acc = Mathf.Clamp(acc, -400f, 400f);
                if (acc > 60f) sign = 1f; else if (acc < -60f) sign = -1f;
            }
            prevAngle = gravAngle; hasPrev = true;
        }
    }

    /// <summary>Neutral capture + calibration + dead zone / curve + light smoothing around a TiltFilter. Feed it every frame.</summary>
    public sealed class TiltSteering
    {
        public TiltSettings settings = TiltSettings.Default;
        public readonly TiltFilter filter = new TiltFilter();
        public readonly GyroSignEstimator gyroSign = new GyroSignEstimator();
        public float neutral; public bool hasNeutral; public float steer, rollDeg;
        public float inputFraction;          // 0..1 toward full lock before the response curve (the curve editor's live marker)
        public float smoothing = 28f;        // 1/s: ~35 ms time constant (no visible lag)

        public void Reset() { filter.Reset(); hasNeutral = false; steer = 0f; neutral = 0f; rollDeg = 0f; inputFraction = 0f; gyroSign.sign = 1f; }

        /// <summary>Capture the current roll as "straight ahead" (race start, or the Calibrate button).</summary>
        public void Calibrate() { neutral = filter.angle; hasNeutral = filter.initialised; }

        /// <summary>gravity: pull-down device vector; gyroRateZ: rad/s about the screen normal (Gyroscope.angularVelocity.z, CCW positive); hasX flags say what the device provides.</summary>
        public float Update(float dt, bool hasGravity, Vector3 gravity, ScreenOrientation orientation, bool hasGyro, float gyroRateZ)
        {
            float conf = 0f, ga = 0f;
            if (hasGravity) ga = TiltMath.GravityRollDeg(gravity, orientation, out conf);
            float rateCw = 0f;
            if (hasGyro)
            {
                float rawCw = -gyroRateZ * Mathf.Rad2Deg;
                if (hasGravity) gyroSign.Feed(ga, conf, rawCw, dt);
                rateCw = rawCw * gyroSign.sign;
            }
            rollDeg = filter.Update(dt, hasGravity, ga, conf, hasGyro, rateCw);
            if (!hasNeutral && filter.initialised) Calibrate();
            float rel = TiltMath.DeltaDeg(rollDeg, neutral);
            inputFraction = TiltMath.InputFraction(rel, settings);
            float target = TiltMath.MapSteer(rel, settings);
            steer +=(target - steer) * (1f - Mathf.Exp(-smoothing * dt));
            return steer;
        }
    }
}
