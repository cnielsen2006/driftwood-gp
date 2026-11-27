// Driftwood GP audio - melodic instruments (INST), chord voices (COMP) and drums (DRUM), ported 1:1 from src/core/audio/synth.js.
// Signatures: Inst(synth, t, freq, dur, vel), Comp(synth, t, midiNotes, dur, vel), Drum(synth, t, vel). t = seconds on the synth timeline.
using System;
using System.Collections.Generic;

namespace DriftwoodGP.Audio
{
    public delegate void InstFn(Synth s, double t, double f, double dur, double v);
    public delegate void CompFn(Synth s, double t, int[] notes, double dur, double v);
    public delegate void DrumFn(Synth s, double t, double v);

    public static class Instruments
    {
        static double Clamp(double x, double a, double b) => x < a ? a : x > b ? b : x;
        static double Min(double a, double b) => a < b ? a : b;
        static double Max(double a, double b) => a > b ? a : b;
        static double Mtof(int m) => Dsp.MToF(m);

        public static readonly Dictionary<string, InstFn> Inst = new Dictionary<string, InstFn>
        {
            { "pluck", Pluck }, { "marimba", Marimba }, { "steel", Steel }, { "flute", Flute }, { "bell", Bell }, { "glass", Glass },
            { "lead", (s, t, f, d, v) => SawVoice(s, t, f, d, v, 8, 9, 3.5, 0.2, 0.008, 0.12, 3, 0.26, 0, 0, 0) },
            { "grit", (s, t, f, d, v) => SawVoice(s, t, f, d, v, 14, 8, 3, 0.15, 0.005, 0.08, 5, 0.22, 0.4, 0, 0) },
            { "brass", (s, t, f, d, v) => SawVoice(s, t, f, d, v, 5, 2, 6, 0.07, 0.035, 0.1, 1.2, 0.24, 0.25, 0, 0) },
            { "fiddle", (s, t, f, d, v) => SawVoice(s, t, f, d, v, 3, 5, 5, 0.12, 0.05, 0.1, 0.8, 0.26, 0, 0.005, 5.8) },
            { "reed", (s, t, f, d, v) => SawVoice(s, t, f, d, v, 12, 6, 5, 0.12, 0.02, 0.07, 1.5, 0.22, 0.5, 0.003, 6.2) },
            { "arpy", Arpy }, { "sub", Sub }, { "upright", Upright }, { "growl", Growl }, { "synbass", SynBass },
        };

        public static readonly Dictionary<string, CompFn> Comp = new Dictionary<string, CompFn>
        {
            { "uke", Uke }, { "stab", Stab }, { "organ", Organ }, { "reedhit", ReedHit }, { "pad", Pad },
        };

        public static readonly Dictionary<string, DrumFn> Drum = new Dictionary<string, DrumFn>
        {
            { "kick", Kick }, { "kicks", KickSoft }, { "snare", Snare }, { "clap", Clap }, { "rim", Rim }, { "hat", Hat }, { "ohat", OHat },
            { "shaker", Shaker }, { "tomhi", TomHi }, { "tomlo", TomLo }, { "clave", Clave }, { "cow", Cow }, { "crash", Crash },
        };

        // ------------------------------------------------------------------------------------------ melodic
        /// <summary>detuned saw voice with filter envelope; the base for lead/brass/fiddle/reed</summary>
        static void SawVoice(Synth s, double t, double f, double dur, double v, double det, double lpA, double lpB, double fa, double a,
            double r, double q, double gain, double sq, double vib, double vibHz)
        {
            Chain c = s.Begin(t, t + dur + r + 0.03);
            c.Filter(FilterType.LowPass, Min(f * lpA, 9000), q).FilterRamp(Min(f * lpB, 9000), fa);
            c.Env.Gate((float)(v * gain), a, dur, r);
            int ia = c.Add(Wave.Saw, f, det), ib = c.Add(Wave.Saw, f, -det);
            if (sq > 0) c.Add(Wave.Square, f, 0, (float)sq);
            if (vib > 0) { c.Lfo(vibHz); c.Vib(ia, f * vib).Vib(ib, f * vib); }
        }

