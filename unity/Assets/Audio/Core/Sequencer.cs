// Driftwood GP audio - step sequencer (port of scheduleStep / createSequencer in src/core/audio/music.js).
// The sequencer talks to an IStepSink so tests can record the exact note stream; SynthSink plays it on a Synth.
using System;

namespace DriftwoodGP.Audio
{
    public interface IStepSink
    {
        void Inst(string name, double t, double freq, double dur, double vel);
        void Comp(string name, double t, int[] notes, double dur, double vel);
        void Drum(string name, double t, double vel);
    }

    /// <summary>plays sequencer events on a Synth through the instrument tables</summary>
    public sealed class SynthSink : IStepSink
    {
        public Synth Target;
        public SynthSink(Synth target) { Target = target; }
        public void Inst(string name, double t, double freq, double dur, double vel) { if (Instruments.Inst.TryGetValue(name, out var fn)) fn(Target, t, freq, dur, vel); }
        public void Comp(string name, double t, int[] notes, double dur, double vel) { if (Instruments.Comp.TryGetValue(name, out var fn)) fn(Target, t, notes, dur, vel); }
        public void Drum(string name, double t, double vel) { if (Instruments.Drum.TryGetValue(name, out var fn)) fn(Target, t, vel); }
    }

    public sealed class Sequencer
    {
        public readonly Tune Tune;
        readonly CompiledTune cp;
        /// <summary>1 = normal, 1.12 = final lap; applied from the next step on</summary>
        public volatile float ScaleV = 1f;
        public bool Active = true;
        /// <summary>global step counter (the next step to schedule)</summary>
        public long Step;
        /// <summary>time in seconds of the next step</summary>
        public double Next;

        public Sequencer(Tune tune, double startSec)
        {
            Tune = tune; cp = tune.Compiled; Next = startSec;
        }

        public double Scale { get => ScaleV; set => ScaleV = (float)Dsp.Clamp(Dsp.IsFinite((float)value) ? value : 1.0, 0.5, 2.0); }

        public bool Due(double untilSec) => Active && Next < untilSec;

        /// <summary>schedule the next step and move on</summary>
        public void StepOnce(IStepSink sink)
        {
            double sd = Tune.StepSeconds / ScaleV;
            ScheduleStep(sink, Tune, cp, Step, Next, sd);
            Next += sd;
            Step++;
        }

        /// <summary>schedule every step that starts before untilSec (seconds on the synth timeline)</summary>
        public void Advance(IStepSink sink, double untilSec)
        {
            while (Due(untilSec)) StepOnce(sink);
        }

        static double Lv(char c) => c == 'x' ? 1.0 : c == 'X' ? 1.25 : c == 'g' ? 0.5 : 1.0;

        /// <summary>everything that happens on global step g at time t (sd = step duration in seconds)</summary>
        public static void ScheduleStep(IStepSink sink, Tune tune, CompiledTune cp, long g, double t, double sd)
        {
            int spb = tune.Spb;
            int barIdx = (int)((g / spb) % TuneCompiler.TuneBars), step = (int)(g % spb);
            Bar bar = cp.Bars[barIdx];
            int sec = bar.Section, barInSec = barIdx % 8;
            Bar next = cp.Bars[(barIdx + 1) % TuneCompiler.TuneBars];
            double T = t + ((step % 2 == 1) ? tune.Swing * sd : 0.0);

            // drums
            double dm = tune.MixDrums;
            Lane[] lanes = sec == 0 ? tune.DrumsA : tune.DrumsB;
            for (int i = 0; i < lanes.Length; i++)
            {
                char ch = lanes[i].Pattern[step];
                if (ch != '.') sink.Drum(lanes[i].Name, T, dm * Lv(ch));
            }
            if (barInSec == 7 && tune.Fill && step >= spb - 4) sink.Drum("snare", T, dm * (0.45 + 0.17 * (step - (spb - 4))));
            if (step == 0 && barInSec == 0 && tune.Crash) sink.Drum("crash", T, dm * 0.8);

            // bass
            string bs = sec == 0 ? tune.BassA : tune.BassB;
            if (tune.BassInst != null && bs != null)
            {
                char ch = bs[step];
                if (ch != '.')
                {
                    int n = bar.BassRoot;
                    if (ch == '5') n += 7; else if (ch == '8') n += 12; else if (ch == '3') n += bar.Quality[1];
                    else if (ch == 'b') n += 10; else if (ch == '2') n += 2; else if (ch == '~') n = next.BassRoot - 1;
                    sink.Inst(tune.BassInst, T, Dsp.MToF(n), sd * 1.8, tune.MixBass * (step % 4 == 0 ? 1.0 : 0.85));
                }
            }

            // chord comping
            string cs = sec == 0 ? tune.CompA : tune.CompB;
            if (tune.CompInst != null && cs != null)
            {
                char ch = cs[step];
                if (ch != '.') sink.Comp(tune.CompInst, T, bar.Voicing, sd * 2, tune.MixComp * Lv(ch));
            }

            // pad (one sustained chord per bar)
            if (step == 0 && (sec == 0 ? tune.PadA : tune.PadB)) sink.Comp("pad", T, bar.Voicing, sd * spb, tune.MixPad);

            // arpeggio
            string ar = sec == 0 ? tune.ArpA : tune.ArpB;
            if (tune.ArpInst != null && ar != null)
            {
                char ch = ar[step];
                if (ch != '.' && ch >= '0' && ch <= '9')
                {
                    int idx = ch - '0';
                    if (idx < bar.Ext.Length)
                        sink.Inst(tune.ArpInst, T, Dsp.MToF(bar.Ext[idx] + tune.ArpOct), sd * 1.5, tune.MixArp * (step % 4 == 0 ? 1.0 : 0.8));
                }
            }

            // lead
            LeadNote ev = bar.Lead[step];
            if (ev.Midi >= 0)
            {
                string name = sec == 0 ? tune.LeadInstA : tune.LeadInstB;
                sink.Inst(name, T, Dsp.MToF(ev.Midi), ev.Len * sd * 0.95, tune.MixLead * (step % 4 == 0 ? 1.0 : 0.88));
            }
        }
    }
}
