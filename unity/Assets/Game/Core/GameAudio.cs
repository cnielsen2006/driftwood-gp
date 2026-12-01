// Thin audio facade matching the web audio.js contract. GameAudio.Current is the real synth (SynthAudio, assembly DriftwoodGP.Audio) in players and
// PlayMode runs, and SilentAudio otherwise (EditMode tests, headless sims), so every call site in the game can call it unconditionally.
// (The synth's own facade is DriftwoodGP.Audio.GameAudio; only SynthAudio talks to it.)
//
// Contract (all calls are safe before Init and never throw):
//   Init()                         create audio (call from a user gesture on platforms that need one); idempotent
//   SetVolumes(master, music, sfx) each 0..1
//   PlayMusic(id)                  ids: menu, race_beach, race_jungle, race_volcano, race_night, race_ice, race_reef, results   (crossfades; same id = no-op)
//   StopMusic(fadeSeconds)
//   Sfx(name, volume, pan, rate)   one-shot; names in SfxNames (ui_move ... magnet)
//   CreateEngine() -> IEngineVoice { Update(rpm, load, volume, pan), Stop() }     rpm / load 0..1
//   CreateLoop(name) -> ILoopVoice { Update(volume, pan, rate), Stop() }          names: skid offroad boost_flame wind
//   SetPaused(bool)  StopAll()  SetMusicTempoScale(scale)
namespace DriftwoodGP
{
    public interface IEngineVoice { void Update(float rpm, float load, float volume, float pan); void Stop(); }
    public interface ILoopVoice { void Update(float volume, float pan, float rate); void Stop(); }

    public interface IGameAudio
    {
        void Init();
        void SetVolumes(float master, float music, float sfx);
        void PlayMusic(string id);
        void StopMusic(float fadeSeconds);
        void Sfx(string name, float volume, float pan, float rate);
        IEngineVoice CreateEngine();
        ILoopVoice CreateLoop(string name);
        void SetPaused(bool paused);
        void StopAll();
        void SetMusicTempoScale(float scale);
    }

    public sealed class SilentAudio : IGameAudio
    {
        sealed class NullEngine : IEngineVoice { public void Update(float rpm, float load, float volume, float pan) { } public void Stop() { } }
        sealed class NullLoop : ILoopVoice { public void Update(float volume, float pan, float rate) { } public void Stop() { } }
        public void Init() { }
        public void SetVolumes(float master, float music, float sfx) { }
        public void PlayMusic(string id) { }
        public void StopMusic(float fadeSeconds) { }
        public void Sfx(string name, float volume, float pan, float rate) { }
        public IEngineVoice CreateEngine() { return new NullEngine(); }
        public ILoopVoice CreateLoop(string name) { return new NullLoop(); }
        public void SetPaused(bool paused) { }
        public void StopAll() { }
        public void SetMusicTempoScale(float scale) { }
    }

    public static class GameAudio
    {
        public static readonly string[] MusicIds = { "menu", "race_beach", "race_jungle", "race_volcano", "race_night", "race_ice", "race_reef", "results" };
        public static readonly string[] SfxNames =
        {
            "ui_move", "ui_select", "ui_back", "ui_buy", "ui_error",
            "count_beep", "count_go", "lap", "final_lap", "finish", "position_up", "position_down",
            "coin", "item_box", "item_roll", "item_ready",
            "boost", "mini_turbo", "boost_pad", "jump", "land",
            "bump", "wall_hit", "spinout", "splash",
            "fire_shot", "explosion", "zap", "shield_up", "shield_pop", "drop_trap", "squish", "horn", "whoosh", "bird", "wave", "ink", "ghost", "magnet",
        };
        public static readonly string[] LoopNames = { "skid", "offroad", "boost_flame", "wind" };

        public static IGameAudio Current = new SilentAudio();

        public static void Init() { Current.Init(); }
        public static void SetVolumes(float master, float music, float sfx) { Current.SetVolumes(master, music, sfx); }
        public static void PlayMusic(string id) { Current.PlayMusic(id); }
        public static void StopMusic(float fade = 0.8f) { Current.StopMusic(fade); }
        /// <summary>While above zero, Sfx calls are dropped (the Track Designer's headless validation races must not blip through the speakers).</summary>
        public static int Suppress;
        public static void Sfx(string name, float volume = 1f, float pan = 0f, float rate = 1f) { if (Suppress > 0) return; Current.Sfx(name, volume, pan, rate); }
        public static IEngineVoice CreateEngine() { return Current.CreateEngine(); }
        public static ILoopVoice CreateLoop(string name) { return Current.CreateLoop(name); }
        public static void SetPaused(bool paused) { Current.SetPaused(paused); }
        public static void StopAll() { Current.StopAll(); }
        public static void SetMusicTempoScale(float scale) { Current.SetMusicTempoScale(scale); }
    }
}
