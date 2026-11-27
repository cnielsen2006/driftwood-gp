// EditMode tests of the DSP core: the building blocks are compared with measurements taken from Chrome's WebAudio implementation
// (tools/audio_ref.html probes) so the port stays honest, plus block-size independence and click-freedom of the real-time voices.
using System;
using NUnit.Framework;

namespace DriftwoodGP.Audio.Tests
{
    public class CoreTests
    {
        const int SR = 44100;

        // ------------------------------------------------------------------------------------------ biquad = Chrome BiquadFilterNode
        struct BqCase { public string Type; public double F, Q; public double[] Freqs, Mags; }
        static BqCase B(string t, double f, double q, double[] freqs, double[] mags) => new BqCase { Type = t, F = f, Q = q, Freqs = freqs, Mags = mags };

        // BiquadFilterNode.getFrequencyResponse() values from Chrome (44.1 kHz)
        static readonly BqCase[] ChromeBiquads =
        {
            B("lowpass", 3200, 0.7, new double[] { 800, 1600, 2560, 3200, 4000, 6400, 12800 }, new double[] { 1.03463, 1.13260, 1.21867, 1.08393, 0.76471, 0.25134, 0.03288 }),
            B("lowpass", 500, 2.2, new double[] { 125, 250, 400, 500, 625, 1000, 2000 }, new double[] { 1.04449, 1.18405, 1.39311, 1.28825, 0.89116, 0.29517, 0.06442 }),
            B("lowpass", 1300, 0.6, new double[] { 325, 650, 1040, 1300, 1625, 2600, 5200 }, new double[] { 1.03491, 1.13161, 1.20664, 1.07152, 0.76982, 0.27768, 0.05903 }),
            B("lowpass", 2000, 5, new double[] { 500, 1000, 1600, 2000, 2500, 4000, 8000 }, new double[] { 1.05415, 1.24556, 1.73224, 1.77828, 1.09892, 0.29661, 0.05229 }),
            B("highpass", 7500, 1, new double[] { 1875, 3750, 6000, 7500, 9375, 15000 }, new double[] { 0.05318, 0.24105, 0.74276, 1.12202, 1.25176, 1.06369 }),
            B("highpass", 1000, 0.7, new double[] { 250, 500, 800, 1000, 1250, 2000, 4000 }, new double[] { 0.06452, 0.28313, 0.77848, 1.08393, 1.21791, 1.13451, 1.03399 }),
            B("bandpass", 2300, 7, new double[] { 575, 1150, 1840, 2300, 2875, 4600, 9200 }, new double[] { 0.03771, 0.09376, 0.29855, 1.00000, 0.29630, 0.09062, 0.03220 }),
            B("bandpass", 800, 0.5, new double[] { 200, 400, 640, 800, 1000, 1600, 3200 }, new double[] { 0.47017, 0.79961, 0.97553, 1.00000, 0.97548, 0.79843, 0.46379 }),
        };

        [Test]
        public void BiquadMatchesChromeFrequencyResponse()
        {
            foreach (var c in ChromeBiquads)
            {
                var t = c.Type == "lowpass" ? FilterType.LowPass : c.Type == "highpass" ? FilterType.HighPass : FilterType.BandPass;
                var bq = new Biquad();
                bq.Configure(t, c.Q, SR, c.F);
                for (int i = 0; i < c.Freqs.Length; i++)
                    Assert.AreEqual(c.Mags[i], bq.Response(c.Freqs[i]), c.Mags[i] * 0.01 + 1e-4, c.Type + " " + c.F + " Q" + c.Q + " @" + c.Freqs[i]);
            }
        }

        // ------------------------------------------------------------------------------------------ oscillators
        static double Rms(Wave w, double f, double sr)
        {
            double inc = f / sr, p = 0, s = 0; int n = (int)sr;
            for (int i = 0; i < n; i++) { float v = Dsp.Osc(w, p, inc); s += v * v; p += inc; if (p >= 1) p -= 1; }
            return Math.Sqrt(s / n);
        }

