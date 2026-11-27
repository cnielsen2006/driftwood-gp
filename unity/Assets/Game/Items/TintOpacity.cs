// TintOpacity: per-renderer tint colour (linear) + opacity applied through a MaterialPropertyBlock to the Driftwood/Unlit `_Color` property,
// so translucent effect meshes can share one material. Used by the item views (rings, domes, bubble, wave...).
using UnityEngine;

namespace DriftwoodGP
{
    public sealed class TintOpacity : MonoBehaviour
    {
        public float opacity = 1f; public Color color = Color.white; MaterialPropertyBlock mpb; Renderer rend;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public void SetOpacity(float o) { opacity = o; Apply(); }
        public void Set(Color linear, float o) { color = linear; opacity = o; Apply(); }
        void OnEnable() { Apply(); }
        public void Apply()
        {
            if (rend == null) rend = GetComponent<Renderer>(); if (rend == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetVector(ColorId, new Vector4(color.r, color.g, color.b, opacity)); rend.SetPropertyBlock(mpb);
        }
    }
}
