using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Tests
{
    /// <summary>Mesh helper conventions: Unity-space and Web-space Meshers must both produce OUTWARD-facing triangles (front face = cross product points at the
    /// viewer), and Web-space input must come out mirrored (x -> -x).</summary>
    public class MesherTests
    {
        static void AssertOutward(Mesh m, Vector3 center, string what)
        {
            var v = m.vertices; var idx = m.triangles; int bad = 0;
            for (int i = 0; i < idx.Length; i += 3)
            {
                var a = v[idx[i]]; var b = v[idx[i + 1]]; var c = v[idx[i + 2]];
                var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-12f) continue;
                var centroid = (a + b + c) / 3f - center;
                if (Vector3.Dot(n, centroid) <= 0f) bad++;
            }
            Assert.AreEqual(0, bad, what + ": triangles facing inward");
        }

        [Test]
        public void PrimitivesFaceOutwardInBothSpaces()
        {
            foreach (bool web in new[] { false, true })
            {
                var m = new Mesher(web); var c = new Vector3(web ? -2f : 2f, 1f, 3f);      // web box at x=+2 ends up at x=-2 in Unity space
                m.Box(1, 2, 3, 0xff0000, new Xf { x = 2, y = 1, z = 3, ry = 0.7f, rx = 0.3f });
                AssertOutward(m.Build(), c, "box web=" + web);
                m = new Mesher(web); m.Cyl(0.5f, 1f, 2f, 9, 0xff0000, new Xf { x = 2, y = 1, z = 3, rz = 0.4f }); AssertOutward(m.Build(), c, "cylinder web=" + web);
                m = new Mesher(web); m.Cone(1f, 2f, 7, 0xff0000, new Xf { x = 2, y = 1, z = 3 }); AssertOutward(m.Build(), c + Vector3.zero, "cone web=" + web);
                m = new Mesher(web); m.Sphere(1f, 0xff0000, new Xf { x = 2, y = 1, z = 3 }); AssertOutward(m.Build(), c, "sphere web=" + web);
                m = new Mesher(web); m.Ico(1f, 0xff0000, new Xf { x = 2, y = 1, z = 3, s = 1.5f }, 1); AssertOutward(m.Build(), c, "ico web=" + web);
                m = new Mesher(web); m.Tube(new Vector3(2, 0, 3), new Vector3(2, 2, 3.5f), 0.4f, 0.2f, 6, 0xff0000); AssertOutward(m.Build(), new Vector3(web ? -2f : 2f, 1f, 3.25f), "tube web=" + web);
            }
        }

        [Test]
        public void WebSpaceInputIsMirroredInX()
        {
            var u = new Mesher(false); u.Box(1, 1, 1, 0x00ff00, new Xf { x = 5, y = 0, z = 0 });
            var w = Mesher.Web(); w.Box(1, 1, 1, 0x00ff00, new Xf { x = 5, y = 0, z = 0 });
            var bu = u.Build().bounds; var bw = w.Build().bounds;
            Assert.AreEqual(5f, bu.center.x, 1e-4f); Assert.AreEqual(-5f, bw.center.x, 1e-4f);
            // an asymmetric web-space triangle keeps its handedness: points a (0,0,0) b (1,0,0) c (0,1,0) CCW seen from +z (right-handed) => normal +z... mirrored world: still +z
            var t = Mesher.Web(); t.Tri(new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), 0xffffff);
            var m = t.Build(); Assert.AreEqual(1f, m.normals[0].z, 1e-4f, "outward normal still +z after the mirror");
        }

        [Test]
        public void QuadOrientsItselfFromTheDesiredNormal()
        {
            foreach (bool web in new[] { false, true })
            {
                var m = new Mesher(web);
                // a ground quad given in both vertex orders must come out facing up (+y)
                m.Quad(new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 1), 0xffffff, Vector3.up);
                m.Quad(new Vector3(0, 0, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(1, 0, 1), 0xffffff, Vector3.up);
                var mesh = m.Build(); foreach (var n in mesh.normals) Assert.Greater(n.y, 0.99f, "web=" + web);
            }
        }

        [Test]
        public void PrimitiveCountsMatchThreeJs()
        {
            Assert.AreEqual(20 * 3, Prim.Icosahedron(1f, 0).Length); Assert.AreEqual(80 * 3, Prim.Icosahedron(1f, 1).Length);
            Assert.AreEqual(12 * 3, Prim.Box(1, 1, 1).Length);
            foreach (var p in Prim.Icosahedron(2f, 1)) Assert.AreEqual(2f, p.magnitude, 1e-4f);
        }

        [Test]
        public void LinearColoursAreConvertedFromSrgbHex()
        {
            var c = Hex.Linear(0x808080); Assert.AreEqual(0.2158605f, c.r, 1e-4f);
            Assert.AreEqual(1f, Hex.Linear(0xffffff).g, 1e-5f); Assert.AreEqual(0f, Hex.Linear(0x000000).b, 1e-6f);
        }

        [Test]
        public void MergedPropMeshKeepsWindingAndAppliesTint()
        {
            var src = Mesher.Web(); src.Box(1, 1, 1, 0xffffff);
            var dst = new Mesher();
            dst.AppendTransformed(src, Matrix4x4.TRS(new Vector3(10, 0, 0), Quaternion.Euler(0, 33, 0), Vector3.one * 2f), new Color(0.5f, 1f, 1f, 1f));
            var m = dst.Build(); AssertOutward(m, new Vector3(10, 0, 0), "merged");
            Assert.AreEqual(0.5f, m.colors[0].r, 1e-4f);
        }
    }
}
