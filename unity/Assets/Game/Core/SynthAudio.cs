// SynthAudio: the game-side IGameAudio over the DriftwoodGP.Audio assembly (procedural music / sfx / engine synth, port of src/core/audio.js).
//
// Naming: the game facade `DriftwoodGP.GameAudio` (static, `GameAudio.Sfx(...)`; used by Race, RaceView, Game, the menus) keeps its name; the synth's own facade is
// `DriftwoodGP.Audio.GameAudio` (singleton `Instance`) and is only touched here. Registered automatically at startup (RuntimeInitializeOnLoadMethod), so
// players and PlayMode tests use the real synth while EditMode tests (no scene load) keep the silent implementation.
// Every call is safe before Init and never throws (the synth guarantees it); `-mute` on the command line silences everything.
using UnityEngine;

namespace DriftwoodGP
{
    public sealed class SynthAudio : IGameAudio
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() { GameAudio.Current = new SynthAudio(); }

        sealed class Engine : IEngineVoice
        {
            readonly Audio.EngineHandle h;
            public Engine(Audio.EngineHandle h) { this.h = h; }
            public void Update(float rpm, float load, float volume, float pan) { h.Update(rpm, load, volume, pan); }
            public void Stop() { h.Stop(); }
        }

        sealed class Loop : ILoopVoice
        {
            readonly Audio.LoopHandle h;
            public Loop(Audio.LoopHandle h) { this.h = h; }
            public void Update(float volume, float pan, float rate) { h.Update(volume, pan, rate); }
            public void Stop() { h.Stop(); }
        }

        static Audio.GameAudio A { get { return Audio.GameAudio.Instance; } }

        public void Init() { A.Init(); }
        public void SetVolumes(float master, float music, float sfx) { A.SetVolumes(master, music, sfx); }
        public void PlayMusic(string id) { A.PlayMusic(id); }
        public void StopMusic(float fadeSeconds) { A.StopMusic(fadeSeconds); }
        public void Sfx(string name, float volume, float pan, float rate) { A.Sfx(name, volume, pan, rate); }
        public IEngineVoice CreateEngine() { return new Engine(A.CreateEngine()); }
        public ILoopVoice CreateLoop(string name) { return new Loop(A.CreateLoop(name)); }
        public void SetPaused(bool paused) { A.SetPaused(paused); }
        public void StopAll() { A.StopAll(); }
        public void SetMusicTempoScale(float scale) { A.SetMusicTempoScale(scale); }
    }
}