        [Test]
        public void OscillatorLevelsMatchChromeNormalisation()
        {
            // Chrome: sine 0.707, saw 0.489, square 0.848, triangle 0.577 (band limited + normalised tables)
            Assert.AreEqual(0.707, Rms(Wave.Sine, 220, SR), 0.01);
            Assert.AreEqual(0.489, Rms(Wave.Saw, 220, SR), 0.015);
            Assert.AreEqual(0.848, Rms(Wave.Square, 220, SR), 0.02);
            Assert.AreEqual(0.577, Rms(Wave.Triangle, 220, SR), 0.01);
            // phase 0 outputs 0 and rises (saw), like the WebAudio periodic waves
            foreach (Wave w in new[] { Wave.Sine, Wave.Saw, Wave.Square, Wave.Triangle }) Assert.AreEqual(0f, Dsp.Osc(w, 0.0, 0.005), 1e-6, w.ToString());
            Assert.Greater(Dsp.Osc(Wave.Saw, 0.1, 0.005), 0.1f);
        }

        // ------------------------------------------------------------------------------------------ compressor = Chrome DynamicsCompressorNode
        static double SteadyGain(DynamicsCompressor c, double amp)
        {
            int n = 3 * SR;
            var L = new float[n]; var R = new float[n];
            for (int i = 0; i < n; i++) L[i] = R[i] = (float)(amp * Math.Sin(2 * Math.PI * 440 * i / SR));
            c.Process(L, R, 0, n);
            double s = 0; int cnt = 0;
            for (int i = 2 * SR; i < (int)(2.8 * SR); i++) { s += L[i] * (double)L[i]; cnt++; }
            return 20 * Math.Log10(Math.Sqrt(s / cnt) / (amp / Math.Sqrt(2)));
        }

        [Test]
        public void CompressorMatchesChromeSteadyStateGain()
        {
            // measured in Chrome (OfflineAudioContext, 440 Hz sine, gain over 2.0-2.8 s)
            double[] amps = { 0.01, 0.2, 0.4, 0.7, 1.0 };
            double[] comp = { 2.69, 2.69, 1.93, 0.14, -1.62 };
            double[] lim = { 2.85, 2.85, 2.85, 1.12, -1.77 };
            for (int i = 0; i < amps.Length; i++)
            {
                Assert.AreEqual(comp[i], SteadyGain(new DynamicsCompressor(SR, -14, 14, 3, 0.006, 0.2), amps[i]), 0.2, "comp amp " + amps[i]);
                Assert.AreEqual(lim[i], SteadyGain(new DynamicsCompressor(SR, -5, 0, 20, 0.001, 0.09), amps[i]), 0.2, "limiter amp " + amps[i]);
            }
        }

        [Test]
        public void MasterChainKeepsLoudSignalsBelowFullScale()
        {
            var m = new MasterChain(SR);
            int n = 2 * SR;
            var L = new float[n]; var R = new float[n];
            var rng = new Rng(3);
            for (int i = 0; i < n; i++) { float x = 3f * rng.Next(); L[i] = x; R[i] = -x; }
            m.Process(L, R, 0, n);
            float pk = 0; for (int i = SR / 4; i < n; i++) pk = Math.Max(pk, Math.Max(Math.Abs(L[i]), Math.Abs(R[i])));
            Assert.Less(pk, 1.0f, "limiter must keep +10 dB white noise below 1.0 after it has settled");
        }

        [Test]
        public void ReverbWetGainMatchesTheWebConvolver()
        {
            // web: ConvolverNode with a normalised 1.3 s noise IR -> about 0.30 (-10.4 dB) RMS gain per channel for white noise, x0.5 return
            var rng = new Rng(11);
            int n = 4 * SR;
            var x = new float[n]; for (int i = 0; i < n; i++) x[i] = rng.Next() * 0.5f;
            var L = new float[n]; var R = new float[n];
            new Reverb(SR).Process(x, 0, L, R, 0, n);
            double sx = 0, sl = 0, sr = 0;
            for (int i = SR; i < n; i++) { sx += x[i] * x[i]; sl += L[i] * L[i]; sr += R[i] * R[i]; }
            Assert.AreEqual(0.15, Math.Sqrt(sl / sx), 0.02);
            Assert.AreEqual(0.15, Math.Sqrt(sr / sx), 0.02);
        }

