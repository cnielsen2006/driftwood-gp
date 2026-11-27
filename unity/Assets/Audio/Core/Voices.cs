// Driftwood GP audio - continuous real-time voices: the kart engine (buildEngine) and the four loops (buildLoop) from synth.js.
// Parameters are written from the main thread into volatile fields; the audio thread smooths them at control rate (32 samples),
// exactly the time constants the web version gave to setTargetAtTime. Voices are pooled by the mixer, so nothing allocates per use.
using System;
using System.Threading;

namespace DriftwoodGP.Audio
{
    /// <summary>shared slot life-cycle: Free -> Active -> (Stop requested) Stopping -> Free</summary>
    public abstract class RtVoice
    {
        public const int Free = 0, Active = 1, Stopping = 2;
        int state;
        public int State { get => Volatile.Read(ref state); protected set => Volatile.Write(ref state, value); }
        protected volatile bool stopReq;
        protected int sr;
        protected const int Tick = 32;
        protected double dt;
        protected float aGain, aPan, aShort;       // smoothing coefficients for tc 0.05 / 0.05 / 0.03 at the control rate
        protected float gain, pan;
        protected float stopSamples;

        protected static float Coef(double tc, double dt) => (float)(1.0 - Math.Exp(-dt / tc));

        /// <summary>mark the slot usable by the main thread; call only from the main thread when State == Free</summary>
        public bool TryAcquire()
        {
            if (State != Free) return false;
            return true;
        }

        public void Stop() { stopReq = true; }

        protected static void PanGains(float pan, out float l, out float r)
        {
            float x = (Dsp.Clamp(pan, -1f, 1f) + 1f) * 0.5f;
            double a = x * Math.PI * 0.5;
            l = (float)Math.Cos(a); r = (float)Math.Sin(a);
        }

        /// <summary>adds this voice's stereo output into L/R. Returns false when the slot has been freed.</summary>
        public abstract void Render(float[] L, float[] R, int off, int n);
    }

    /// <summary>Small buzzy kart motor: saw + detuned square + sub triangle -> resonant lowpass -> LFO tremolo.</summary>
    public sealed class EngineVoice : RtVoice
    {
        volatile float rpmT, loadT, volT, panT;
        volatile bool hasParams;
        double pA, pB, pS, pL;
        float rs, wob, wobAcc, fS = 55f, lpF = 380f;
        Biquad lp;
        Rng rng;
        readonly float aRs, aF, aLp;
        int stopTicks;

        public EngineVoice(int sampleRate, uint seed)
        {
            sr = sampleRate; dt = Tick / (double)sampleRate;
            aGain = Coef(0.05, dt); aPan = Coef(0.05, dt); aShort = Coef(0.03, dt);
            aRs = Coef(1.0 / 60.0 / -Math.Log(0.6), dt);   // web: rs += (rpm - rs) * 0.4 once per 60 Hz update
            aF = Coef(0.05, dt); aLp = Coef(0.06, dt);
            rng = new Rng(seed);
        }

        /// <summary>main thread: claim this (Free) slot and start it silent until the first SetParams</summary>
        public void Begin()
        {
            hasParams = false; stopReq = false; rpmT = 0; loadT = 0; volT = 0; panT = 0;
            pA = pB = pS = pL = 0; rs = 0; wob = 0; wobAcc = 0; fS = 55f; lpF = 380f; gain = 0; pan = 0;
            lp = default; lp.Configure(FilterType.LowPass, 2.2, sr, 500);
            stopTicks = 0; tickLeft = 0;
            State = Active;
        }

        public void SetParams(float rpm, float load, float volume, float panV)
        {
            rpmT = Dsp.Clamp(Dsp.Num(rpm, rpmT), 0f, 1f);
            loadT = Dsp.Clamp(Dsp.Num(load, loadT), 0f, 1f);
            volT = Dsp.Clamp(Dsp.Num(volume, 1f), 0f, 2f);
            panT = Dsp.Clamp(Dsp.Num(panV, 0f), -1f, 1f);
            hasParams = true;
        }

        // per-tick state, persisted so the result does not depend on the host's block size
        int tickLeft;
        float gl, gr;
        double incA, incB, incS;

