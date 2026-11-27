// Driftwood GP audio - tune data model + compiler (port of the compile()/parse helpers in src/core/audio/music.js).
// Every tune is 16 bars: an 8-bar A section then an 8-bar B section, looping.
// spb = steps per bar (16 = sixteenth grid in 4/4, 12 = sixteenth grid in 6/8). bpm counts quarter notes.
using System;
using System.Collections.Generic;

namespace DriftwoodGP.Audio
{
    public readonly struct Lane
    {
        public readonly string Name, Pattern;
        public Lane(string name, string pattern) { Name = name; Pattern = pattern; }
    }

    public sealed class Tune
    {
        public string Id;
        public int Bpm, Spb;
        public double Swing, Vol;
        public string ProgA, ProgB;
        public string[] LeadA, LeadB;           // 4 phrases per section, each "bar | bar"
        public string LeadInstA, LeadInstB;
        public string CompInst, CompA, CompB;
        public string BassInst, BassA, BassB;
        public bool PadA, PadB;
        public string ArpInst, ArpA, ArpB;
        public int ArpOct;
        public Lane[] DrumsA, DrumsB;
        public double MixDrums, MixBass, MixComp, MixPad, MixArp, MixLead;
        public bool Fill = true, Crash = true;

        public double StepSeconds => 60.0 / (Bpm * 4.0);

        CompiledTune compiled;
        public CompiledTune Compiled
        {
            get
            {
                var c = compiled;
                if (c == null) { c = TuneCompiler.Compile(this); compiled = c; }
                return c;
            }
        }

        /// <summary>empty = every bar/pattern has the right length and every instrument exists (port of validateTunes)</summary>
        public List<string> Validate()
        {
            var errs = new List<string>(Compiled.Errors);
            string[] insts = { LeadInstA, LeadInstB, BassInst, ArpInst };
            foreach (var n in insts) if (n != null && !Instruments.Inst.ContainsKey(n)) errs.Add(Id + ": unknown instrument " + n);
            if (CompInst != null && !Instruments.Comp.ContainsKey(CompInst)) errs.Add(Id + ": unknown comp " + CompInst);
            return errs;
        }
    }

    public struct LeadNote
    {
        public int Midi;     // -1 = none
        public int Len;
    }

    public sealed class Bar
    {
        public int Section;               // 0 = A, 1 = B
        public int ChordPc;
        public int[] Quality;             // semitone offsets of the chord
        public int[] Voicing;             // midi notes (root near 53)
        public int[] Ext;                 // voicing + octave copy
        public int BassRoot;
        public LeadNote[] Lead;
    }

    public sealed class CompiledTune
    {
        public Bar[] Bars;
        public List<string> Errors = new List<string>();
    }

    public static class TuneCompiler
    {
        public const int TuneBars = 16;
        static readonly Dictionary<char, int> Pc = new Dictionary<char, int> { { 'c', 0 }, { 'd', 2 }, { 'e', 4 }, { 'f', 5 }, { 'g', 7 }, { 'a', 9 }, { 'b', 11 } };
        static readonly Dictionary<string, int[]> Qual = new Dictionary<string, int[]>
        {
            { "", new[] { 0, 4, 7 } }, { "m", new[] { 0, 3, 7 } }, { "7", new[] { 0, 4, 7, 10 } }, { "m7", new[] { 0, 3, 7, 10 } },
            { "maj7", new[] { 0, 4, 7, 11 } }, { "sus", new[] { 0, 5, 7 } }, { "dim", new[] { 0, 3, 6 } }, { "5", new[] { 0, 7, 12 } },
        };

        public static int ParseNote(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 2 || !Pc.TryGetValue(s[0], out int pc)) return -999;
            int i = 1, acc = 0;
            if (s[i] == '#') { acc = 1; i++; } else if (s[i] == 'b') { acc = -1; i++; }
            if (i >= s.Length || !int.TryParse(s.Substring(i), System.Globalization.NumberStyles.AllowLeadingSign,
                    System.Globalization.CultureInfo.InvariantCulture, out int oct)) return -999;
            if (s.Length - i > 2) return -999;
            return 12 * (oct + 1) + pc + acc;
        }

