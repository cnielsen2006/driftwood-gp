// Driftwood GP audio - the web synth.js primitives (tone / fm / nburst) on top of Synth chains.
// Same parameters and defaults as the JS versions; "t" is seconds on the Synth timeline.
using System;

namespace DriftwoodGP.Audio
{
    public static class Kit
    {
        /// <summary>
        /// Oscillator with percussive (default) or gated envelope, optional exponential pitch slide f -> f2, lowpass and vibrato.
        /// Port of tone(): { type, f, f2, gd, dur, vol, a, env, r, lp, q, vib:[hz, depthHz] }.
        /// </summary>
        public static void Tone(Synth s, double t, Wave type, double f, double dur, double vol = 0.4, double f2 = 0, double gd = -1,
            double a = 0.003, bool gate = false, double rel = 0.05, double lp = 0, double q = 0.7, double vibHz = 0, double vibDepth = 0)
        {
            double end = t + (gate ? dur + rel : a + dur) + 0.03;
            Chain c = s.Begin(t, end);
            int i = c.Add(type, f);
            if (f2 > 0) c.Ramp(i, f2, (gd >= 0 ? gd : dur) + a);
            if (gate) c.Env.Gate((float)vol, a, dur, rel); else c.Env.Perc((float)vol, dur, a);
            if (lp > 0) c.Filter(FilterType.LowPass, lp, q);
            if (vibHz > 0) { c.Lfo(vibHz); c.Vib(i, vibDepth); }
        }

        /// <summary>two-operator FM bell/pluck. Port of fm(): { fc, ratio, idx, idx2, dur, vol, a, type }</summary>
        public static void Fm(Synth s, double t, double fc, double dur, double vol, double ratio = 2, double idx = 2, double idx2 = 0.1,
            double a = 0.002, Wave type = Wave.Sine)
        {
            double mf = fc * ratio;
            Chain c = s.Begin(t, t + a + dur + 0.03);
            int i = c.Add(type, fc);
            c.Fm(i, mf, idx * mf, Math.Max(idx2 * mf, 1.0), dur * 0.8);
            c.Env.Perc((float)vol, dur, a);
        }

        /// <summary>filtered noise burst with optional exponential filter sweep. Port of nburst(): { dur, vol, type, f, f2, q, a }</summary>
        public static void NBurst(Synth s, double t, double dur, double vol, FilterType type = FilterType.BandPass, double f = 2000,
            double f2 = 0, double q = 1, double a = 0.002)
        {
            Chain c = s.Begin(t, t + dur + a + 0.05);
            c.Noise(1f);
            c.Filter(type, f, q);
            if (f2 > 0) c.FilterRamp(f2, dur + a);
            c.Env.Perc((float)vol, dur, a);
        }

        // ---- convenience constructors used by several instruments
        internal static Chain Osc1(Synth s, double t, double end, Wave w, double f, double f2, double ramp, float peak, double decay, double a)
        {
            Chain c = s.Begin(t, end);
            int i = c.Add(w, f);
            if (f2 > 0) c.Ramp(i, f2, ramp);
            c.Env.Perc(peak, decay, a);
            return c;
        }
    }
}
