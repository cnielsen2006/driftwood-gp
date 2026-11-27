// Driftwood GP audio - DSP primitives (pure C#, no UnityEngine, safe on any thread).
// Ports the building blocks WebAudio gave the web version for free: band-limited-enough oscillators (PolyBLEP saw/square),
// a table sine, white noise, and the RBJ biquad exactly as the WebAudio spec defines it (lowpass/highpass Q is in dB).
using System;

namespace DriftwoodGP.Audio
{
    public enum Wave : byte { Sine, Saw, Square, Triangle }

    public enum FilterType : byte { None, LowPass, HighPass, BandPass }

    public static class Dsp
    {
        /// <summary>Same floor the web envelopes use instead of zero (exponential ramps cannot reach 0).</summary>
        public const float Eps = 0.0001f;

        public static double MToF(double midi) => 440.0 * Math.Pow(2.0, (midi - 69.0) / 12.0);
        public static double Clamp(double x, double a, double b) => x < a ? a : x > b ? b : x;
        public static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
        public static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        public static double DbToLin(double db) => Math.Pow(10.0, db / 20.0);
        public static double LinToDb(double x) => 20.0 * Math.Log10(x);
        public static bool IsFinite(float x) => !(float.IsNaN(x) || float.IsInfinity(x));
        public static float Num(float x, float d) => IsFinite(x) ? x : d;

        // ------------------------------------------------------------------------------------------ sine table
        const int TableBits = 12;
        const int TableSize = 1 << TableBits;
        static readonly float[] SineTable = BuildSine();

        static float[] BuildSine()
        {
            var t = new float[TableSize + 2];
            for (int i = 0; i < t.Length; i++) t[i] = (float)Math.Sin(2.0 * Math.PI * i / TableSize);
            return t;
        }

        /// <summary>sin(2*pi*phase) for phase in [0,1), linear interpolated table (error below 1e-6).</summary>
        public static float Sine(double phase)
        {
            double x = phase * TableSize;
            int i = (int)x;
            float fr = (float)(x - i);
            float a = SineTable[i];
            return a + (SineTable[i + 1] - a) * fr;
        }

        // ------------------------------------------------------------------------------------------ oscillators
        /// <summary>Two-sample polynomial band-limited step residual (PolyBLEP). t = phase in [0,1), dt = phase increment.</summary>
        public static double PolyBlep(double t, double dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1.0; }
            if (t > 1.0 - dt) { t = (t - 1.0) / dt; return t * t + t + t + 1.0; }
            return 0.0;
        }

        /// <summary>Chrome normalises its band-limited saw and square tables so the Gibbs overshoot peaks at 1.0: RMS 0.489 (saw) / 0.848 (square) instead of 0.577 / 1.0.</summary>
        public const float SawSquareScale = 0.848f;

        /// <summary>One oscillator sample. Phase 0 outputs 0 for every shape, like the WebAudio periodic waves (so notes start click-free).</summary>
        public static float Osc(Wave w, double p, double dt)
        {
            switch (w)
            {
                case Wave.Sine:
                    return Sine(p);
                case Wave.Saw:
                {
                    double q = p + 0.5; if (q >= 1.0) q -= 1.0;
                    return (float)(2.0 * q - 1.0 - PolyBlep(q, dt)) * SawSquareScale;
                }
                case Wave.Square:
                {
                    double q = p + 0.5; if (q >= 1.0) q -= 1.0;
                    double y = (p < 0.5 ? 1.0 : -1.0) + PolyBlep(p, dt) - PolyBlep(q, dt);
                    return (float)y * SawSquareScale;
                }
                default: // triangle, 0 -> 1 -> 0 -> -1 -> 0
                    return (float)(p < 0.25 ? 4.0 * p : p < 0.75 ? 2.0 - 4.0 * p : 4.0 * p - 4.0);
            }
        }
    }

    /// <summary>xorshift32 white noise in [-1, 1). Deterministic, allocation free.</summary>
    public struct Rng
    {
        uint s;
        public Rng(uint seed) { s = seed == 0 ? 0x9E3779B9u : seed; }
        public void Seed(uint seed) { s = seed == 0 ? 0x9E3779B9u : seed; }
        public float Next()
        {
            uint x = s;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            s = x;
            return (int)x * (1.0f / 2147483648.0f);
        }
        /// <summary>uniform [0,1)</summary>
        public float Next01() => Next() * 0.5f + 0.5f;
    }

    /// <summary>
    /// BiquadFilterNode (RBJ cookbook, as in the WebAudio spec and verified against Chrome's getFrequencyResponse): lowpass/highpass Q is in dB
    /// (gain at the cutoff = 10^(Q/20)), bandpass Q is linear. Transposed direct form II, double precision state.
    /// </summary>
    public struct Biquad
    {
        double b0, b1, b2, a1, a2, z1, z2;
        double qScale, sr;
        FilterType type;

        public FilterType Type => type;

        /// <param name="q">WebAudio Q: dB resonance for lowpass/highpass, linear for bandpass.</param>
        public void Configure(FilterType t, double q, double sampleRate, double freq)
        {
            type = t;
            sr = sampleRate;
            qScale = t == FilterType.BandPass ? (q < 0.0001 ? 0.0001 : q) : Math.Pow(10.0, q / 20.0);
            SetFreq(freq);
        }

        public void SetFreq(double freq)
        {
            if (type == FilterType.None) return;
            double f = freq < 5.0 ? 5.0 : freq > 0.49 * sr ? 0.49 * sr : freq;
            double w0 = 2.0 * Math.PI * f / sr;
            double cs = Math.Cos(w0), sn = Math.Sin(w0);
            double alpha = sn / (2.0 * qScale);
            double a0 = 1.0 + alpha;
            switch (type)
            {
                case FilterType.LowPass:
                    b0 = (1.0 - cs) * 0.5 / a0; b1 = (1.0 - cs) / a0; b2 = b0;
                    break;
                case FilterType.HighPass:
                    b0 = (1.0 + cs) * 0.5 / a0; b1 = -(1.0 + cs) / a0; b2 = b0;
                    break;
                default: // band pass, constant 0 dB peak gain
                    b0 = alpha / a0; b1 = 0.0; b2 = -alpha / a0;
                    break;
            }
            a1 = -2.0 * cs / a0;
            a2 = (1.0 - alpha) / a0;
        }

        /// <summary>magnitude response at frequency f (Hz) - used by the tests to compare against BiquadFilterNode.getFrequencyResponse</summary>
        public double Response(double f)
        {
            double w = 2.0 * Math.PI * f / sr;
            double c1 = Math.Cos(w), s1 = Math.Sin(w), c2 = Math.Cos(2 * w), s2 = Math.Sin(2 * w);
            double nr = b0 + b1 * c1 + b2 * c2, ni = -(b1 * s1 + b2 * s2);
            double dr = 1 + a1 * c1 + a2 * c2, di = -(a1 * s1 + a2 * s2);
            return Math.Sqrt((nr * nr + ni * ni) / (dr * dr + di * di));
        }

        public void Reset() { z1 = z2 = 0.0; }

        public float Process(float x)
        {
            double y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            return (float)y;
        }
    }
}
