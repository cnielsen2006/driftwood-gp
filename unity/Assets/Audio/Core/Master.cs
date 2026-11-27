// Driftwood GP audio - master chain pieces: the web mixer's comp -> limiter pair (see DynamicsCompressor.cs) and a small stereo
// feedback-delay-network reverb standing in for the web ConvolverNode (a 1.3 s decaying-noise impulse response at about -30 dB wet level).
using System;

namespace DriftwoodGP.Audio
{
    /// <summary>master -> comp (gentle) -> limiter, with the web mixer's exact settings; lookahead is configurable (latency vs. fidelity).</summary>
    public sealed class MasterChain
    {
        readonly DynamicsCompressor comp, limiter;
        public MasterChain(int sampleRate, double lookaheadSec = 0.006)
        {
            comp = new DynamicsCompressor(sampleRate, -14, 14, 3, 0.006, 0.2, lookaheadSec);
            limiter = new DynamicsCompressor(sampleRate, -5, 0, 20, 0.001, 0.09, lookaheadSec);
        }
        public void Process(float[] L, float[] R, int off, int n) { comp.Process(L, R, off, n); limiter.Process(L, R, off, n); }
        public void Reset() { comp.Reset(); limiter.Reset(); }
        
    }

    /// <summary>8-line feedback delay network with Hadamard mixing and in-loop damping; stereo out, mono in.</summary>
    public sealed class Reverb
    {
        const int N = 8;
        static readonly double[] DelaysMs = { 23.7, 29.3, 33.1, 39.7, 44.3, 51.1, 57.9, 66.1 };
        readonly float[][] line = new float[N][];
        readonly int[] len = new int[N], pos = new int[N];
        readonly float[] fb = new float[N], damp = new float[N], y = new float[N];
        readonly float dampCoef, outScale;

        public Reverb(int sampleRate, double rt60 = 1.3, double wetLevel = 0.30)
        {
            for (int i = 0; i < N; i++)
            {
                len[i] = Math.Max(8, (int)Math.Round(DelaysMs[i] * 0.001 * sampleRate));
                line[i] = new float[len[i]];
                fb[i] = (float)Math.Pow(10.0, -3.0 * DelaysMs[i] * 0.001 / rt60);
            }
            dampCoef = 0.08f;
            outScale = (float)(wetLevel * CalibrationFactor);
        }

        // measured: FDN response to white noise has this RMS gain per channel with outScale = 1 (see ReverbTests)
        const double CalibrationFactor = 0.924;

        public void Reset() { for (int i = 0; i < N; i++) { Array.Clear(line[i], 0, line[i].Length); damp[i] = 0; pos[i] = 0; } }

        /// <summary>adds the wet signal of `n` input samples into outL/outR (send level is applied by the caller)</summary>
        public void Process(float[] inMono, int inOff, float[] outL, float[] outR, int outOff, int n)
        {
            const float inv = 0.35355339f; // 1/sqrt(8)
            for (int s = 0; s < n; s++)
            {
                float x = inMono[inOff + s];
                for (int i = 0; i < N; i++) y[i] = line[i][pos[i]];
                // output taps (alternating signs decorrelate left/right)
                float l = y[0] - y[2] + y[4] - y[6] + 0.5f * (y[1] + y[3]), r = y[1] - y[3] + y[5] - y[7] + 0.5f * (y[0] + y[2]);
                outL[outOff + s] += l * outScale * 0.5f;
                outR[outOff + s] += r * outScale * 0.5f;
                // damping + decay gain in the loop
                for (int i = 0; i < N; i++) { damp[i] += (y[i] - damp[i]) * (1f - dampCoef); y[i] = damp[i] * fb[i]; }
                // fast Walsh-Hadamard mix (in place)
                for (int h = 1; h < N; h <<= 1)
                    for (int i = 0; i < N; i += h << 1)
                        for (int j = i; j < i + h; j++) { float a = y[j], b = y[j + h]; y[j] = a + b; y[j + h] = a - b; }
                for (int i = 0; i < N; i++)
                {
                    float inj = (i & 1) == 0 ? x : -x;
                    line[i][pos[i]] = y[i] * inv + inj * 0.35f;
                    if (++pos[i] >= len[i]) pos[i] = 0;
                }
            }
        }
    }
}
