// Internal colour maths. Mirrors three.js: colours are held in LINEAR space, so shade/mix/lighten behave like the
// web version. At mesh-build time they are written to vertex colours either linear (project colour space = Linear)
// or gamma-encoded (project colour space = Gamma), so the authored sRGB hex shows correctly in both.
using UnityEngine;

namespace DriftwoodGP.KartModels
{
    internal struct Col
    {
        public float r, g, b;
        public Col(float r, float g, float b) { this.r = r; this.g = g; this.b = b; }

        static float ToLin(float c) => c <= 0.04045f ? c * (1f / 12.92f) : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        static float ToGamma(float c) => c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;

        /// <summary>From a display (sRGB) Color.</summary>
        public static Col FromSrgb(Color c) => new Col(ToLin(c.r), ToLin(c.g), ToLin(c.b));
        public static Col FromHex(int rgb) =>
            FromSrgb(new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f));

        public static implicit operator Col(int hex) => FromHex(hex);

        public Color ToVertexColor(bool linearProject) =>
            linearProject ? new Color(r, g, b, 1f) : new Color(ToGamma(r), ToGamma(g), ToGamma(b), 1f);

        public static Col Shade(Col c, double f) => new Col((float)(c.r * f), (float)(c.g * f), (float)(c.b * f));
        public static Col Lerp(Col a, Col b, double t) =>
            new Col((float)(a.r + (b.r - a.r) * t), (float)(a.g + (b.g - a.g) * t), (float)(a.b + (b.b - a.b) * t));
    }

    internal static class ColorOps
    {
        public static Col shade(Col c, double f) => Col.Shade(c, f);
        public static Col lighten(Col c, double t) => Col.Lerp(c, new Col(1, 1, 1), t);
        public static Col mix(Col a, Col b, double t) => Col.Lerp(a, b, t);
    }
}
