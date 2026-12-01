// Steering helpers shared by the touch schemes - PURE maths, no Unity devices, unit-tested in EditMode (SteerTests).
//
//   ResponseCurve   the player-editable input -> steer curve (Settings > Steering, used by tilt and by the slider). Three draggable points between
//                   the fixed ends (0,0) and (1,1), stored flat as { x1,y1, x2,y2, x3,y3 }; a monotone cubic runs through them, so the curve never
//                   overshoots and more input never steers less. Presets: Linear, Standard (the old fixed tilt curve), Progressive, Quick.
//   ButtonSteer     the left / right arrow buttons: holding builds the turn up to full lock over `rampTime` seconds, so a tap is a small correction and a
//                   long press a full turn; letting go (or pressing the other arrow) returns faster than it builds.
//   SliderSteer     the steering slider: knob offset from the centre (panel px) -> steer, with a small dead zone and the response curve.
using System;
using UnityEngine;

namespace DriftwoodGP
{
    public static class ResponseCurve
    {
        public const int Count = 3;                 // movable points
        public const float MinGap = 0.06f;          // smallest x distance between neighbouring points (and the fixed ends)

        public sealed class Preset { public string id, label; public float[] pts; }

        public static readonly Preset[] Presets =
        {
            new Preset { id = "linear", label = "Linear", pts = Pow(1f) },
            new Preset { id = "standard", label = "Standard", pts = Pow(1.35f) },
            new Preset { id = "progressive", label = "Progressive", pts = Pow(2.2f) },
            new Preset { id = "quick", label = "Quick", pts = Pow(0.6f) },
        };

        static float[] Pow(float e)
        {
            var p = new float[Count * 2];
            for (int i = 0; i < Count; i++) { float x = (i + 1) / (float)(Count + 1); p[i * 2] = x; p[i * 2 + 1] = (float)Math.Round(Mathf.Pow(x, e), 4); }
            return p;
        }

        /// <summary>A fresh copy of the default curve ("Standard": the curve tilt always had, n^1.35).</summary>
        public static float[] Default { get { return Copy(Presets[1].pts); } }
        public static float[] Copy(float[] p) { return p == null ? null : (float[])p.Clone(); }
        public static float[] PresetPoints(string id) { foreach (var pr in Presets) if (pr.id == id) return Copy(pr.pts); return Default; }

        /// <summary>Id of the preset the curve matches, or "custom".</summary>
        public static string PresetOf(float[] p)
        {
            if (p == null || p.Length != Count * 2) return "custom";
            foreach (var pr in Presets)
            {
                bool same = true;
                for (int i = 0; i < p.Length && same; i++) same = Mathf.Abs(p[i] - pr.pts[i]) < 2e-3f;
                if (same) return pr.id;
            }
            return "custom";
        }

        /// <summary>Six finite numbers in 0..1, x increasing with at least ~MinGap between neighbours / the ends, y never decreasing.</summary>
        public static bool IsValid(float[] p)
        {
            if (p == null || p.Length != Count * 2) return false;
            const float eps = 1e-4f;
            float px = 0f, py = 0f;
            for (int i = 0; i < Count; i++)
            {
                float x = p[i * 2], y = p[i * 2 + 1];
                if (float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y)) return false;
                if (y < -eps || y > 1f + eps) return false;
                if (x - px < MinGap - eps || y < py - eps) return false;
                px = x; py = y;
            }
            return 1f - px >= MinGap - eps;
        }

        /// <summary>A valid copy of p, or a copy of the fallback (the default curve when null).</summary>
        public static float[] Sanitize(float[] p, float[] fallback = null) { return IsValid(p) ? Copy(p) : (fallback != null ? Copy(fallback) : Default); }

        /// <summary>The five knots (fixed ends included) of a curve.</summary>
        public static void Knots(float[] p, float[] xs, float[] ys)
        {
            xs[0] = 0f; ys[0] = 0f; xs[Count + 1] = 1f; ys[Count + 1] = 1f;
            for (int i = 0; i < Count; i++) { xs[i + 1] = p[i * 2]; ys[i + 1] = p[i * 2 + 1]; }
        }

        [ThreadStatic] static float[] kx, ky, km;

