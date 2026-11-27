// Driftwood GP audio - automation timeline with the WebAudio AudioParam event semantics the web recipes rely on:
// setValueAtTime (Set), linearRampToValueAtTime (Lin), exponentialRampToValueAtTime (Exp). Times are seconds relative to
// the chain start. Evaluation is stateless apart from a forward-only cursor, so it can be sampled at control rate.
using System;

namespace DriftwoodGP.Audio
{
    public sealed class Envelope
    {
        public const int Capacity = 16;
        const byte KSet = 0, KLin = 1, KExp = 2;

        readonly double[] time = new double[Capacity];
        readonly float[] value = new float[Capacity];
        readonly byte[] kind = new byte[Capacity];
        int count, cursor;

        public int Count => count;

        public void Clear() { count = 0; cursor = 0; }

        void Add(byte k, double t, float v)
        {
            if (count >= Capacity) return;
            // events are appended in time order by every recipe; keep a stable insertion sort anyway
            int i = count++;
            while (i > 0 && time[i - 1] > t) { time[i] = time[i - 1]; value[i] = value[i - 1]; kind[i] = kind[i - 1]; i--; }
            time[i] = t; value[i] = v; kind[i] = k;
        }

        public Envelope Set(double t, float v) { Add(KSet, t, v); return this; }
        public Envelope Lin(double t, float v) { Add(KLin, t, v); return this; }
        public Envelope Exp(double t, float v) { Add(KExp, t, v < Dsp.Eps * 0.5f ? Dsp.Eps * 0.5f : v); return this; }

        /// <summary>percussive: fast linear attack to peak, exponential decay to the floor (web perc())</summary>
        public Envelope Perc(float peak, double decay, double a)
        {
            Clear();
            Set(0, Dsp.Eps);
            Lin(a, Math.Max(peak, Dsp.Eps * 2));
            Exp(a + decay, Dsp.Eps);
            return this;
        }

        /// <summary>gated: attack, hold, exponential release (web gate())</summary>
        public Envelope Gate(float peak, double a, double dur, double r)
        {
            Clear();
            a = Math.Min(a, dur * 0.5);
            float pk = Math.Max(peak, Dsp.Eps * 2);
            Set(0, Dsp.Eps);
            Lin(a, pk);
            Set(dur, pk);
            Exp(dur + r, Dsp.Eps);
            return this;
        }

        /// <summary>value at time tau (seconds). Call with non-decreasing tau (the cursor only moves forward).</summary>
        public float Eval(double tau)
        {
            if (count == 0) return 1f;
            while (cursor + 1 < count && time[cursor + 1] <= tau) cursor++;
            if (cursor + 1 >= count) return value[cursor];
            int e = cursor + 1;
            if (tau < time[0]) return value[0];
            byte k = kind[e];
            if (k == KSet) return value[cursor];
            double span = time[e] - time[cursor];
            double fr = span > 1e-12 ? (tau - time[cursor]) / span : 1.0;
            if (fr < 0) fr = 0; else if (fr > 1) fr = 1;
            float v0 = value[cursor], v1 = value[e];
            if (k == KLin) return (float)(v0 + (v1 - v0) * fr);
            return (float)(v0 * Math.Pow(v1 / v0, fr));
        }

        /// <summary>rewind so Eval can be driven from t=0 again</summary>
        public void Rewind() { cursor = 0; }
    }
}
