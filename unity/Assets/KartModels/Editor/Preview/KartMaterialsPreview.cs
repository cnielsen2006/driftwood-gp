// EDITOR ONLY (this folder is part of the DriftwoodGP.KartModels.Editor assembly, never shipped): a ready-made KartMaterials built on the
// hand-written preview shader, plus a small static sample table (the six karts and eight drivers of the web game) used by the preview
// tool (ModelPreview) and the KartModels tests. The game itself passes its own Driftwood/VertexLit materials (KartModelAdapter).
using UnityEngine;

namespace DriftwoodGP.KartModels.Editor
{
    public static class KartPreview
    {
        /// <summary>Creates the six materials from the preview shader. Call Destroy(mats) when done.</summary>
        public static KartMaterials Materials()
        {
            Shader sh = Shader.Find("Hidden/DriftwoodGP/KartPreview");
            if (sh == null) throw new System.InvalidOperationException("Preview shader 'Hidden/DriftwoodGP/KartPreview' not found");
            Material Mat(string n, float specStrength, float specPower, float metallic, float env, bool unlit = false, float alpha = 1f)
            {
                var m = new Material(sh) { name = "KartPreview_" + n };
                m.SetFloat("_SpecStrength", specStrength); m.SetFloat("_SpecPower", specPower);
                m.SetFloat("_Metallic", metallic); m.SetFloat("_EnvStrength", env);
                m.SetFloat("_Unlit", unlit ? 1f : 0f); m.SetFloat("_Alpha", alpha);
                m.EnableKeyword("_RECEIVE_SHADOWS_OFF");     // the web karts do not receive shadows (castShadow only)
                if (alpha < 1f)
                {
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }
                return m;
            }
            return new KartMaterials(
                Mat("body", 0.25f, 32f, 0.05f, 0f),
                Mat("soft", 0.08f, 12f, 0f, 0f),
                Mat("rubber", 0.03f, 8f, 0f, 0f),
                Mat("metal", 1.0f, 60f, 0.85f, 1f),
                Mat("lights", 0f, 1f, 0f, 0f, unlit: true),
                Mat("glass", 1.0f, 120f, 0f, 0.6f, alpha: 0.3f));
        }

        /// <summary>Destroys materials created by Materials().</summary>
        public static void Destroy(KartMaterials mats)
        {
            if (mats == null) return;
            foreach (var m in new[] { mats.body, mats.soft, mats.rubber, mats.metal, mats.lights, mats.glass })
                if (m != null) { if (Application.isPlaying) Object.Destroy(m); else Object.DestroyImmediate(m); }
        }
    }

}

namespace DriftwoodGP.KartModels
{
    /// <summary>The web game's roster, for the preview tool and the tests.</summary>
    public static class KartSamples
    {
        public static readonly KartStyle[] Karts =
        {
            new KartStyle("buggy",    0xff7a1a, 0xffe08a, 0x2b2b33),   // dune_hopper
            new KartStyle("roadster", 0x16b8d9, 0xffffff, 0x0d3b66),   // tide_runner
            new KartStyle("crab",     0xe63946, 0xffb4a2, 0x3d0c11),   // crab_cruiser
            new KartStyle("truck",    0x7cb518, 0xf3de8a, 0x5c3d2e),   // tiki_truck
            new KartStyle("rocket",   0x9b5de5, 0xf15bb5, 0x1b1b3a),   // jet_shell
            new KartStyle("rover",    0xe9ecef, 0xffd60a, 0x343a40),   // moon_skipper
        };

        public static readonly string[] DriverIds = { "pepper", "marlow", "koa", "fathom", "zuzu", "nana", "rook", "bibi" };

        public static readonly DriverLook[] Drivers =
        {
            new DriverLook(0x8d5524, 0xff7a1a, 0xffd60a, "cap"),        // pepper
            new DriverLook(0xf1c27d, 0x0d3b66, 0xffffff, "captain"),    // marlow
            new DriverLook(0xc68642, 0x16b8d9, 0xf15bb5, "visor"),      // koa
            new DriverLook(0xe0ac69, 0xb08d57, 0xb08d57, "diving"),     // fathom
            new DriverLook(0xbfc9d1, 0x7cb518, 0xbfc9d1, "antenna"),    // zuzu
            new DriverLook(0xffdbac, 0xf15bb5, 0x9b5de5, "bun"),        // nana
            new DriverLook(0xf1c27d, 0x2b2b33, 0xe63946, "fullface"),   // rook
            new DriverLook(0x8d5524, 0x2a9d8f, 0xe9c46a, "bandana"),    // bibi
        };

        public static int DriverIndex(string id) => System.Array.IndexOf(DriverIds, id);
    }
}
