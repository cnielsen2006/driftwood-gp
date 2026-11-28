// Gfx: the "enhanced look" layered on top of the web game's flat-colour rendering, and the one place that switches it by quality level.
//
//   Gfx.Init(camera, parent)        once, from Bootstrap: detail texture, post-processing volume, mesh roundness for this tier
//   Gfx.Apply(Quality.State)        whenever the settings change (Game.ApplySettings): shader globals, post-processing, HDR, ambient occlusion
//
// What each piece does (all of it is code; there are still no art assets):
//   surface detail   _DW_Gfx.x / _DW_DetailTex   grain, mottling and fine bumps on every lit surface (Driftwood/VertexLit, DWCommon.hlsl DW_Detail)
//   gloss            _DW_Gfx.y                   soft sun highlight + fresnel sky reflection on every lit surface, clear-coat on kart paint
//   sun in-scatter   _DW_Gfx.w                   the fog warms up toward the sun
//   post-processing  URP volume                  bloom, neutral tone mapping (HDR on desktop), a little contrast / saturation, vignette
//   ambient occlusion  URP SSAO renderer feature (desktop renderer only, added by ProjectSetup; sampled by VertexLit)
//   round meshes     Mesher.DefaultCrease / Mesher.Tess   smooth normals below a crease angle; double segment counts on desktop
// Level "low" (and -classicGfx) switches everything except the smooth normals off: that is the old look and the old cost.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DriftwoodGP
{
    public static class Gfx
    {
        static Camera cam; static UniversalAdditionalCameraData camData; static Volume volume; static VolumeProfile profile;
        static Bloom bloom; static Vignette vignette;
        public static bool PostOn { get; private set; }
        public static bool SsaoOn { get; private set; }

        /// <summary>False with -classicGfx: the web game's look (flat shading, no detail, no post-processing), for side-by-side comparisons.</summary>
        public static bool Enhanced { get { return !LaunchOptions.Current.classicGfx; } }

        /// <summary>Call before any mesh is built: crease angle and roundness for this run.</summary>
        public static void ConfigureMeshes()
        {
            Mesher.DefaultCrease = Enhanced ? 76f : 0f;
            Mesher.Tess = Enhanced && !Quality.Mobile ? 2 : 1;                 // scenery: re-decided per race from the quality level (Apply)
            DriftwoodGP.KartModels.KartDetail.Tess = Mesher.Tess;              // kart models are cached for the whole run: by tier only
        }

        public static void Init(Camera camera, Transform parent)
        {
            cam = camera; camData = camera.GetComponent<UniversalAdditionalCameraData>();
            Shader.SetGlobalTexture("_DW_DetailTex", ProcTextures.Detail());
            var go = new GameObject("PostFx"); go.transform.SetParent(parent, false);
            volume = go.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 10f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.hideFlags = HideFlags.HideAndDontSave;
            bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.92f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.68f); bloom.highQualityFiltering.Override(false);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true); ca.postExposure.Override(0.12f); ca.contrast.Override(9f); ca.saturation.Override(16f);     // candy colour (STYLE.md 2.4): a little more chroma than neutral
            vignette = profile.Add<Vignette>(true); vignette.intensity.Override(0.2f); vignette.smoothness.Override(0.45f);
            volume.sharedProfile = profile; volume.enabled = false;
        }

        public static void Apply(Quality.State q)
        {
            bool on = Enhanced;
            bool post = on && q.post, ssao = on && q.ssao;
            float detail = on ? q.detail : 0f;
            Shader.SetGlobalVector("_DW_Gfx", new Vector4(detail, detail > 0f ? 1f : 0f, detail > 0f && !Quality.Mobile ? 1f : 0f, detail > 0f ? 0.5f : 0f));
            PostOn = post; SsaoOn = ssao;
            Mesher.Tess = on && !Quality.Mobile && q.level == "high" ? 2 : 1;  // takes effect for the next scenery that is built
            if (volume != null) volume.enabled = post;
            if (camData != null) camData.renderPostProcessing = post;
            bool hdr = post && !Quality.Mobile;                 // phones keep the 8-bit target (bloom still works, just without highlights above white)
            if (cam != null) cam.allowHDR = hdr;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                if (asset.supportsHDR != hdr) asset.supportsHDR = hdr;
                var list = asset.rendererDataList;
                for (int i = 0; i < list.Length; i++)
                {
                    var rd = list[i]; if (rd == null) continue;
                    foreach (var f in rd.rendererFeatures)
                        if (f is ScreenSpaceAmbientOcclusion && f.isActive != ssao) f.SetActive(ssao);
                }
            }
        }

        public static void Release()
        {
            if (profile != null) Object.Destroy(profile); profile = null; volume = null; cam = null; camData = null;
        }
    }
}
