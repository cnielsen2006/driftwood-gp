// Graphics quality: presets + the automatic fallback (port of src/core/quality.js).
//
//   settings.quality = "auto" | "high" | "medium" | "low"      (Save.Settings.quality; default "auto")
//   settings.autoLevel                                         the level "auto" currently uses (starts "high", only ever lowered; remembered between sessions)
//   settings.shadows / settings.resScale                       user caps on top of the preset (shadows off stays off, 50 % stays 50 %)
//
// A preset scales everything that costs frame time: shadow map (on/size), render resolution, particle emission density.
// AutoQuality watches the real frame rate during a race: if it stays under `fps` for `seconds` consecutive seconds the level drops one
// step (high -> medium -> low) and the monitor goes quiet for a few seconds so the new level can settle. It never raises the level
// during a session (no flapping). Pause / hidden windows / load hitches (frames over 0.5 s) never count.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DriftwoodGP
{
    public struct QualityPreset { public bool shadows; public int shadowSize; public float res, particles; }
    // (the enhanced look - surface detail, post-processing, ambient occlusion - follows the level too: see Quality.State / Gfx.cs)

    public static class Quality
    {
        public static readonly string[] Levels = { "high", "medium", "low" };
        public static string LevelName(string l) { switch (l) { case "auto": return "Auto"; case "high": return "High"; case "medium": return "Medium"; case "low": return "Low"; default: return l; } }
        public static QualityPreset Preset(string level)
        {
            switch (level)
            {
                case "medium": return new QualityPreset { shadows = true, shadowSize = 1024, res = 0.75f, particles = 0.6f };
                case "low": return new QualityPreset { shadows = false, shadowSize = 1024, res = 0.6f, particles = 0.3f };
                default: return new QualityPreset { shadows = true, shadowSize = 4096, res = 1f, particles = 1f };
            }
        }

        /// <summary>The level actually in force for a settings object.</summary>
        public static string LevelOf(SaveSettings s)
        {
            if (Array.IndexOf(Levels, s.quality) >= 0) return s.quality;
            if (Array.IndexOf(Levels, s.autoLevel) >= 0) return s.autoLevel;
            return "high";
        }

        /// <summary>What the settings resolve to right now: level, shadows, shadow size, particle density, render scale.</summary>
        public struct State
        {
            public string level; public bool auto, shadows; public int shadowSize; public float particles, renderScale, propDensity;
            /// <summary>Enhanced look (Gfx.cs): post = bloom + tone mapping + grading, ssao = ambient occlusion (desktop renderer only), detail = surface grain / gloss amount (0 = flat colours).</summary>
            public bool post, ssao; public float detail;
        }
        /// <summary>Default render-scale cap on phones: at most 85 % of native, and never more than ~1920 px on the long side (a 2400x1080 panel renders 1920x864, a 1280x720 one 1088x612);
        /// small screens (long side up to 1600 px) render at native. The HUD (UI Toolkit) always draws at native resolution. screenLongSide 0 = unknown.</summary>
        public static float MobileScaleCap(int screenLongSide)
        {
            if (screenLongSide <= 0) return 0.85f;
            if (screenLongSide <= 1600) return 1f;
            return Mathf.Min(0.85f, 1920f / screenLongSide);
        }

        /// <summary>The mobile quality tier is in force: on phones, or when an editor / desktop run forces it with -mobileTier (measuring the phone settings without a phone).</summary>
        public static bool Mobile { get { return Application.isMobilePlatform || LaunchOptions.Current.mobileTier; } }

        public static State Resolve(SaveSettings s, bool mobile, int screenLongSide = 0)
        {
            string level = LevelOf(s); var p = Preset(level);
            float cap = mobile ? MobileScaleCap(screenLongSide) : 1f;
            int size = mobile ? Mathf.Min(p.shadowSize, 1024) : p.shadowSize;      // the mobile URP tier uses a 1024 map
            float props = level == "low" ? 0.5f : level == "medium" ? 0.75f : 1f;  // scenery density (fewer palms / bushes on weaker GPUs)
            return new State { level = level, auto = s.quality == "auto", shadows = s.shadows && p.shadows, shadowSize = size, particles = mobile ? Mathf.Min(p.particles, 0.6f) : p.particles, renderScale = Mathf.Clamp(p.res * s.resScale * cap, 0.5f, 1f), propDensity = props,
                // high: everything; medium: no ambient occlusion, and no post-processing on phones; low: the plain look
                post = level == "high" || (level == "medium" && !mobile), ssao = level == "high" && !mobile, detail = level == "low" ? 0f : 1f };
        }

        static UniversalRenderPipelineAsset Asset { get { return GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; } }

        public static void ApplyShadowResolution(int size)
        {
            var a = Asset; if (a != null && a.mainLightShadowmapResolution != size) a.mainLightShadowmapResolution = size;
        }
        public static void ApplyRenderScale(float scale)
        {
            var a = Asset; if (a != null && Mathf.Abs(a.renderScale - scale) > 0.001f) a.renderScale = scale;
        }

        /// <summary>Pick the Unity quality level (0 = desktop tier, 1 = mobile tier; created by the editor setup) for this platform.</summary>
        public static void SelectTier()
        {
            int want = Mobile ? 1 : 0;
            if (QualitySettings.count > want && QualitySettings.GetQualityLevel() != want) QualitySettings.SetQualityLevel(want, true);
        }
    }

    public sealed class AutoQuality
    {
        readonly float fps, seconds, graceT, settleT; public Action<float> onDrop;
        public bool enabled = true;
        float grace, acc, lastFps; int n, low;
        public AutoQuality(float fps = 40f, float seconds = 4f, float grace = 3f, float settle = 5f, Action<float> onDrop = null)
        {
            this.fps = fps; this.seconds = seconds; graceT = grace; settleT = settle; this.onDrop = onDrop; Reset();
        }
        public float LastFps { get { return lastFps; } }
        /// <summary>Call when a race (re)starts or the screen changes: skip the first seconds (shader compiles, texture uploads).</summary>
        public void Reset() { grace = graceT; n = 0; acc = 0f; low = 0; lastFps = 0f; }
        /// <summary>Feed one rendered frame's real duration (seconds). Returns true when it asked for a quality drop.</summary>
        public bool Feed(float dt)
        {
            if (!enabled) return false;
            if (dt > 0.5f) { n = 0; acc = 0f; low = 0; return false; }       // hitch / window switch: not representative
            if (grace > 0f) { grace -= dt; return false; }
            n++; acc += dt;
            if (acc < 1f) return false;
            lastFps = n / acc; n = 0; acc = 0f;
            if (lastFps < fps) low++; else low = 0;
            if (low >= seconds) { low = 0; grace = settleT; if (onDrop != null) onDrop(lastFps); return true; }
            return false;
        }
    }
}