        static void Pluck(Synth s, double t, double f, double dur, double v)
        {
            Chain c = s.Begin(t, t + 0.42);
            c.Filter(FilterType.LowPass, Min(f * 7, 5000), 0.8).FilterRamp(f * 1.6, 0.22);
            c.Env.Perc((float)(v * 0.42), 0.34, 0.002);
            c.Add(Wave.Saw, f); c.Add(Wave.Triangle, f);
        }

        static void Marimba(Synth s, double t, double f, double dur, double v)
        {
            double dec = Clamp(0.95 - f / 1700, 0.16, 0.6);
            Chain c = s.Begin(t, t + dec + 0.05);
            c.Env.Perc((float)(v * 0.5), dec, 0.002);
            c.Add(Wave.Sine, f);
            Chain c2 = s.Begin(t, t + 0.1);
            c2.Env.Perc((float)(v * 0.2), 0.07, 0.001);
            c2.Add(Wave.Sine, f * 4);
        }

        static void Steel(Synth s, double t, double f, double dur, double v)
        {
            Kit.Fm(s, t, f, Clamp(dur * 1.1 + 0.25, 0.3, 0.7), v * 0.42, ratio: 2, idx: 1.5, idx2: 0.2, a: 0.004);
            Chain c = s.Begin(t, t + 0.3);
            c.Env.Perc((float)(v * 0.12), 0.25, 0.004);
            c.Add(Wave.Sine, f * 3);
        }

        static void Flute(Synth s, double t, double f, double dur, double v)
        {
            Chain c = s.Begin(t, t + dur + 0.14);
            c.Env.Gate((float)(v * 0.34), 0.05, dur, 0.1);
            int ia = c.Add(Wave.Sine, f), ib = c.Add(Wave.Triangle, f, 0, 0.22f);
            c.Lfo(5.1).Vib(ia, f * 0.006).Vib(ib, f * 0.006);
            Chain n = s.Begin(t, t + dur + 0.15);
            n.Noise(1f).Filter(FilterType.BandPass, f * 2, 2.5);
            n.Env.Perc((float)(v * 0.05), Min(dur, 0.5), 0.03);
        }

        static void Bell(Synth s, double t, double f, double dur, double v)
        {
            Kit.Fm(s, t, f, 1.0, v * 0.3, ratio: 3.5, idx: 2.2, idx2: 0.08, a: 0.001);
            Chain c = s.Begin(t, t + 0.8);
            c.Env.Perc((float)(v * 0.1), 0.7, 0.001);
            c.Add(Wave.Sine, f * 2);
        }

        static void Glass(Synth s, double t, double f, double dur, double v)
        {
            Kit.Fm(s, t, f, 0.7, v * 0.28, ratio: 4.01, idx: 1.4, idx2: 0.05, a: 0.001);
            Chain c = s.Begin(t, t + 0.5);
            c.Env.Perc((float)(v * 0.12), 0.4, 0.001);
            c.Add(Wave.Triangle, f);
        }

        static void Arpy(Synth s, double t, double f, double dur, double v)
        {
            Chain c = s.Begin(t, t + 0.25);
            c.Filter(FilterType.LowPass, Min(f * 7, 7000), 2).FilterRamp(f * 1.5, 0.14);
            c.Env.Perc((float)(v * 0.3), 0.18, 0.002);
            c.Add(Wave.Saw, f, 7); c.Add(Wave.Square, f, -7);
        }

        // ------------------------------------------------------------------------------------------ basses
        static void Sub(Synth s, double t, double f, double dur, double v)
        {
            double d = Max(dur, 0.1);
            Chain c = s.Begin(t, t + d + 0.12);
            c.Env.Gate((float)(v * 0.6), 0.008, d, 0.08);
            c.Add(Wave.Sine, f); c.Add(Wave.Triangle, f * 2, 0, 0.25f);
        }