        // ------------------------------------------------------------------------------------------ envelope / synth
        [Test]
        public void EnvelopeFollowsAudioParamSemantics()
        {
            var e = new Envelope();
            e.Perc(0.5f, 0.1, 0.01);
            Assert.AreEqual(Dsp.Eps, e.Eval(0), 1e-7);
            Assert.AreEqual(0.25, e.Eval(0.005), 0.02);                 // linear attack
            Assert.AreEqual(0.5, e.Eval(0.01), 1e-4);
            Assert.AreEqual(0.5 * Math.Sqrt(Dsp.Eps / 0.5), e.Eval(0.06), 0.002);   // exponential decay: geometric mean at the midpoint
            Assert.AreEqual(Dsp.Eps, e.Eval(0.5), 1e-7);                // holds the last value
            e.Rewind();
            e.Gate(0.4f, 0.01, 0.2, 0.05);
            Assert.AreEqual(0.4, e.Eval(0.1), 1e-4);                    // hold
            Assert.AreEqual(0.4, e.Eval(0.2), 1e-4);
            Assert.Less(e.Eval(0.23), 0.05);                            // release
        }

        [Test]
        public void SynthOutputIsIndependentOfBlockSize()
        {
            float[] reference = null;
            foreach (int block in new[] { 4096, 1000, 128, 37 })
            {
                var s = new Synth(SR, 64);
                SfxRecipes.Table["explosion"](s, 0.01, 1.0);
                SfxRecipes.Table["finish"](s, 0.2, 1.0);
                var buf = new float[SR * 2];
                for (int p = 0; p < buf.Length; p += block) s.Render(buf, p, Math.Min(block, buf.Length - p));
                if (reference == null) { reference = buf; continue; }
                float maxDiff = 0; for (int i = 0; i < buf.Length; i++) maxDiff = Math.Max(maxDiff, Math.Abs(buf[i] - reference[i]));
                Assert.Less(maxDiff, 1e-5f, "block " + block);
            }
        }

        [Test]
        public void SfxClipsStartAndEndSilently()
        {
            foreach (string name in GameAudioNames.SfxNames)
            {
                float[] d = OfflineRender.SfxClipData(name, SR);
                Assert.IsNotNull(d, name);
                Assert.Greater(d.Length, SR / 20, name);
                Assert.Less(Math.Abs(d[0]), 0.02f, name + " start");
                Assert.Less(Math.Abs(d[d.Length - 1]), 1e-3f, name + " end");
                float pk = 0; foreach (float v in d) { Assert.IsTrue(Dsp.IsFinite(v), name); pk = Math.Max(pk, Math.Abs(v)); }
                Assert.Greater(pk, 0.05f, name + " is silent");
            }
        }

        // ------------------------------------------------------------------------------------------ real-time voices
        static float[] RenderEngine(int block, Action<EngineVoice, double> perBlock, double seconds, out EngineVoice v)
        {
            v = new EngineVoice(SR, 5u);
            v.Begin();
            int n = (int)(seconds * SR);
            var L = new float[n]; var R = new float[n];
            for (int p = 0; p < n; p += block)
            {
                perBlock?.Invoke(v, p / (double)SR);
                v.Render(L, R, p, Math.Min(block, n - p));
            }
            return L;
        }

        static float[] RenderLoop(LoopKind k, int block, Func<double, (float vol, float pan, float rate, bool stop)> sched, double seconds)
        {
            var v = new LoopVoice(SR, k, 7u); v.Begin();
            int n = (int)(seconds * SR); var L = new float[n]; var R = new float[n];
            bool stopped = false;
            for (int p = 0; p < n; p += block)
            {
                var s = sched(p / (double)SR);
                v.SetParams(s.vol, s.pan, s.rate);
                if (s.stop && !stopped) { v.Stop(); stopped = true; }
                v.Render(L, R, p, Math.Min(block, n - p));
            }
            return L;
        }

