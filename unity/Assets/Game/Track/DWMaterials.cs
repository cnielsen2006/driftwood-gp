// Material factory for the Driftwood shaders (Assets/Shaders). Materials are created in code and cached; colours are passed as LINEAR
// vectors (SetVector) so no implicit sRGB conversion happens. All meshes in the game are vertex-coloured.
//
//   DWMaterials.Lit()                  vertex-colour lit, shadow receive, fog
//   DWMaterials.Lit(doubleSided: true) leaves / planes   Lit(receive: false) props (web props do not receive shadows)
//   DWMaterials.LitMetal()             chrome-ish (spec + sky reflection) for kart parts
//   DWMaterials.LitSpec(spec, gloss, metal)  painted / soft / rubber kart parts (no shadow receive: web karts only cast)
//   DWMaterials.LitGlass(opacity)      transparent lit variant (alpha blend, no depth write, queue Transparent): kart windscreens / canopies
//   DWMaterials.Unlit()                emissive / flat vertex colour (kerb glow, lamps)   Unlit(tex) textured quads
//   DWMaterials.UnlitAdditive()        additive glow meshes
//   DWMaterials.Particle(additive)     billboard sprite material (see ParticleSystemFx)
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static class DWMaterials
    {
        public const string LitShader = "Driftwood/VertexLit", UnlitShader = "Driftwood/Unlit", ParticleShader = "Driftwood/Particle", WaterShader = "Driftwood/Water", SkyShader = "Driftwood/Sky";
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Shader Find(string name)
        {
            var s = Shader.Find(name);
            if (s == null) Debug.LogError("Shader not found: " + name + " (is it in Always Included Shaders / a Resources folder?)");
            return s;
        }

        static Material Make(string key, string shader, System.Action<Material> setup)
        {
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Find(shader)) { name = key, hideFlags = HideFlags.HideAndDontSave };
            setup(m);
            cache[key] = m; return m;
        }

        public static Material Lit(bool doubleSided = false, bool receive = true, float offsetFactor = 0f, float offsetUnits = 0f)
        {
            string key = "lit" + (doubleSided ? "D" : "") + (receive ? "" : "N") + offsetFactor + "/" + offsetUnits;
            return Make(key, LitShader, m => { m.SetFloat("_Cull", doubleSided ? 0f : 2f); m.SetFloat("_Receive", receive ? 1f : 0f); m.SetFloat("_OffsetFactor", offsetFactor); m.SetFloat("_OffsetUnits", offsetUnits); });
        }

        public static Material LitMetal(float metal = 0.6f, float spec = 0.8f, float gloss = 64f)
        {
            return Make("litmetal" + metal + "/" + spec + "/" + gloss, LitShader, m => { m.SetFloat("_Metal", metal); m.SetFloat("_Spec", spec); m.SetFloat("_Gloss", gloss); m.SetFloat("_Detail", 0.25f); });
        }

        /// <summary>Kart paint / soft / rubber / chrome: lit, no shadow receive (the web karts only cast), tunable highlight.</summary>
        public static Material LitSpec(float spec, float gloss, float metal = 0f, string key = null)
        {
            return Make(key ?? ("litspec" + spec + "/" + gloss + "/" + metal), LitShader, m =>
            {
                m.SetFloat("_Receive", Gfx.Enhanced ? 1f : 0f); m.SetFloat("_Spec", spec); m.SetFloat("_Gloss", gloss); m.SetFloat("_Metal", metal);
                m.SetFloat("_Detail", gloss > 40f ? 0.2f : 0.6f);       // glossy paint / chrome stay clean, soft parts and tyres get a little grain
            });
        }

        /// <summary>Alpha-blended lit material (opacity in the tint's alpha), no depth write, drawn after the opaque pass.</summary>
        public static Material LitGlass(float opacity = 0.3f, float spec = 1f, float gloss = 120f, float metal = 0.3f)
        {
            return Make("litglass" + opacity + "/" + spec + "/" + gloss + "/" + metal, LitShader, m =>
            {
                m.SetFloat("_Receive", 0f); m.SetFloat("_Spec", spec); m.SetFloat("_Gloss", gloss); m.SetFloat("_Metal", metal); m.SetFloat("_Detail", 0f);
                m.SetVector("_Color", new Vector4(1f, 1f, 1f, opacity));
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            });
        }

        /// <summary>Lit material with a constant linear emission (coins).</summary>
        public static Material LitEmissive(int emissionHex)
        {
            return Make("litem" + emissionHex, LitShader, m => { var c = Hex.Linear(emissionHex); m.SetVector("_Emission", new Vector4(c.r, c.g, c.b, 0f)); });
        }

        public static Material Unlit(Texture tex = null, bool fog = true, bool doubleSided = false, float offsetFactor = 0f, float offsetUnits = 0f, string key = null)
        {
            string k = key ?? ("unlit" + (tex != null ? tex.GetEntityId().ToString() : "") + (fog ? "F" : "") + (doubleSided ? "D" : "") + offsetFactor + "/" + offsetUnits);
            return Make(k, UnlitShader, m =>
            {
                if (tex != null) m.SetTexture("_MainTex", tex);
                m.SetFloat("_Fog", fog ? 1f : 0f); m.SetFloat("_Cull", doubleSided ? 0f : 2f);
                m.SetFloat("_OffsetFactor", offsetFactor); m.SetFloat("_OffsetUnits", offsetUnits);
            });
        }

        public static Material UnlitAdditive(bool fog = false)
        {
            return Make("unlitadd" + fog, UnlitShader, m =>
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_ZWrite", 0f); m.SetFloat("_Fog", fog ? 1f : 0f); m.SetFloat("_Cull", 0f); m.renderQueue = 3000;
            });
        }

        public static Material Particle(bool additive)
        {
            return Make("particle" + additive, ParticleShader, m =>
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                // web blends in sRGB-encoded space, where overlapping additive sprites saturate much faster than in linear space: compensate
                m.SetFloat("_Intensity", additive ? 1.9f : 1f);
                m.renderQueue = additive ? 3010 : 3005;
            });
        }

        /// <summary>Uncached new material instance (water, sky, anything that carries per-scene parameters).</summary>
        public static Material New(string shader, string name)
        {
            return new Material(Find(shader)) { name = name, hideFlags = HideFlags.HideAndDontSave };
        }

        public static void SetColor(Material m, string prop, int hex, float alpha = 1f)
        {
            var c = Hex.Linear(hex); m.SetVector(prop, new Vector4(c.r, c.g, c.b, alpha));
        }

        public static void ClearCache()
        {
            foreach (var m in cache.Values) if (m != null) Object.Destroy(m);
            cache.Clear();
        }
    }
}
