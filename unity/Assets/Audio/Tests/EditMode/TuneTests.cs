// EditMode tests of the music data and the step sequencer: the C# note stream must be identical to what the web sequencer plays,
// step timing must be sample exact, and tempo scale must change the duration as expected.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Audio.Tests
{
    public class TuneTests
    {
        sealed class Ev
        {
            public long G; public double T; public char Kind; public string Name; public string Notes; public double A, B, C;
        }

        sealed class RecordSink : IStepSink
        {
            public long G;
            public readonly List<Ev> Events = new List<Ev>();
            public void Inst(string name, double t, double f, double d, double v) { Events.Add(new Ev { G = G, T = t, Kind = 'I', Name = name, A = f, B = d, C = v }); }
            public void Comp(string name, double t, int[] notes, double d, double v) { Events.Add(new Ev { G = G, T = t, Kind = 'C', Name = name, Notes = string.Join(",", notes), B = d, C = v }); }
            public void Drum(string name, double t, double v) { Events.Add(new Ev { G = G, T = t, Kind = 'D', Name = name, C = v }); }
        }

        static double P(string s) => double.Parse(s, CultureInfo.InvariantCulture);

        static Dictionary<string, List<Ev>> LoadWebEvents()
        {
            string path = Path.Combine(Application.dataPath, "Audio/Tests/Reference/tune_events.txt");
            var res = new Dictionary<string, List<Ev>>();
            List<Ev> cur = null;
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.Length == 0) continue;
                if (line[0] == '#') { string id = line.Substring(2).Split(' ')[0]; cur = new List<Ev>(); res[id] = cur; continue; }
                string[] t = line.Split(' ');
                var e = new Ev { G = long.Parse(t[0]), T = P(t[1]), Kind = t[2][0], Name = t[3] };
                if (e.Kind == 'I') { e.A = P(t[4]); e.B = P(t[5]); e.C = P(t[6]); }
                else if (e.Kind == 'C') { e.Notes = t[4]; e.B = P(t[5]); e.C = P(t[6]); }
                else e.C = P(t[4]);
                cur.Add(e);
            }
            return res;
        }

        static void Near(double expected, double actual, string what)
        {
            Assert.AreEqual(expected, actual, Math.Abs(expected) * 2e-8 + 2e-9, what);
        }

        [Test]
        public void AllTunesAreValidAndMatchTheContractIds()
        {
            Assert.AreEqual(GameAudio.MusicIds.Length, TuneData.All.Length);
            for (int i = 0; i < TuneData.All.Length; i++)
            {
                Tune t = TuneData.All[i];
                Assert.AreEqual(GameAudio.MusicIds[i], t.Id);
                var errs = t.Validate();
                Assert.IsEmpty(errs, t.Id + ": " + string.Join("; ", errs));
                Assert.AreEqual(16, t.Compiled.Bars.Length);
                Assert.That(t.Spb, Is.EqualTo(16).Or.EqualTo(12));
                // every bar has a lead melody that fills the bar exactly (validated) and at least some notes
                int notes = 0; foreach (Bar b in t.Compiled.Bars) foreach (LeadNote n in b.Lead) if (n.Midi >= 0) notes++;
                Assert.Greater(notes, 30, t.Id);
            }
            Assert.AreEqual(8, GameAudio.MusicIds.Length);
            Assert.AreEqual(39, GameAudio.SfxNames.Length);
            Assert.AreEqual(4, GameAudio.LoopNames.Length);
            foreach (string n in GameAudio.SfxNames) { Assert.IsTrue(SfxRecipes.Table.ContainsKey(n), n); Assert.IsTrue(SfxRecipes.Trim.ContainsKey(n), n); }
        }

        [Test]
        public void NoteStreamMatchesTheWebSequencerNoteForNote()
        {
            var web = LoadWebEvents();
            int total = 0;
            foreach (Tune tune in TuneData.All)
            {
                Assert.IsTrue(web.ContainsKey(tune.Id), tune.Id);
                var sink = new RecordSink();
                double sd = tune.StepSeconds;
                long steps = 16L * tune.Spb;
                for (long g = 0; g < steps; g++) { sink.G = g; Sequencer.ScheduleStep(sink, tune, tune.Compiled, g, g * sd, sd); }
                List<Ev> exp = web[tune.Id];
                Assert.AreEqual(exp.Count, sink.Events.Count, tune.Id + " event count");
                for (int i = 0; i < exp.Count; i++)
                {
                    Ev e = exp[i], a = sink.Events[i];
                    string at = tune.Id + " event " + i + " (step " + e.G + ")";
                    Assert.AreEqual(e.G, a.G, at);
                    Assert.AreEqual(e.Kind, a.Kind, at);
                    Assert.AreEqual(e.Name, a.Name, at);
                    Near(e.T, a.T, at + " time");
                    Near(e.C, a.C, at + " velocity");
                    if (e.Kind == 'I') { Near(e.A, a.A, at + " freq"); Near(e.B, a.B, at + " dur"); }
                    if (e.Kind == 'C') { Assert.AreEqual(e.Notes, a.Notes, at + " notes"); Near(e.B, a.B, at + " dur"); }
                }
                total += exp.Count;
            }
            Assert.Greater(total, 5000);
        }

        [Test]
        public void StepTimingIsSampleExact()
        {
            foreach (int sr in new[] { 22050, 44100, 48000 })
                foreach (Tune tune in TuneData.All)
                {
                    var synth = new Synth(sr, 8);
                    var starts = new List<long>(); var times = new List<double>(); var gs = new List<long>();
                    var sink = new ProbeSink(synth, starts, times, gs);
                    var seq = new Sequencer(tune, 0.06);
                    long steps = 16L * tune.Spb;
                    double sd = tune.StepSeconds;
                    for (long g = 0; g < steps; g++) { sink.G = seq.Step; seq.StepOnce(sink); }
                    Assert.AreEqual(steps, seq.Step);
                    Assert.AreEqual(0.06 + steps * sd, seq.Next, 1e-9, tune.Id + " end time");
                    for (int i = 0; i < starts.Count; i++)
                    {
                        long g = gs[i];
                        double ideal = 0.06 + g * sd + ((g % tune.Spb) % 2 == 1 ? tune.Swing * sd : 0.0);
                        Assert.AreEqual(ideal, times[i], 1e-9, tune.Id + " step " + g + " time");                      // no accumulated drift over 16 bars
                        Assert.AreEqual(Math.Round(ideal * sr), starts[i], 1.0, tune.Id + " step " + g + " start sample at " + sr);   // sample exact
                    }
                    Assert.AreEqual(Math.Round(0.06 * sr), starts[0], 0.5, "first event is 60 ms in, like the web sequencer");
                }
        }

        sealed class ProbeSink : IStepSink
        {
            readonly Synth s; readonly List<long> starts, gs; readonly List<double> times;
            public long G;
            public ProbeSink(Synth s, List<long> starts, List<double> times, List<long> gs) { this.s = s; this.starts = starts; this.times = times; this.gs = gs; }
            void Probe(double t) { Chain c = s.Begin(t, t + 0.001); starts.Add(c.StartSample); times.Add(t); gs.Add(G); s.Clear(); }
            public void Inst(string name, double t, double f, double d, double v) => Probe(t);
            public void Comp(string name, double t, int[] n, double d, double v) => Probe(t);
            public void Drum(string name, double t, double v) => Probe(t);
        }

        [Test]
        public void TempoScaleChangesTheDurationAsExpected()
        {
            foreach (Tune tune in TuneData.All)
            {
                double baseDur = 0;
                foreach (double scale in new[] { 1.0, 1.12, 1.5, 0.8 })
                {
                    var seq = new Sequencer(tune, 0.0) { Scale = scale };
                    var sink = new RecordSink();
                    long steps = 16L * tune.Spb;
                    for (long g = 0; g < steps; g++) seq.StepOnce(sink);
                    if (scale == 1.0) baseDur = seq.Next;
                    Assert.AreEqual(baseDur / scale, seq.Next, baseDur * 1e-6, tune.Id + " scale " + scale);
                }
                Assert.AreEqual(16 * tune.Spb * tune.StepSeconds, baseDur, 1e-9);
            }
            // out-of-range and bad values are clamped like the web version (0.5 .. 2, NaN -> 1)
            var s = new Sequencer(TuneData.All[0], 0) { Scale = 7 }; Assert.AreEqual(2.0, s.Scale, 1e-6);
            s.Scale = 0.1; Assert.AreEqual(0.5, s.Scale, 1e-6);
            s.Scale = double.NaN; Assert.AreEqual(1.0, s.Scale, 1e-6);
        }

        [Test]
        public void RenderedTuneLengthTracksBarsAndTempo()
        {
            Tune t = TuneData.All[0];
            double sec1, sec2;
            float[] a = OfflineRender.TuneMono(t, 22050, 4, 1.0, out sec1);
            float[] b = OfflineRender.TuneMono(t, 22050, 4, 1.25, out sec2);
            Assert.AreEqual(4 * 16 * t.StepSeconds, sec1, 1e-9);
            Assert.AreEqual(sec1 / 1.25, sec2, 1e-9);
            // the last audible sample of the faster render comes earlier
            Assert.Less(LastAudible(b, 22050), LastAudible(a, 22050) - 0.5);
        }

        static double LastAudible(float[] x, int sr)
        {
            for (int i = x.Length - 1; i >= 0; i--) if (Math.Abs(x[i]) > 0.002f) return i / (double)sr;
            return 0;
        }
    }
}
