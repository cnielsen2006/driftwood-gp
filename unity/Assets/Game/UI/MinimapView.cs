// Minimap: track outline + live racer dots, drawn with UI Toolkit's Painter2D (port of src/ui/minimap.js).
// The map is drawn the way the WEB game draws it (x east to the right, z south down) - i.e. un-mirrored - so it is plotted at (-x, z).
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.UI
{
    public sealed class MinimapView : VisualElement
    {
        static readonly Color[] DotColors =
        {
            Hex.Srgb(0xff7a1a), Hex.Srgb(0x16b8d9), Hex.Srgb(0xe63946), Hex.Srgb(0x7cb518), Hex.Srgb(0x9b5de5), Hex.Srgb(0xffd60a), Hex.Srgb(0xf15bb5), Hex.Srgb(0x2a9d8f),
        };
        readonly Track track; readonly float size; Race race;
        float scale, ox, oy; Vector2[] outline;
        static readonly Color InkC = Ui.Ink;

        public MinimapView(Track track, float size = 168f)
        {
            this.track = track; this.size = size; pickingMode = PickingMode.Ignore;
            style.width = size; style.height = size;
            var b = track.bounds; const float pad = 16f;
            // web-space bounds (x mirrored back)
            float minX = -b.maxX, maxX = -b.minX, minZ = b.minZ, maxZ = b.maxZ;
            float w = maxX - minX, h = maxZ - minZ;
            scale = (size - pad * 2f) / Mathf.Max(w, h);
            ox = pad + ((size - pad * 2f) - w * scale) / 2f - minX * scale;
            oy = pad + ((size - pad * 2f) - h * scale) / 2f - minZ * scale;
            var pts = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < track.N; i += 2) pts.Add(P(track.px[i], track.pz[i]));
            outline = pts.ToArray();
            generateVisualContent += Draw;
        }

        Vector2 P(float xUnity, float z) { return new Vector2(-xUnity * scale + ox, z * scale + oy); }
        public void SetRace(Race r) { race = r; }

        void Stroke(Painter2D p, float width, Color c)
        {
            p.lineWidth = width; p.strokeColor = c; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(outline[0]);
            for (int i = 1; i < outline.Length; i++) p.LineTo(outline[i]);
            p.ClosePath(); p.Stroke();
        }

        void Draw(MeshGenerationContext mgc)
        {
            var p = mgc.painter2D;
            float k = contentRect.width > 1f ? contentRect.width / size : 1f;      // element may be scaled by layout
            Stroke(p, 9f * k, InkC); Stroke(p, 5.5f * k, Hex.Srgb(0xf4f1e6)); Stroke(p, 3f * k, Hex.Srgb(0x5b6277));
            // start line
            var s = P(track.px[0], track.pz[0]);
            p.fillColor = Color.white; p.strokeColor = InkC; p.lineWidth = 2f;
            p.BeginPath(); p.Arc(s, 4f, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); p.Fill(); p.Stroke();
            if (race == null) return;
            // players last so they are on top
            for (int pass = 0; pass < 2; pass++)
                foreach (var r in race.racers)
                {
                    if ((pass == 1) != r.isPlayer) continue;
                    var c = P(r.kart.pos.x, r.kart.pos.z);
                    float rad = r.isPlayer ? 6.5f : 4.4f;
                    p.fillColor = r.isPlayer ? Ui.Sun : DotColors[r.index % DotColors.Length]; p.strokeColor = InkC; p.lineWidth = r.isPlayer ? 2.5f : 1.6f;
                    p.BeginPath(); p.Arc(c, rad, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); p.Fill(); p.Stroke();
                    if (r.isPlayer)
                    {
                        float h = r.kart.heading;        // Unity heading; on the un-mirrored map the heading tick points to (-sin h, cos h)
                        p.lineWidth = 2.5f; p.strokeColor = InkC;
                        p.BeginPath(); p.MoveTo(c); p.LineTo(c + new Vector2(-Mathf.Sin(h) * 11f, Mathf.Cos(h) * 11f)); p.Stroke();
                    }
                }
        }

        public void Redraw() { MarkDirtyRepaint(); }
    }
}
