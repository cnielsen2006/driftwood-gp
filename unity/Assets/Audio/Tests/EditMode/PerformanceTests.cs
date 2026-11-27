// EditMode performance / allocation checks of the real-time mixer (the code that runs inside OnAudioFilterRead).
// Numbers are for the editor's Mono runtime on the build machine; IL2CPP builds are normally faster, phones are several times slower.
using System;
using System.Diagnostics;
using NUnit.Framework;

namespace DriftwoodGP.Audio.Tests
{
    public class PerformanceTests
    {
        const int SR = 48000, Block = 1024;

        [Test]
        public void RealTimeMixerWithMusicEightEnginesAndLoopsIsCheapAndAllocationFree()
        {
            var e = new AudioEngine(SR, ownMasterChain: true);
            e.SetVolumes(0.8f, 0.6f, 0.9f);
            e.PlayMusic(TuneData.All[3]);                      // race_volcano: the busiest tune (drums + growl bass + stabs + pad + brass)
            var engines = new EngineVoice[8];
            for (int i = 0; i < engines.Length; i++) { engines[i] = e.AcquireEngine(); Assert.IsNotNull(engines[i]); }
            var loops = new LoopVoice[4];
            for (int k = 0; k < 4; k++) { loops[k] = e.AcquireLoop((LoopKind)k); Assert.IsNotNull(loops[k]); }
            var L = new float[Block]; var R = new float[Block];

            Action<int> block = n =>
            {
                for (int i = 0; i < engines.Length; i++) engines[i].SetParams(0.3f + 0.6f * (float)Math.Abs(Math.Sin(n * 0.01 + i)), 0.7f, 1f, (i - 4) / 4f);
                for (int k = 0; k < 4; k++) loops[k].SetParams(0.8f, 0f, 1f + 0.2f * (float)Math.Sin(n * 0.02));
                e.Render(L, R, 0, Block);
            };

            for (int n = 0; n < 150; n++) block(n);            // warm-up (JIT, pools, first notes)
            long allocated = 0;
            double worst = 0, total = 0;
            int blocks = 20 * SR / Block;
            var sw = new Stopwatch();
            for (int n = 0; n < blocks; n++)
            {
                for (int i = 0; i < engines.Length; i++) engines[i].SetParams(0.3f + 0.6f * (float)Math.Abs(Math.Sin(n * 0.01 + i)), 0.7f, 1f, (i - 4) / 4f);
                long a0 = GC.GetAllocatedBytesForCurrentThread();
                sw.Restart();
                e.Render(L, R, 0, Block);
                sw.Stop();
                allocated += GC.GetAllocatedBytesForCurrentThread() - a0;
                double ms = sw.Elapsed.TotalMilliseconds;
                total += ms; if (ms > worst) worst = ms;
            }
            double audioSeconds = blocks * Block / (double)SR;
            double cpu = total / 1000.0 / audioSeconds * 100.0;
            double budget = Block * 1000.0 / SR;
            UnityEngine.Debug.Log("[perf] music(volcano)+8 engines+4 loops+reverb+master chain: " + audioSeconds.ToString("F1") + " s of audio in " + total.ToString("F0") + " ms = "
                + cpu.ToString("F2") + " % of one core (" + (100.0 / cpu).ToString("F0") + "x realtime), mean " + (total / blocks).ToString("F3") + " ms and worst "
                + worst.ToString("F2") + " ms per " + budget.ToString("F1") + " ms block; peak music voices " + e.PeakMusicVoices + ", dropped " + e.MusicDropped
                + "; allocated while rendering: " + allocated + " bytes");
            Assert.AreEqual(0, allocated, "Render must not allocate (no GC on the audio thread)");
            Assert.AreEqual(0, e.MusicDropped, "no music voice dropped");
            Assert.Less(cpu, 15.0, "mixer costs less than 15 % of one core even in the editor's Mono runtime");
            Assert.Less(worst, budget * 0.8, "worst-case block must fit comfortably inside the DSP buffer period");
        }

        [Test]
        public void EightEnginesAloneAreCheap()
        {
            var e = new AudioEngine(SR, ownMasterChain: false);
            var engines = new EngineVoice[8];
            for (int i = 0; i < engines.Length; i++) { engines[i] = e.AcquireEngine(); engines[i].SetParams(0.2f + 0.1f * i, 0.8f, 1f, (i - 4) / 4f); }
            var L = new float[Block]; var R = new float[Block];
            for (int n = 0; n < 100; n++) e.Render(L, R, 0, Block);
            int blocks = 20 * SR / Block;
            var sw = Stopwatch.StartNew();
            for (int n = 0; n < blocks; n++) e.Render(L, R, 0, Block);
            sw.Stop();
            double audioSeconds = blocks * Block / (double)SR;
            double cpu = sw.Elapsed.TotalSeconds / audioSeconds * 100.0;
            UnityEngine.Debug.Log("[perf] 8 engines alone: " + cpu.ToString("F2") + " % of one core (" + (cpu / 8).ToString("F2") + " % per engine)");
            Assert.Less(cpu, 8.0);
        }

        [Test]
        public void StartingAndCrossfadingTunesDoesNotAllocateOnTheAudioThread()
        {
            var e = new AudioEngine(SR, ownMasterChain: true);
            var L = new float[Block]; var R = new float[Block];
            for (int i = 0; i < 100; i++) e.Render(L, R, 0, Block);
            long allocated = 0;
            foreach (Tune t in TuneData.All)
            {
                e.PlayMusic(t);                                 // allocates the Sequencer here, on the caller (main) thread
                for (int i = 0; i < 100; i++)
                {
                    long a0 = GC.GetAllocatedBytesForCurrentThread();
                    e.Render(L, R, 0, Block);
                    allocated += GC.GetAllocatedBytesForCurrentThread() - a0;
                }
            }
            Assert.AreEqual(0, allocated);
            Assert.AreEqual(8, e.MusicStarts);
        }
    }
}
