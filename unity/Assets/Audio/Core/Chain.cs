// Driftwood GP audio - one synthesis "chain" = what a web recipe builds per note:
//   oscillators (+noise) -> optional biquad -> envelope gain -> bus,   with optional vibrato LFO, FM modulator and exp frequency ramps.
// Oscillators flagged `post` bypass the filter (a few web instruments wire a sine straight into the gain node).
// Parameters (frequencies, filter cutoff, envelope) are evaluated at control rate (every 16 samples) and the gain is
// interpolated across the tick, so results do not depend on the host's block size. Chains are pooled by Synth: no allocation after construction.
using System;

namespace DriftwoodGP.Audio
{
    public sealed class Chain
    {
        public const int MaxOsc = 12;
        public const int TickSize = 16;

        struct Osc
        {
            public Wave W;
            public bool Post, Fm;
            public double Phase, F0, F1, RampEnd, Ln, DetuneMul, Inc, VibDepth;
            public float Amp;
            // FM modulator (web fm(): sine modulator, depth in Hz, exponential depth ramp)
            public double ModPhase, ModInc, ModF, D0, D1, DRampEnd, DLn, Depth, CurF;
        }

        readonly Osc[] o = new Osc[MaxOsc];
        int n;
        readonly int sr;
        double invSr;

        internal bool Active;
        internal long Start, End;
        /// <summary>first sample (on the synth timeline) this chain sounds at</summary>
        public long StartSample => Start;
        bool started;
        long lastTick = -1;

        public readonly Envelope Env = new Envelope();
        /// <summary>overall multiplier applied after the envelope</summary>
        public float Gain = 1f;

        float noiseAmp;
        Rng rng;

        Biquad bq;
        FilterType ftype;
        double filtF0, filtF1, filtRampEnd, filtLn;

        double lfoHz, lfoPhase;
        float gCur, gStep, gNext;

        public Chain(int sampleRate) { sr = sampleRate; invSr = 1.0 / sampleRate; }

        internal void Reset(long start, long end, uint seed)
        {
            n = 0; noiseAmp = 0f; ftype = FilterType.None; lfoHz = 0; lfoPhase = 0; Gain = 1f;
            Env.Clear(); started = false; lastTick = -1;
            rng.Seed(seed);
            bq = default;
            Start = start; End = end; Active = true;
        }

        // ------------------------------------------------------------------------------------------ building (called by recipes)
        /// <summary>add an oscillator; detune in cents, amp = static gain into the sum, post = bypass the filter. Returns its index.</summary>
        public int Add(Wave w, double f, double detuneCents = 0, float amp = 1f, bool post = false)
        {
            if (n >= MaxOsc) return MaxOsc - 1;
            ref Osc s = ref o[n];
            s = default;
            s.W = w; s.F0 = f; s.F1 = f; s.RampEnd = 0; s.Amp = amp; s.Post = post;
            s.DetuneMul = detuneCents == 0 ? 1.0 : Math.Pow(2.0, detuneCents / 1200.0);
            return n++;
        }

        /// <summary>exponential frequency ramp from the initial frequency to f2, reaching it at endRel seconds (then holds)</summary>
        public Chain Ramp(int i, double f2, double endRel)
        {
            ref Osc s = ref o[i];
            if (f2 > 0 && s.F0 > 0 && endRel > 0) { s.F1 = f2; s.RampEnd = endRel; s.Ln = Math.Log(f2 / s.F0); }
            return this;
        }

        /// <summary>vibrato: the chain LFO (sine, Hz set by Lfo) adds depthHz to this oscillator's frequency</summary>
        public Chain Vib(int i, double depthHz) { o[i].VibDepth = depthHz; return this; }

        public Chain Lfo(double hz) { lfoHz = hz; return this; }

        /// <summary>make oscillator i an FM carrier: sine modulator at modFreq Hz with peak depth d0 (Hz) ramping exponentially to d1 at rampEndRel</summary>
        public Chain Fm(int i, double modFreq, double d0, double d1, double rampEndRel)
        {
            ref Osc s = ref o[i];
            s.Fm = true; s.ModF = modFreq; s.ModInc = modFreq * invSr; s.D0 = d0; s.D1 = d1; s.DRampEnd = rampEndRel;
            s.DLn = d0 > 0 && d1 > 0 ? Math.Log(d1 / d0) : 0;
            return this;
        }

        public Chain Noise(float amp) { noiseAmp = amp; return this; }