        bool BeginTick()
        {
            bool stopping = stopReq;
            if (stopping && State == Active) { State = Stopping; stopTicks = (int)(0.25 * sr / Tick) + 1; }
            if (State == Stopping && --stopTicks <= 0) { State = Free; return false; }
            float rpm = rpmT, load = loadT, vol = hasParams ? volT : 0f;

            rs += (rpm - rs) * aRs;
            wobAcc += (float)dt;
            while (wobAcc >= 1f / 60f) { wobAcc -= 1f / 60f; wob = Dsp.Clamp(wob * 0.9f + (rng.Next01() - 0.5f) * 0.004f, -0.007f, 0.007f); }
            float f = 55f * (float)Math.Pow(4.0, rs) * (1f + wob);
            fS += (f - fS) * aF;
            lpF += (380f + load * 1500f + rs * 1000f - lpF) * aLp;
            lp.SetFreq(lpF);
            float gT = stopping ? 0f : vol * 0.2f * (0.6f + 0.4f * load) * (0.75f + 0.25f * rs);
            gain += (gT - gain) * (stopping ? aShort : aGain);
            pan += (panT - pan) * aPan;
            PanGains(pan, out gl, out gr);
            incA = fS / (double)sr; incB = fS * 1.0145 / sr; incS = fS * 0.5 / sr;
            return true;
        }

        public override void Render(float[] L, float[] R, int off, int n)
        {
            if (State == Free) return;
            int i = 0;
            while (i < n)
            {
                if (tickLeft == 0) { if (!BeginTick()) return; tickLeft = Tick; }
                int m = Math.Min(tickLeft, n - i);
                for (int j = 0; j < m; j++)
                {
                    float x = 0.5f * Dsp.Osc(Wave.Saw, pA, incA) + 0.2f * Dsp.Osc(Wave.Square, pB, incB) + 0.6f * Dsp.Osc(Wave.Triangle, pS, incS);
                    x = lp.Process(x);
                    float y = x * (1f + 0.24f * Dsp.Sine(pL)) * gain;
                    L[off + i + j] += y * gl; R[off + i + j] += y * gr;
                    pA += incA; if (pA >= 1.0) pA -= 1.0;
                    pB += incB; if (pB >= 1.0) pB -= 1.0;
                    pS += incS; if (pS >= 1.0) pS -= 1.0;
                    pL += incS; if (pL >= 1.0) pL -= 1.0;   // lfo runs at f*0.5 like the web voice
                }
                tickLeft -= m; i += m;
            }
        }
    }

    public enum LoopKind { Skid, Offroad, BoostFlame, Wind }

    /// <summary>Noise-based loops: skid squeal, off-road rumble, boost flame, wind. Update(volume, pan, rate) like the web handle.</summary>
    public sealed class LoopVoice : RtVoice
    {
        volatile float volT, panT, rateT;
        volatile bool hasParams;
        readonly LoopKind kind;
        Rng rng;
        Biquad f1, f2;
        double lfoP, oscP;
        float rateS = 1f, level;
        readonly float aRate, aRateWind, aVol;
        int stopTicks;

        public LoopKind Kind => kind;

        public LoopVoice(int sampleRate, LoopKind kind, uint seed)
        {
            sr = sampleRate; this.kind = kind; dt = Tick / (double)sampleRate;
            aGain = Coef(0.06, dt); aPan = Coef(0.05, dt); aShort = Coef(0.03, dt); aVol = aGain;
            aRate = Coef(0.08, dt); aRateWind = Coef(0.1, dt);
            rng = new Rng(seed);
        }

        public void Begin()
        {
            hasParams = false; stopReq = false; volT = 0; panT = 0; rateT = 1; rateS = 1f; gain = 0; pan = 0; lfoP = 0; oscP = 0; stopTicks = 0; tickLeft = 0;
            f1 = default; f2 = default;
            switch (kind)
            {
                case LoopKind.Skid: f1.Configure(FilterType.HighPass, 0.7, sr, 1000); f2.Configure(FilterType.BandPass, 7, sr, 2300); level = 0.14f; break;
                case LoopKind.Offroad: f1.Configure(FilterType.LowPass, 0.7, sr, 450); f2.Configure(FilterType.BandPass, 1, sr, 1500); level = 0.22f; break;
                case LoopKind.BoostFlame: f1.Configure(FilterType.BandPass, 0.5, sr, 800); f2.Configure(FilterType.HighPass, 0.7, sr, 2800); level = 0.2f; break;
                default: f1.Configure(FilterType.BandPass, 0.8, sr, 650); level = 0.14f; break;
            }
            State = Active;
        }

