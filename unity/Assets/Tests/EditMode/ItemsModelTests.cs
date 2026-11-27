using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Tests
{
    /// <summary>Procedural item models: every builder yields geometry, closed solids are outward facing (mirroring handled by Mesher.Web), custom primitives are sound.</summary>
    public class ItemsModelTests
    {
        static float SignedVolume(Mesh m)
        {
            var v = m.vertices; var idx = m.triangles; double vol = 0;
            for (int i = 0; i < idx.Length; i += 3) vol += Vector3.Dot(v[idx[i]], Vector3.Cross(v[idx[i + 1]], v[idx[i + 2]])) / 6.0;
            return (float)vol;
        }

        static Mesh Build(Vector3[] tris, bool web = true) { var m = web ? Mesher.Web() : new Mesher(); m.Add(tris, default(Xf), 0xffffff); return m.Build(); }

        [Test] public void ClosedPrimitivesAreOutwardFacing()
        {
            Assert.Greater(SignedVolume(Build(ItemPrims.Torus(1f, 0.25f, 8, 16))), 0f, "torus");
            Assert.Greater(SignedVolume(Build(ItemPrims.SphereCap(1f, 12, 8, Mathf.PI))), 0f, "full sphere");
            var prof = new List<Vector2> { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 2), new Vector2(-1, 1) };
            Assert.Greater(SignedVolume(Build(ItemPrims.ExtrudeProfile(prof, 1f))), 0f, "extruded profile");
            prof.Reverse(); Assert.Greater(SignedVolume(Build(ItemPrims.ExtrudeProfile(prof, 1f))), 0f, "extruded profile, reversed winding input");
            Assert.AreEqual(3, ItemPrims.Triangulate(prof).Count / 3, "pentagon = 3 triangles");
        }

        [Test] public void OpenCylinderAndCapFaceOutward()
        {
            foreach (var v in new[] { Build(ItemPrims.OpenCylinder(0.5f, 1f, 2f, 10), false), Build(ItemPrims.SphereCap(1f, 12, 8, Mathf.PI * 0.56f), false) })
            {
                var vs = v.vertices; var idx = v.triangles; int bad = 0;
                for (int i = 0; i < idx.Length; i += 3)
                {
                    var a = vs[idx[i]]; var b = vs[idx[i + 1]]; var c = vs[idx[i + 2]]; var n = Vector3.Cross(b - a, c - a); var ctr = (a + b + c) / 3f; ctr.y = 0f;
                    if (n.sqrMagnitude > 1e-12f && Vector3.Dot(n, ctr) <= 0f) bad++;
                }
                Assert.AreEqual(0, bad, v.name + " triangles facing inward");
            }
        }

        [Test] public void EveryModelBuilderProducesGeometry()
        {
            var made = new List<ItemModel>
            {
                ItemModels.Chili(), ItemModels.TripleChili(), ItemModels.Coconut(), ItemModels.Pie(), ItemModels.Gull(), ItemModels.Parrot(), ItemModels.CrabTrap(), ItemModels.Slick(),
                ItemModels.Jelly(), ItemModels.Anchor(), ItemModels.Tornado(), ItemModels.HeldBubble(), ItemModels.BubbleShield(null), ItemModels.Wave(),
            };
            foreach (var m in made)
            {
                int tris = 0; foreach (var f in m.root.GetComponentsInChildren<MeshFilter>()) { Assert.IsNotNull(f.sharedMesh, m.root.name); tris += f.sharedMesh.triangles.Length / 3; var b = f.sharedMesh.bounds; Assert.IsFalse(float.IsNaN(b.size.x), m.root.name); }
                Assert.Greater(tris, 8, m.root.name + " has triangles");
            }
            Assert.IsNotNull(made[4].wingL); Assert.IsNotNull(made[6].claw0); Assert.IsNotNull(made[7].shine);
            ItemModels.FlapWings(made[4], 1f); ItemModels.SetClaws(made[6], 0.5f, 1f);
            foreach (var m in made) m.Destroy();
        }

        [Test] public void CoconutAndChiliAreMirroredIntoUnitySpace()
        {
            var chili = ItemModels.Chili(); var b = chili.root.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            // the web chili curves towards +x (the driver's left); in Unity space that is -x
            Assert.Less(b.center.x, -0.01f, "pepper bends to Unity -x"); chili.Destroy();
            var coco = ItemModels.Coconut(); var vol = SignedVolume(coco.root.GetComponentInChildren<MeshFilter>().sharedMesh); Assert.Greater(vol, 0.3f); coco.Destroy();
        }

        [Test] public void WebToUnityNodeTransformsMirrorYawAndRoll()
        {
            var p = Web.Pos(1f, 2f, 3f); Assert.AreEqual(new Vector3(-1f, 2f, 3f), p);
            var q = Web.Rot(0.2f, 0.3f, 0.4f); var e = q.eulerAngles; var want = Quaternion.Euler(0.2f * Mathf.Rad2Deg, -0.3f * Mathf.Rad2Deg, -0.4f * Mathf.Rad2Deg);
            Assert.AreEqual(0f, Quaternion.Angle(q, want), 1e-3f);
        }

        [Test] public void TexturesAreBuilt()
        {
            Assert.IsNotNull(ItemTextures.Crate()); Assert.IsNotNull(ItemTextures.Halo()); Assert.IsNotNull(ItemTextures.Target()); Assert.IsNotNull(ItemTextures.Sand()); ItemTextures.Release();
        }
    }
}
