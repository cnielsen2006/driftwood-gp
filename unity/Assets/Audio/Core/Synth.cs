// Driftwood GP audio - voice pool + mono mixer for a set of chains. One Synth = one independent timeline measured in samples
// (a music track, or a single offline sfx render). Time arguments of Begin() are seconds on that timeline.
// Everything is preallocated; Begin()/Render() never allocate. Not thread safe: use one Synth per thread.
using System;

namespace DriftwoodGP.Audio
{
    public sealed class Synth
    {
        public readonly int SampleRate;
        readonly Chain[] pool;
        readonly Chain[] active;
        int nActive;
        readonly Chain sink;       // absorbs voices when the pool is exhausted (never rendered)
        uint seed;
        /// <summary>samples rendered so far</summary>
        public long Clock { get; private set; }
        public int Dropped { get; private set; }
        public int ActiveCount => nActive;
        public int PeakActive { get; private set; }

        public Synth(int sampleRate, int capacity = 128, uint seed = 12345u)
        {
            SampleRate = sampleRate;
            pool = new Chain[capacity];
            active = new Chain[capacity];
            for (int i = 0; i < capacity; i++) pool[i] = new Chain(sampleRate);
            sink = new Chain(sampleRate);
            this.seed = seed;
        }

        /// <summary>Start a new chain at tSec (seconds on this synth's timeline) that is rendered until endSec.</summary>
        public Chain Begin(double tSec, double endSec)
        {
            long start = (long)Math.Round(tSec * SampleRate);
            if (start < Clock) start = Clock;
            long end = (long)Math.Round(endSec * SampleRate);
            if (end <= start) end = start + 1;
            seed = seed * 1664525u + 1013904223u;
            Chain c = null;
            if (nActive < pool.Length)
            {
                // find a free pool entry (linear scan over a small pool; Begin is not per-sample)
                for (int i = 0; i < pool.Length; i++) if (!pool[i].Active) { c = pool[i]; break; }
            }
            if (c == null) { Dropped++; c = sink; c.Reset(start, end, seed); c.Active = false; return c; }
            c.Reset(start, end, seed);
            active[nActive++] = c;
            if (nActive > PeakActive) PeakActive = nActive;
            return c;
        }

        /// <summary>Accumulate (+=) count samples of the mixed chains into dst[off..]; advances the clock.</summary>
        public void Render(float[] dst, int off, int count)
        {
            long blockStart = Clock;
            for (int i = 0; i < nActive; i++)
            {
                if (!active[i].Render(dst, off, count, blockStart))
                {
                    active[i] = active[--nActive];
                    active[nActive] = null;
                    i--;
                }
            }
            Clock += count;
        }

        public bool Idle => nActive == 0;

        Rng rand = new Rng(0xC0FFEEu);
        /// <summary>deterministic uniform [0,1) for recipes that used Math.random() on the web (splash droplets)</summary>
        public float Rand01() => rand.Next01();

        public void Clear()
        {
            for (int i = 0; i < nActive; i++) { active[i].Active = false; active[i] = null; }
            nActive = 0;
        }
    }
}