        [Test]
        public void EngineAndLoopsAreIndependentOfBlockSize()
        {
            // constant parameters: identical output for any render block size, including odd ones
            float[] c1 = RenderEngine(37, (v, t) => v.SetParams(0.5f, 0.5f, 1f, 0.3f), 0.5, out _);
            float[] c2 = RenderEngine(4096, (v, t) => v.SetParams(0.5f, 0.5f, 1f, 0.3f), 0.5, out _);
            for (int i = 0; i < c1.Length; i++) Assert.AreEqual(c2[i], c1[i], 1e-6f, "engine sample " + i);
            foreach (LoopKind k in Enum.GetValues(typeof(LoopKind)))
            {
                float[] r1 = null;
                foreach (int block in new[] { 1, 33, 1024 })
                {
                    float[] l = RenderLoop(k, block, t => (1f, 0.2f, 1.2f, false), 0.5);
                    if (r1 == null) { r1 = l; continue; }
                    for (int i = 0; i < l.Length; i++) Assert.AreEqual(r1[i], l[i], 1e-6f, k + " block " + block + " sample " + i);
                }
            }
        }

        [Test]
        public void EngineAndLoopParameterChangesDoNotClick()
        {
            // engine (tonal): the largest sample-to-sample step across an rpm / volume / pan jump stays within what the steady states produce
            Func<float, float, float, float, float[]> steadyAt = (rpm, load, vol, pan) => RenderEngine(256, (v, t) => v.SetParams(rpm, load, vol, pan), 1.5, out _);
            float stepA = MaxStep(steadyAt(0.2f, 0.2f, 0.3f, 0f), SR / 2, SR), stepB = MaxStep(steadyAt(1f, 1f, 1.5f, 0f), SR / 2, SR);
            float[] jump = RenderEngine(256, (v, t) => v.SetParams(t < 0.8 ? 0.2f : 1.0f, t < 0.8 ? 0.2f : 1.0f, t < 0.8 ? 0.3f : 1.5f, 0f), 1.5, out _);
            Assert.Less(MaxStep(jump, (int)(0.7 * SR), (int)(1.4 * SR)), Math.Max(stepA, stepB) * 1.3f + 0.005f, "engine step on parameter jump");
            Assert.Less(Math.Abs(jump[0]), 0.01f, "engine fade-in");
            // loops (noise): compare with the steady states on either side of a volume / rate jump, and with the stop fade
            foreach (LoopKind k in Enum.GetValues(typeof(LoopKind)))
            {
                float a = MaxStep(RenderLoop(k, 128, t => (0.5f, 0f, 0.8f, false), 1.0), SR / 2, SR);
                float b = MaxStep(RenderLoop(k, 128, t => (1.5f, 0f, 1.8f, false), 1.0), SR / 2, SR);
                float[] jumpL = RenderLoop(k, 128, t => (t < 0.5 ? 0.5f : 1.5f, 0f, t < 0.5 ? 0.8f : 1.8f, t >= 1.2), 2.0);
                float limit = Math.Max(a, b) * 1.5f + 0.01f;
                Assert.Less(MaxStep(jumpL, (int)(0.4 * SR), (int)(1.1 * SR)), limit, k + " step across volume/rate change");
                Assert.Less(MaxStep(jumpL, (int)(1.2 * SR), jumpL.Length), limit, k + " step while stopping");
                Assert.AreEqual(0f, jumpL[jumpL.Length - 1], 1e-3f, k + " must end silent");
            }
        }

        static float MaxStep(float[] x, int from, int to)
        {
            float m = 0; for (int i = Math.Max(1, from); i < to && i < x.Length; i++) m = Math.Max(m, Math.Abs(x[i] - x[i - 1]));
            return m;
        }
    }
}