        /// <summary>Curve value at x (0..1 -> 0..1). Monotone cubic Hermite (Fritsch-Butland slopes) through the knots: no overshoot, never decreasing.
        /// A null / invalid curve is linear.</summary>
        public static float Evaluate(float[] p, float x)
        {
            x = Mathf.Clamp01(x);
            if (p == null || p.Length != Count * 2) return x;
            const int n = Count + 2;
            if (kx == null) { kx = new float[n]; ky = new float[n]; km = new float[n]; }
            Knots(p, kx, ky);
            // secant slopes, then knot tangents
            for (int k = 0; k < n; k++)
            {
                float dPrev = k > 0 ? Secant(k - 1) : float.NaN, dNext = k < n - 1 ? Secant(k) : float.NaN;
                if (k == 0) km[k] = dNext;
                else if (k == n - 1) km[k] = dPrev;
                else if (dPrev * dNext <= 0f) km[k] = 0f;
                else
                {
                    float h0 = kx[k] - kx[k - 1], h1 = kx[k + 1] - kx[k];
                    km[k] = 3f * (h0 + h1) / ((2f * h1 + h0) / dPrev + (h1 + 2f * h0) / dNext);
                }
            }
            int s = 0; while (s < n - 2 && x > kx[s + 1]) s++;
            float h = kx[s + 1] - kx[s]; if (h < 1e-6f) return ky[s];
            float t = (x - kx[s]) / h, t2 = t * t, t3 = t2 * t;
            float v = (2f * t3 - 3f * t2 + 1f) * ky[s] + (t3 - 2f * t2 + t) * h * km[s] + (-2f * t3 + 3f * t2) * ky[s + 1] + (t3 - t2) * h * km[s + 1];
            return Mathf.Clamp01(v);
        }

        static float Secant(int k) { float h = kx[k + 1] - kx[k]; return h < 1e-6f ? 0f : (ky[k + 1] - ky[k]) / h; }

        /// <summary>A copy of p with point i (0..Count-1) moved toward (x, y), kept between its neighbours (x at least MinGap apart, y not below the
        /// previous point nor above the next one), so the result is always valid.</summary>
        public static float[] MovePoint(float[] p, int i, float x, float y)
        {
            var r = Sanitize(p);
            if (i < 0 || i >= Count) return r;
            float xLo = (i == 0 ? 0f : r[(i - 1) * 2]) + MinGap, xHi = (i == Count - 1 ? 1f : r[(i + 1) * 2]) - MinGap;
            float yLo = i == 0 ? 0f : r[(i - 1) * 2 + 1], yHi = i == Count - 1 ? 1f : r[(i + 1) * 2 + 1];
            r[i * 2] = Mathf.Clamp(x, xLo, xHi); r[i * 2 + 1] = Mathf.Clamp(y, yLo, yHi);
            return r;
        }
    }

    /// <summary>Arrow-button steering with tap / hold control: the turn builds up while a button is held (full lock after rampTime seconds) and
    /// falls back faster when it is released, so short taps give small corrections.</summary>
    public sealed class ButtonSteer
    {
        public float value;
        public float rampTime = 0.3f;

        public void Reset() { value = 0f; }

        public float Update(float dt, bool left, bool right)
        {
            float target = (right ? 1f : 0f) - (left ? 1f : 0f);
            float up = 1f / Mathf.Max(0.02f, rampTime), down = Mathf.Max(5f, up * 2f);
            if (target == 0f || (value != 0f && Mathf.Sign(value) != Mathf.Sign(target))) value = MathX.Approach(value, 0f, down * dt);
            else value = MathX.Approach(value, target, up * dt);
            return value;
        }
    }

    public static class SliderSteer
    {
        public const float DeadZone = 0.05f;       // fraction of the travel around the centre that does nothing

        /// <summary>Knob offset (panel px, + = right) -> steer -1..1: dead zone, full lock at `travel` px, then the response curve.</summary>
        public static float Map(float offset, float travel, float[] curve)
        {
            float n = Mathf.Abs(offset) / Mathf.Max(1f, travel);
            if (n <= DeadZone) return 0f;
            n = Mathf.Clamp01((n - DeadZone) / (1f - DeadZone));
            return ResponseCurve.Evaluate(curve, n) * Mathf.Sign(offset);
        }
    }
}
