// EditMode tests of the public facade (GameAudio): safe before Init, safe with unknown names (warn once), never throws, and the
// music / pause / stop semantics of the contract, exercised through the headless mixer (no GameObjects needed).
using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Audio.Tests
{
    public class FacadeTests
    {
        const int SR = 48000;

        static void Pump(AudioEngine e, double seconds, out float peak)
        {
            var L = new float[1024]; var R = new float[1024];
            peak = 0;
            int blocks = (int)(seconds * SR / 1024);
            for (int i = 0; i < blocks; i++)
            {
                e.Render(L, R, 0, 1024);
                for (int j = 0; j < 1024; j++) peak = Math.Max(peak, Math.Max(Math.Abs(L[j]), Math.Abs(R[j])));
            }
        }

        static void Pump(AudioEngine e, double seconds) { Pump(e, seconds, out _); }

        [Test]
        public void EverythingIsSafeBeforeInit()
        {
            var a = new GameAudio();
            Assert.IsNotNull(GameAudio.Instance);
            Assert.DoesNotThrow(() =>
            {
                a.SetVolumes(0.5f, 0.5f, 0.5f); a.SetVolumes(float.NaN, -3f, 99f);
                a.PlayMusic("menu"); a.PlayMusic(null); a.StopMusic(); a.StopMusic(float.NaN);
                a.SetMusicTempoScale(1.12f); a.SetMusicTempoScale(float.PositiveInfinity);
                a.Sfx("coin"); a.Sfx("coin", 3f, 9f, -5f); a.Sfx(null);
                var e = a.CreateEngine(); e.Update(0.5f, 0.5f); e.Update(float.NaN, float.NaN, float.NaN, float.NaN); e.Stop(); e.Update(1, 1); e.Stop();
                var l = a.CreateLoop("skid"); l.Update(1f); l.Update(1f, 0.5f, 2f); l.Stop(); l.Stop();
                a.SetPaused(true); a.SetPaused(false); a.StopAll();
                a.Init();    // outside play mode this must not create GameObjects or throw
                a.Init();
            });
            AudioDebugState d = a.DebugState();
            Assert.IsNotNull(d);
            Assert.AreEqual("none", d.ContextState);
            Assert.IsFalse(d.Initialized);
            Assert.AreEqual(0, d.ActiveVoices);
            Assert.IsNull(GameObject.Find("DriftwoodGP.Audio"), "Init must not create a host in edit mode");
        }

        [Test]
        public void UnknownNamesWarnOnceAndNeverThrow()
        {
            int warnings = 0;
            Application.LogCallback cb = (msg, stack, type) => { if (type == LogType.Warning && msg.StartsWith("[audio]")) warnings++; };
            Application.logMessageReceived += cb;
            try
            {
                var a = new GameAudio();
                a.InitHeadless(SR);
                Assert.DoesNotThrow(() =>
                {
                    for (int i = 0; i < 3; i++) { a.PlayMusic("nope"); a.Sfx("nope"); a.CreateLoop("nope").Update(1f); a.CreateLoop("nope").Stop(); a.Sfx(""); }
                });
                // "music id nope", "sfx nope", "loop nope", "sfx <empty>" - once each
                Assert.AreEqual(4, warnings, "each unknown name warns exactly once");
                Assert.IsNull(a.DebugState().Music);
                // the facade list of ids matches the contract, and every music id is playable
                foreach (string id in GameAudio.MusicIds) { a.PlayMusic(id); Assert.AreEqual(id, a.DebugState().Music); }
            }
            finally { Application.logMessageReceived -= cb; }
        }

        [Test]
        public void MusicPlaysCrossfadesAndSameIdIsANoOp()
        {
            var a = new GameAudio();
            a.InitHeadless(SR);
            AudioEngine e = a.Engine;
            a.SetVolumes(0.8f, 0.6f, 0.9f);
            a.PlayMusic("menu"); a.PlayMusic("menu"); a.PlayMusic("menu");
            Pump(e, 2.0, out float peak);
            Assert.Greater(peak, 0.05f, "music is audible");
            Assert.AreEqual(1, e.MusicStarts, "same id is a no-op");
            Assert.AreEqual(1, e.ActiveMusicTracks);
            Assert.AreEqual("menu", a.DebugState().Music);

            a.SetMusicTempoScale(1.12f);
            Assert.AreEqual(1.12f, a.DebugState().TempoScale, 1e-6);
            a.PlayMusic("menu");
            Assert.AreEqual(1.12f, a.DebugState().TempoScale, 1e-6, "same id keeps the tempo");

            a.PlayMusic("race_beach");
            Assert.AreEqual(1f, a.DebugState().TempoScale, 1e-6, "tempo resets when another tune starts");
            Pump(e, 0.5);
            Assert.AreEqual(2, e.MusicStarts);
            Assert.AreEqual(2, e.ActiveMusicTracks, "old and new tune overlap during the crossfade");
            Pump(e, 3.5);
            Assert.AreEqual(1, e.ActiveMusicTracks, "the faded track is released");
            Assert.AreEqual("race_beach", e.CurrentMusic);

            a.StopMusic(0.2f);
            Pump(e, 0.5);
            Assert.IsNull(a.DebugState().Music);
            Pump(e, 2.0);
            Assert.AreEqual(0, e.ActiveMusicTracks);
            // after the fade the output decays to (almost) nothing: the reverb tail rings out
            Pump(e, 3.0, out float tail);
            Assert.Less(tail, 0.001f);
        }

        [Test]
        public void StopAllStopsEnginesAndLoopsButNotTheMusic()
        {
            var a = new GameAudio();
            a.InitHeadless(SR);
            AudioEngine e = a.Engine;
            a.PlayMusic("results");
            var engines = new List<EngineHandle>();
            for (int i = 0; i < 8; i++) engines.Add(a.CreateEngine());
            var loops = new List<LoopHandle>();
            foreach (string n in GameAudio.LoopNames) loops.Add(a.CreateLoop(n));
            for (int f = 0; f < 30; f++)
            {
                for (int i = 0; i < engines.Count; i++) engines[i].Update(0.1f * i, 0.5f, 1f, (i - 4) / 4f);
                foreach (var l in loops) l.Update(1f, 0f, 1f);
                Pump(e, 0.02);
            }
            Assert.AreEqual(8, a.DebugState().Engines);
            Assert.AreEqual(4, a.DebugState().Loops);
            a.StopAll();
            Pump(e, 0.6);
            Assert.AreEqual(0, a.DebugState().Engines);
            Assert.AreEqual(0, a.DebugState().Loops);
            Assert.AreEqual("results", a.DebugState().Music, "StopAll leaves the music playing");
            Assert.DoesNotThrow(() => { foreach (var h in engines) { h.Update(1, 1); h.Stop(); } foreach (var l in loops) { l.Update(1f); l.Stop(); } });
            // slots are reusable afterwards
            var again = a.CreateEngine(); again.Update(0.5f, 0.5f);
            Pump(e, 0.1);
            Assert.AreEqual(1, a.DebugState().Engines);
            again.Stop();
        }

        [Test]
        public void UpToSixteenEnginesAndTheirHandlesStopCleanly()
        {
            var a = new GameAudio();
            a.InitHeadless(SR);
            var hs = new List<EngineHandle>();
            for (int i = 0; i < 20; i++) hs.Add(a.CreateEngine());
            for (int f = 0; f < 10; f++) { foreach (var h in hs) h.Update(0.5f, 0.5f); Pump(a.Engine, 0.016); }
            Assert.AreEqual(AudioEngine.MaxEngines, a.DebugState().Engines, "extra engines beyond the pool are inert handles");
            foreach (var h in hs) h.Stop();
            Pump(a.Engine, 0.5);
            Assert.AreEqual(0, a.DebugState().Engines);
        }

        [Test]
        public void PauseSilencesEverythingAndResumesWhereItLeftOff()
        {
            var a = new GameAudio();
            a.InitHeadless(SR);
            AudioEngine e = a.Engine;
            a.PlayMusic("race_jungle");
            var eng = a.CreateEngine(); eng.Update(0.6f, 1f);
            Pump(e, 2.0, out float before);
            Assert.Greater(before, 0.05f);
            a.SetPaused(true);
            Pump(e, 0.2);                       // anything already queued in the master compressor's lookahead is gone
            Pump(e, 1.0, out float paused);
            Assert.AreEqual(0f, paused, 1e-6f, "paused output is silent");
            a.SetPaused(false);
            Pump(e, 1.5, out float after);
            Assert.Greater(after, 0.05f, "resumes");
            Assert.AreEqual("race_jungle", a.DebugState().Music);
        }

        [Test]
        public void VolumesScaleTheBusesAndMasterZeroIsSilent()
        {
            var a = new GameAudio();
            a.InitHeadless(SR);
            a.SetVolumes(1f, 1f, 1f);
            a.PlayMusic("menu");
            Pump(a.Engine, 3.0);
            a.SetVolumes(0f, 0f, 0f);
            Pump(a.Engine, 1.0);                // 40 ms smoothing + the reverb tail of the last block
            Pump(a.Engine, 0.5, out float peak);
            Assert.Less(peak, 1e-4f);
            a.SetVolumes(0.8f, 0.0f, 0.9f);     // music bus 0 keeps music silent while sfx-bus voices still sound
            var eng = a.CreateEngine(); eng.Update(0.5f, 0.5f);
            Pump(a.Engine, 0.5, out float eng1);
            Assert.Greater(eng1, 0.01f);
        }
    }
}