        public Chain Filter(FilterType t, double f, double q)
        {
            ftype = t; filtF0 = f; filtF1 = f; filtRampEnd = 0;
            bq.Configure(t, q, sr, f);
            return this;
        }

        public Chain FilterRamp(double f2, double endRel)
        {
            if (ftype != FilterType.None && f2 > 0 && endRel > 0) { filtF1 = f2; filtRampEnd = endRel; filtLn = Math.Log(f2 / filtF0); }
            return this;
        }

        // ------------------------------------------------------------------------------------------ rendering
        void BeginTick(long local)
        {
            double tau = local * invSr;
            double lfo = 0;
            if (lfoHz > 0)
            {
                lfo = Dsp.Sine(lfoPhase);
                lfoPhase += lfoHz * TickSize * invSr; if (lfoPhase >= 1.0) lfoPhase -= Math.Floor(lfoPhase);
            }
            for (int k = 0; k < n; k++)
            {
                ref Osc s = ref o[k];
                double f = s.F0;
                if (s.RampEnd > 0) f = tau >= s.RampEnd ? s.F1 : s.F0 * Math.Exp(s.Ln * (tau / s.RampEnd));
                if (s.VibDepth != 0) f += s.VibDepth * lfo;
                f *= s.DetuneMul;
                if (s.Fm)
                {
                    s.CurF = f;
                    s.Depth = tau >= s.DRampEnd ? s.D1 : s.D0 * Math.Exp(s.DLn * (tau / s.DRampEnd));
                }
                double inc = f * invSr;
                s.Inc = inc < 0 ? 0 : inc > 0.5 ? 0.5 : inc;
            }
            if (ftype != FilterType.None && (filtRampEnd > 0 && (lastTick < 0 || tau - TickSize * invSr < filtRampEnd)))
            {
                double ff = tau >= filtRampEnd ? filtF1 : filtF0 * Math.Exp(filtLn * (tau / filtRampEnd));
                bq.SetFreq(ff);
            }
            float g0 = lastTick < 0 ? Env.Eval(tau) : gNext;
            gNext = Env.Eval(tau + TickSize * invSr);
            gCur = g0; gStep = (gNext - g0) * (1f / TickSize);
            lastTick = local;
        }

        /// <summary>Add this chain's output for the global samples [blockStart, blockStart+count) into dst[dstOff..]. Returns false when finished.</summary>
        internal bool Render(float[] dst, int dstOff, int count, long blockStart)
        {
            long s0 = blockStart > Start ? blockStart : Start;
            long s1 = blockStart + count < End ? blockStart + count : End;
            if (s1 > s0)
            {
                long local = s0 - Start;
                int left = (int)(s1 - s0);
                int oi = dstOff + (int)(s0 - blockStart);
                if (!started) { started = true; if ((local & (TickSize - 1)) != 0) lastTick = -1; }
                while (left > 0)
                {
                    int inTick = (int)(local & (TickSize - 1));
                    if (inTick == 0 || lastTick < 0) BeginTick(local - inTick);
                    int len = TickSize - inTick;
                    if (len > left) len = left;
                    RenderSamples(dst, oi, len);
                    local += len; left -= len; oi += len;
                }
            }
            if (blockStart + count >= End) { Active = false; return false; }
            return true;
        }

        void RenderSamples(float[] dst, int oi, int len)
        {
            bool filt = ftype != FilterType.None;
            float na = noiseAmp, gain = Gain;
            for (int i = 0; i < len; i++)
            {
                float pre = 0f, post = 0f;
                for (int k = 0; k < n; k++)
                {
                    ref Osc s = ref o[k];
                    double inc = s.Inc;
                    if (s.Fm)
                    {
                        inc = (s.CurF + s.Depth * Dsp.Sine(s.ModPhase)) * invSr;   // may go negative: the phase simply runs backwards, like WebAudio
                        s.ModPhase += s.ModInc; if (s.ModPhase >= 1.0) s.ModPhase -= 1.0;
                    }
                    float v = Dsp.Osc(s.W, s.Phase, inc) * s.Amp;
                    s.Phase += inc; if (s.Phase >= 1.0) s.Phase -= 1.0; else if (s.Phase < 0.0) s.Phase += 1.0;
                    if (s.Post) post += v; else pre += v;
                }
                if (na != 0f) pre += rng.Next() * na;
                if (filt) pre = bq.Process(pre);
                dst[oi + i] += (pre + post) * gCur * gain;
                gCur += gStep;
            }
        }
    }
}