        static void Upright(Synth s, double t, double f, double dur, double v)
        {
            Chain c = s.Begin(t, t + 0.5);
            c.Filter(FilterType.LowPass, f * 9, 0.8).FilterRamp(f * 2.5, 0.2);
            c.Env.Perc((float)(v * 0.7), 0.4, 0.004);
            c.Add(Wave.Triangle, f); c.Add(Wave.Sine, f);
        }

        static void Growl(Synth s, double t, double f, double dur, double v)
        {
            double d = Max(dur, 0.08);
            Chain c = s.Begin(t, t + d + 0.1);
            c.Filter(FilterType.LowPass, f * 12, 5).FilterRamp(f * 3, 0.14);
            c.Env.Gate((float)(v * 0.42), 0.004, d, 0.06);
            c.Add(Wave.Saw, f); c.Add(Wave.Square, f * 0.5, 0, 0.8f);
        }

        static void SynBass(Synth s, double t, double f, double dur, double v)
        {
            double d = Max(dur, 0.1);
            Chain c = s.Begin(t, t + d + 0.1);
            c.Filter(FilterType.LowPass, f * 10, 3).FilterRamp(f * 2.5, 0.16);
            c.Env.Gate((float)(v * 0.5), 0.005, d, 0.07);
            c.Add(Wave.Saw, f, 6);
            c.Add(Wave.Sine, f, 0, 0.6f, post: true); // goes straight to the gain node, bypassing the lowpass
        }

        // ------------------------------------------------------------------------------------------ chords
        static void Uke(Synth s, double t, int[] notes, double dur, double v)
        {
            for (int i = 0; i < notes.Length; i++) Pluck(s, t + i * 0.007, Mtof(notes[i]), 0.3, v * (0.75 + 0.1 * i));
        }

        static void Stab(Synth s, double t, int[] notes, double dur, double v)
        {
            Chain c = s.Begin(t, t + 0.3);
            c.Filter(FilterType.LowPass, 3000, 1.5).FilterRamp(500, 0.2);
            c.Env.Perc((float)(v * 0.16), 0.2, 0.004);
            for (int i = 0; i < notes.Length; i++) { double f = Mtof(notes[i]); c.Add(Wave.Saw, f, 9); c.Add(Wave.Saw, f, -9); }
        }

        static void Organ(Synth s, double t, int[] notes, double dur, double v)
        {
            double d = Min(dur, 0.22);
            Chain c = s.Begin(t, t + d + 0.08);
            c.Env.Gate((float)(v * 0.1), 0.006, d, 0.04);
            c.Filter(FilterType.LowPass, 4200, 0.6);
            for (int i = 0; i < notes.Length; i++)
            {
                double f = Mtof(notes[i]);
                c.Add(Wave.Square, f); c.Add(Wave.Sine, f * 2, 0, 0.45f); c.Add(Wave.Sine, f * 3, 0, 0.25f);
            }
        }

        static void ReedHit(Synth s, double t, int[] notes, double dur, double v)
        {
            double d = Min(dur, 0.16);
            Chain c = s.Begin(t, t + d + 0.09);
            c.Filter(FilterType.LowPass, 2200, 1);
            c.Env.Gate((float)(v * 0.15), 0.012, d, 0.05);
            for (int i = 0; i < notes.Length; i++)
            {
                double f = Mtof(notes[i]);
                c.Add(Wave.Saw, f, 10); c.Add(Wave.Square, f, -10, 0.5f);
            }
        }

        /// <summary>sustained pad, played once per bar</summary>
        static void Pad(Synth s, double t, int[] notes, double dur, double v)
        {
            double end = dur + 0.6;
            Chain c = s.Begin(t, t + end);
            c.Filter(FilterType.LowPass, 1300, 0.6);
            float peak = (float)(v * 0.2 / Math.Sqrt(notes.Length));
            c.Env.Clear();
            c.Env.Set(0, Dsp.Eps).Lin(Min(0.3, dur * 0.4), peak).Set(dur * 0.9, peak).Exp(end - 0.02, Dsp.Eps);
            for (int i = 0; i < notes.Length; i++)
            {
                double f = Mtof(notes[i]);
                c.Add(Wave.Saw, f, 8, 0.5f); c.Add(Wave.Triangle, f, -6);
            }
        }