        public void SetParams(float volume, float panV, float rate)
        {
            volT = Dsp.Clamp(Dsp.Num(volume, 1f), 0f, 2f);
            panT = Dsp.Clamp(Dsp.Num(panV, 0f), -1f, 1f);
            rateT = Dsp.Clamp(Dsp.Num(rate, 1f), 0.25f, 4f);
            hasParams = true;
        }

        int tickLeft;
        float gl, gr;
        double lfoInc, oscInc;

        bool BeginTick()
        {
            bool stopping = stopReq;
            if (stopping && State == Active) { State = Stopping; stopTicks = (int)(0.25 * sr / Tick) + 1; }
            if (State == Stopping && --stopTicks <= 0) { State = Free; return false; }
            rateS += (rateT - rateS) * (kind == LoopKind.Wind ? aRateWind : aRate);
            float gT = stopping || !hasParams ? 0f : volT * level;
            gain += (gT - gain) * (stopping ? aShort : aGain);
            pan += (panT - pan) * aPan;
            PanGains(pan, out gl, out gr);
            float r = rateS;
            lfoInc = 0; oscInc = 0;
            switch (kind)
            {
                case LoopKind.Skid: f2.SetFreq(2300.0 * r); lfoInc = 7.0 / sr; break;
                case LoopKind.Offroad: f1.SetFreq(450.0 * r); lfoInc = 12.0 * r / sr; break;
                case LoopKind.BoostFlame: f1.SetFreq(800.0 * r); lfoInc = 24.0 / sr; oscInc = 70.0 * r / sr; break;
                default: lfoInc = 0.27 / sr; break;
            }
            return true;
        }

        public override void Render(float[] L, float[] R, int off, int n)
        {
            if (State == Free) return;
            int i = 0;
            while (i < n)
            {
                if (tickLeft == 0) { if (!BeginTick()) return; tickLeft = Tick; }
                int m = Math.Min(tickLeft, n - i);
                float r = rateS;
                for (int j = 0; j < m; j++)
                {
                    float nz = rng.Next();
                    float lfo = Dsp.Sine(lfoP);
                    float y;
                    switch (kind)
                    {
                        case LoopKind.Skid:
                        {
                            float a = f2.Process(f1.Process(nz)) * 4.5f;
                            double fsq = 1850.0 * r + 40.0 * lfo;
                            float sq = Dsp.Osc(Wave.Triangle, oscP, fsq / sr) * 0.05f;
                            oscP += fsq / sr; if (oscP >= 1.0) oscP -= 1.0;
                            y = a + sq;
                            break;
                        }
                        case LoopKind.Offroad:
                            y = f1.Process(nz) * (1.4f + 0.6f * lfo) + f2.Process(nz) * 0.18f;
                            break;
                        case LoopKind.BoostFlame:
                        {
                            float a = f1.Process(nz) * (1.6f + 0.3f * lfo);
                            y = a + f2.Process(nz) * 0.3f + Dsp.Osc(Wave.Triangle, oscP, oscInc) * 0.16f;
                            oscP += oscInc; if (oscP >= 1.0) oscP -= 1.0;
                            break;
                        }
                        default: // wind: bandpass swept by a 0.27 Hz LFO, amplitude modulated by the same LFO
                            y = f1.Process(nz) * (2.2f + 0.5f * lfo);
                            break;
                    }
                    if (kind == LoopKind.Wind && (tickLeft - j & 7) == 0) f1.SetFreq(650.0 * r + 250.0 * lfo);
                    y *= gain;
                    L[off + i + j] += y * gl; R[off + i + j] += y * gr;
                    lfoP += lfoInc; if (lfoP >= 1.0) lfoP -= 1.0;
                }
                tickLeft -= m; i += m;
            }
        }
    }
}