        static bool ParseChord(string sym, out int pc, out int[] q)
        {
            pc = 0; q = null;
            if (string.IsNullOrEmpty(sym) || sym[0] < 'A' || sym[0] > 'G') return false;
            int i = 1, acc = 0;
            if (sym.Length > 1 && sym[1] == '#') { acc = 1; i = 2; } else if (sym.Length > 1 && sym[1] == 'b') { acc = -1; i = 2; }
            if (!Qual.TryGetValue(sym.Substring(i), out q)) return false;
            pc = (((Pc[char.ToLowerInvariant(sym[0])] + acc) % 12) + 12) % 12;
            return true;
        }

        static int Mod12(int x) => ((x % 12) + 12) % 12;

        public static CompiledTune Compile(Tune t)
        {
            var cp = new CompiledTune { Bars = new Bar[TuneBars] };
            int spb = t.Spb, bi = 0;
            for (int sec = 0; sec < 2; sec++)
            {
                string[] chords = (sec == 0 ? t.ProgA : t.ProgB).Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                string[] phrases = sec == 0 ? t.LeadA : t.LeadB;
                string name = sec == 0 ? "A" : "B";
                if (chords.Length != 8) cp.Errors.Add(t.Id + ": " + name + ": prog needs 8 chords");
                for (int i = 0; i < 8; i++)
                {
                    int pc; int[] q;
                    if (!ParseChord(i < chords.Length ? chords[i] : "C", out pc, out q)) ParseChord("C", out pc, out q);
                    int root = 53 + Mod12(pc - 53);
                    int bassRoot = 33 + Mod12(pc - 33);
                    var bar = new Bar { Section = sec, ChordPc = pc, Quality = q, BassRoot = bassRoot, Lead = new LeadNote[spb] };
                    bar.Voicing = new int[q.Length];
                    for (int k = 0; k < q.Length; k++) bar.Voicing[k] = root + q[k];
                    bar.Ext = new int[q.Length * 2];
                    for (int k = 0; k < q.Length; k++) { bar.Ext[k] = bar.Voicing[k]; bar.Ext[q.Length + k] = bar.Voicing[k] + 12; }
                    for (int k = 0; k < spb; k++) bar.Lead[k].Midi = -1;

                    string phrase = (i >> 1) < phrases.Length ? phrases[i >> 1] : "";
                    string[] parts = phrase.Split('|');
                    string barStr = (i & 1) < parts.Length ? parts[i & 1].Trim() : "";
                    int step = 0;
                    foreach (string tok in barStr.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int colon = tok.IndexOf(':');
                        string n = colon >= 0 ? tok.Substring(0, colon) : tok;
                        int len = 1;
                        if (colon >= 0) int.TryParse(tok.Substring(colon + 1), out len);
                        if (n != "r")
                        {
                            int midi = ParseNote(n);
                            if (midi == -999) cp.Errors.Add(t.Id + ": " + name + " bar " + (i + 1) + ": bad note \"" + tok + "\"");
                            else if (step < spb) { bar.Lead[step].Midi = midi; bar.Lead[step].Len = len; }
                        }
                        step += len;
                    }
                    if (step != spb) cp.Errors.Add(t.Id + ": " + name + " bar " + (i + 1) + ": melody has " + step + " steps, expected " + spb);
                    cp.Bars[bi++] = bar;
                }
            }
            CheckPattern(cp, t, "comp", t.CompA, t.CompB);
            CheckPattern(cp, t, "bass", t.BassA, t.BassB);
            CheckPattern(cp, t, "arp", t.ArpA, t.ArpB);
            foreach (var l in t.DrumsA) CheckDrum(cp, t, "A", l);
            foreach (var l in t.DrumsB) CheckDrum(cp, t, "B", l);
            return cp;
        }

        static void CheckPattern(CompiledTune cp, Tune t, string lane, string a, string b)
        {
            if (a != null && a.Length != t.Spb) cp.Errors.Add(t.Id + ": A " + lane + " pattern length " + a.Length + " != " + t.Spb);
            if (b != null && b.Length != t.Spb) cp.Errors.Add(t.Id + ": B " + lane + " pattern length " + b.Length + " != " + t.Spb);
        }

        static void CheckDrum(CompiledTune cp, Tune t, string sec, Lane l)
        {
            if (!Instruments.Drum.ContainsKey(l.Name)) cp.Errors.Add(t.Id + ": " + sec + " unknown drum lane " + l.Name);
            if (l.Pattern.Length != t.Spb) cp.Errors.Add(t.Id + ": " + sec + " drum " + l.Name + " length " + l.Pattern.Length + " != " + t.Spb);
        }
    }
}