        // ------------------------------------------------------------------------------------------ drums
        static void Kick(Synth s, double t, double v)
        {
            Kit.Osc1(s, t, t + 0.36, Wave.Sine, 155, 46, 0.12, (float)(v * 0.95), 0.3, 0.002);
            Kit.NBurst(s, t, 0.02, v * 0.2, FilterType.HighPass, 2500);
        }

        static void KickSoft(Synth s, double t, double v) => Kit.Osc1(s, t, t + 0.28, Wave.Sine, 115, 52, 0.1, (float)(v * 0.8), 0.22, 0.003);

        static void Snare(Synth s, double t, double v)
        {
            Kit.NBurst(s, t, 0.17, v * 0.5, FilterType.HighPass, 1400, 0, 0.7);
            Kit.Osc1(s, t, t + 0.14, Wave.Triangle, 210, 150, 0.08, (float)(v * 0.45), 0.1, 0.002);
        }

        static readonly double[] ClapOffsets = { 0, 0.011, 0.022 };

        static void Clap(Synth s, double t, double v)
        {
            Chain c = s.Begin(t, t + 0.3);
            c.Noise(1f).Filter(FilterType.BandPass, 1500, 1.2);
            Envelope e = c.Env;
            e.Clear();
            e.Set(0, Dsp.Eps);
            for (int i = 0; i < 3; i++) { double d = ClapOffsets[i]; e.Lin(d + 0.001, (float)(v * 0.55)); e.Exp(d + 0.009, (float)(v * 0.12)); }
            e.Lin(0.024, (float)(v * 0.5));
            e.Exp(0.2, Dsp.Eps);
        }

        static void Rim(Synth s, double t, double v)
        {
            Kit.Osc1(s, t, t + 0.07, Wave.Triangle, 1700, 0, 0, (float)(v * 0.35), 0.04, 0.001);
            Kit.NBurst(s, t, 0.02, v * 0.2, FilterType.HighPass, 3500);
        }

        static void Hat(Synth s, double t, double v) => Kit.NBurst(s, t, 0.04, v * 0.2, FilterType.HighPass, 7500);
        static void OHat(Synth s, double t, double v) => Kit.NBurst(s, t, 0.22, v * 0.18, FilterType.HighPass, 6500);
        static void Shaker(Synth s, double t, double v) => Kit.NBurst(s, t, 0.07, v * 0.16, FilterType.BandPass, 5800, 0, 1.2, 0.012);

        static void TomHi(Synth s, double t, double v)
        {
            Kit.Osc1(s, t, t + 0.22, Wave.Sine, 420, 300, 0.06, (float)(v * 0.5), 0.16, 0.001);
            Kit.NBurst(s, t, 0.012, v * 0.15, FilterType.BandPass, 1800, 0, 1);
        }

        static void TomLo(Synth s, double t, double v) => Kit.Osc1(s, t, t + 0.3, Wave.Sine, 260, 150, 0.09, (float)(v * 0.65), 0.24, 0.002);

        static void Clave(Synth s, double t, double v) => Kit.Osc1(s, t, t + 0.08, Wave.Sine, 2400, 0, 0, (float)(v * 0.4), 0.05, 0.001);

        static void Cow(Synth s, double t, double v)
        {
            Chain c = s.Begin(t, t + 0.2);
            c.Filter(FilterType.BandPass, 830, 1.5);
            c.Env.Perc((float)(v * 0.3), 0.14, 0.001);
            c.Add(Wave.Square, 540); c.Add(Wave.Square, 810);
        }

        static void Crash(Synth s, double t, double v) => Kit.NBurst(s, t, 1.1, v * 0.22, FilterType.HighPass, 5200, 0, 1, 0.004);
    }
}
