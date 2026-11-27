// Small math helpers shared across the game (port of src/core/math.js). Angles in radians.
// Heading convention (Unity space): forward = (sin h, 0, cos h); heading INCREASES when turning right.
using System;
using UnityEngine;

namespace DriftwoodGP
{
    public static class MathX
    {
        public const float TAU = Mathf.PI * 2f;
        public static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        public static double Clamp(double v, double a, double b) { return v < a ? a : v > b ? b : v; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        public static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        /// <summary>Web sign(): -1 for negatives, +1 otherwise (zero is +1).</summary>
        public static float Sign(float v) { return v < 0f ? -1f : 1f; }
        /// <summary>Frame-rate independent smoothing: move a toward b with rate lambda (1/s).</summary>
        public static float Damp(float a, float b, float lambda, float dt) { return a + (b - a) * (1f - Mathf.Exp(-lambda * dt)); }
        public static float Smoothstep(float a, float b, float v)
        {
            float d = b - a; if (d == 0f) d = 1e-9f;
            float t = Clamp((v - a) / d, 0f, 1f); return t * t * (3f - 2f * t);
        }
        public static double Smoothstep(double a, double b, double v)
        {
            double d = b - a; if (d == 0.0) d = 1e-9;
            double t = Clamp((v - a) / d, 0.0, 1.0); return t * t * (3.0 - 2.0 * t);
        }
        public static float Approach(float v, float target, float maxDelta) { return v < target ? Mathf.Min(v + maxDelta, target) : Mathf.Max(v - maxDelta, target); }
        public static float WrapAngle(float a)
        {
            a %= TAU; if (a > Mathf.PI) a -= TAU; else if (a < -Mathf.PI) a += TAU; return a;
        }
        public static double WrapAngle(double a)
        {
            const double T = Math.PI * 2; a %= T; if (a > Math.PI) a -= T; else if (a < -Math.PI) a += T; return a;
        }
        /// <summary>Shortest signed difference a - b.</summary>
        public static float AngleDiff(float a, float b) { return WrapAngle(a - b); }
        public static float LerpAngle(float a, float b, float t) { return a + AngleDiff(b, a) * t; }
        public static float DampAngle(float a, float b, float lambda, float dt) { return a + AngleDiff(b, a) * (1f - Mathf.Exp(-lambda * dt)); }
    }

    /// <summary>Deterministic PRNG, bit-identical to the web mulberry32.</summary>
    public sealed class Rng
    {
        uint a;
        public Rng(uint seed) { a = seed; }
        public Rng(int seed) { a = unchecked((uint)seed); }
        public double Next()
        {
            unchecked
            {
                a += 0x6D2B79F5u;
                uint t = a;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
        public float NextF() { return (float)Next(); }
        public double Range(double lo, double hi) { return lo + (hi - lo) * Next(); }
    }

    /// <summary>Smooth 2D value noise in [0,1] and fbm, seeded (port of makeNoise). Arguments are in WEB space
    /// (x east = driver's left); use <see cref="NoiseField"/> in Unity-space code.</summary>
    public sealed class ValueNoise
    {
        const int SZ = 256;
        readonly byte[] perm = new byte[SZ * 2];
        readonly double[] vals = new double[SZ];
        public ValueNoise(int seed)
        {
            var rng = new Rng(seed);
            for (int i = 0; i < SZ; i++) { perm[i] = (byte)i; vals[i] = rng.Next(); }
            for (int i = SZ - 1; i > 0; i--) { int j = (int)Math.Floor(rng.Next() * (i + 1)); byte t = perm[i]; perm[i] = perm[j]; perm[j] = t; }
            for (int i = 0; i < SZ; i++) perm[i + SZ] = perm[i];
        }
        double At(int ix, int iz) { return vals[perm[(perm[ix & 255] + iz) & 511]]; }
        public double Noise(double x, double z)
        {
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            double fx = x - ix, fz = z - iz;
            double u = fx * fx * (3 - 2 * fx), v = fz * fz * (3 - 2 * fz);
            double a = At(ix, iz), b = At(ix + 1, iz), c = At(ix, iz + 1), d = At(ix + 1, iz + 1);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }
        public double Fbm(double x, double z, int oct = 4)
        {
            double amp = 0.5, f = 1, sum = 0, norm = 0;
            for (int i = 0; i < oct; i++) { sum += Noise(x * f, z * f) * amp; norm += amp; amp *= 0.5; f *= 2.03; }
            return sum / norm;
        }
    }

    /// <summary>Value noise sampled at UNITY-space x: internally uses -x so terrain is the exact mirror image of the web game's.
    /// Theme code can copy web formulas verbatim (env.Noise(x * 0.9, z * 0.9)) and still get the mirrored world.</summary>
    public sealed class NoiseField
    {
        readonly ValueNoise n;
        public NoiseField(int seed) { n = new ValueNoise(seed); }
        public double Noise(double x, double z) { return n.Noise(-x, z); }
        public double Fbm(double x, double z, int oct = 4) { return n.Fbm(-x, z, oct); }
    }
}
