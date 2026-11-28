// EditMode tests for the kart model builder. They use the preview materials / sample roster (Assets/KartModels/Editor/Preview).
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.KartModels.Editor;

namespace DriftwoodGP.KartModels.Tests
{
    public class KartModelTests
    {
        KartMaterials mats;

        [OneTimeSetUp] public void Setup() { mats = KartPreview.Materials(); }
        [OneTimeTearDown] public void Teardown() { KartPreview.Destroy(mats); }
        [TearDown]
        public void CheckClean()
        {
            int leaked = KartModelCache.TotalRefs;
            KartModelCache.ForceClear();                                   // keep tests independent even when one fails
            foreach (var go in Object.FindObjectsByType<Transform>())
                if (go != null && go.parent == null && go.name.StartsWith("Kart_")) Object.DestroyImmediate(go.gameObject);
            if (NUnit.Framework.TestContext.CurrentContext.Result.FailCount == 0) Assert.AreEqual(0, leaked, "refs leaked by a test");
        }

        static Bounds WorldBounds(KartModel m)
        {
            Bounds b = m.renderers[0].bounds;
            foreach (var r in m.renderers) b.Encapsulate(r.bounds);
            return b;
        }

        [Test]
        public void EveryBodyAndDriverBuilds()
        {
            int maxTris = 0, maxRend = 0; float minW = 9, maxW = 0, minL = 9, maxL = 0, worstWheel = 0;
            foreach (var style in KartSamples.Karts)
                for (int d = 0; d < KartSamples.Drivers.Length; d++)
                {
                    string tag = style.body + "/" + KartSamples.DriverIds[d];
                    KartModel m = null;
                    Assert.DoesNotThrow(() => m = KartModelBuilder.Build(style, KartSamples.Drivers[d], mats), tag);
                    try
                    {
                        maxTris = Mathf.Max(maxTris, m.info.triangles); maxRend = Mathf.Max(maxRend, m.info.renderers);
                        Assert.Less(m.info.triangles, 6500, tag + " triangles");
                        Assert.LessOrEqual(m.info.renderers, 14, tag + " renderers");
                        Assert.AreEqual(m.renderers.Length, m.info.renderers);
                        Assert.AreEqual(style.body, m.info.body);

                        foreach (var w in new[] { m.wheels.fl, m.wheels.fr, m.wheels.rl, m.wheels.rr })
                        {
                            var r = w.GetComponent<Renderer>();
                            worstWheel = Mathf.Max(worstWheel, Mathf.Abs(r.bounds.min.y));
                            Assert.AreEqual(0f, r.bounds.min.y, 0.01f, tag + " wheel lowest point " + w.name);
                        }
                        foreach (var w in m.extraWheels) Assert.AreEqual(0f, w.GetComponent<Renderer>().bounds.min.y, 0.01f, tag + " extra wheel");

                        Bounds b = WorldBounds(m);
                        minW = Mathf.Min(minW, b.size.x); maxW = Mathf.Max(maxW, b.size.x); minL = Mathf.Min(minL, b.size.z); maxL = Mathf.Max(maxL, b.size.z);
                        Assert.That(b.size.x, Is.InRange(1.6f, 2.1f), tag + " width " + b.size.x);       // balloon tyres on a wide track (docs/STYLE.md 3.1)
                        Assert.That(b.size.z, Is.InRange(2.3f, 2.8f), tag + " length " + b.size.z);
                        Assert.That(b.min.y, Is.InRange(-0.01f, 0.01f), tag + " bottom");
                        Assert.That(b.size.y, Is.InRange(1.0f, 2.2f), tag + " height " + b.size.y);
                        Assert.That(m.exhausts.Length, Is.GreaterThan(0));
                        Assert.IsNotNull(m.head); Assert.IsNotNull(m.driver); Assert.IsNotNull(m.steeringWheel); Assert.IsNotNull(m.body);
                        Assert.AreEqual(style.body == "rover" ? 2 : 0, m.extraWheels.Length, tag + " extra wheels");
                    }
                    finally { m.Dispose(); }
                }
            Assert.AreEqual(0, KartModelCache.LiveEntries);
            Debug.Log($"[KartModelTests] max triangles {maxTris}, max renderers {maxRend}, width {minW:F3}-{maxW:F3}, length {minL:F3}-{maxL:F3}, worst wheel |minY| {worstWheel:F4}");
        }

        [Test]
        public void UnknownBodyFallsBackToBuggy()
        {
            var m = KartModelBuilder.Build(new KartStyle("nonsense", 0x112233u, 0x445566u, 0x778899u), new DriverLook(0xf1c27du, 0x3366ccu, 0xffffffu, "zzz"), mats);
            Assert.AreEqual("buggy", m.info.body);
            m.Dispose();
            var n = KartModelBuilder.Build(null, null, mats);
            Assert.AreEqual("buggy", n.info.body);
            n.Dispose();
        }

        [Test]
        public void LeftAndRightAreDriverRelative()
        {
            var m = KartModelBuilder.Build(KartSamples.Karts[0], KartSamples.Drivers[0], mats);
            // Unity +X is the driver's right, so the LEFT wheels have negative x
            Assert.Less(m.wheels.fl.position.x, 0f); Assert.Less(m.wheels.rl.position.x, 0f);
            Assert.Greater(m.wheels.fr.position.x, 0f); Assert.Greater(m.wheels.rr.position.x, 0f);
            Assert.Greater(m.wheels.fl.position.z, 0f); Assert.Less(m.wheels.rl.position.z, 0f);
            Assert.AreSame(m.steer.fl, m.wheels.fl.parent); Assert.AreSame(m.steer.fr, m.wheels.fr.parent);
            // the left wheel's outer face (hub) points to the left (-X): its mesh is biased towards -X
            Assert.Less(m.wheels.fl.GetComponent<MeshFilter>().sharedMesh.bounds.center.x, 0f);
            Assert.Greater(m.wheels.fr.GetComponent<MeshFilter>().sharedMesh.bounds.center.x, 0f);
            // exhausts at the rear
            foreach (var e in m.exhausts) Assert.Less(e.position.z, -1f);
            m.Dispose();
        }

        [Test]
        public void BandanaParrotIsOnTheDriversLeftShoulder()
        {
            // web: parrot at +x (the driver's left); Unity: -x
            var bibi = KartModelBuilder.Build(KartSamples.Karts[0], KartSamples.Drivers[KartSamples.DriverIndex("bibi")], mats);
            var torso = bibi.driver.Find("Torso").GetComponent<MeshFilter>().sharedMesh;
            Assert.Less(torso.bounds.min.x, -0.3f, "parrot (left) extends the torso to -x");
            Assert.Greater(-torso.bounds.min.x, torso.bounds.max.x + 0.02f, "asymmetric: more on -x than +x");
            Assert.Less(torso.bounds.center.x, -0.01f);
            bibi.Dispose();
        }

        [Test]
        public void MeshesAreNotInsideOut()
        {
            foreach (var style in KartSamples.Karts)
                for (int d = 0; d < KartSamples.Drivers.Length; d++)
                {
                    var m = KartModelBuilder.Build(style, KartSamples.Drivers[d], mats);
                    long good = 0, total = 0;
                    foreach (var r in m.renderers)
                    {
                        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                        var v = mesh.vertices; var n = mesh.normals; var t = mesh.triangles;
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                            Vector3 g = Vector3.Cross(b - a, c - a);          // Unity: front face is clockwise, this points to the viewer
                            if (g.sqrMagnitude < 1e-10f) continue;
                            Vector3 nn = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
                            if (nn.sqrMagnitude < 1e-6f) continue;
                            total++;
                            if (Vector3.Dot(g, nn) > 0) good++;
                        }
                    }
                    Assert.Greater((double)good / total, 0.97, style.body + "/" + KartSamples.DriverIds[d] + " faces agree with normals");
                    m.Dispose();
                }
        }

        [Test]
        public void SharedMeshesAreRefCountedAndDisposeIsSafe()
        {
            var a = KartModelBuilder.Build(KartSamples.Karts[1], KartSamples.Drivers[2], mats);
            int entriesOne = KartModelCache.LiveEntries;
            var b = KartModelBuilder.Build(KartSamples.Karts[1], KartSamples.Drivers[2], mats);
            Assert.AreEqual(entriesOne, KartModelCache.LiveEntries, "identical karts share every mesh");
            var shared = a.wheels.fl.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(shared, b.wheels.fl.GetComponent<MeshFilter>().sharedMesh);
            var c = KartModelBuilder.Build(KartSamples.Karts[1], KartSamples.Drivers[5], mats);   // other driver, same kart
            a.Dispose(); a.Dispose();                                                                // double dispose is harmless
            Assert.IsTrue(shared != null, "mesh still in use by b and c");
            Assert.IsTrue(b.wheels.fl.GetComponent<MeshFilter>().sharedMesh != null);
            b.Dispose();
            Assert.IsTrue(c.wheels.fl.GetComponent<MeshFilter>().sharedMesh != null);
            c.Dispose();
            Assert.AreEqual(0, KartModelCache.LiveEntries);
            Assert.AreEqual(0, KartModelCache.TotalRefs);
        }

        [Test]
        public void AnimateAndSteerDoNotThrowAndSignsAreDriverRelative()
        {
            var m = KartModelBuilder.Build(KartSamples.Karts[5], KartSamples.Drivers[0], mats);
            for (int i = 0; i < 60; i++) m.Animate(1f / 60f, 1f, 10f);
            // steering right: head yaws to the right (+Y in Unity), front wheels yaw right
            Assert.Greater(m.head.localEulerAngles.y, 1f); Assert.Less(m.head.localEulerAngles.y, 180f);
            Assert.Greater(m.head.forward.x, 0.05f, "head looks towards the driver's right (+x)");
            Assert.Greater(m.steeringWheel.TransformDirection(Vector3.up).x, 0.5f, "top of the wheel moves to the right = clockwise for the driver");
            m.SetFrontSteer(0.3f);
            Assert.Greater(m.steer.fl.forward.x, 0.2f, "front wheels point to the right");
            Assert.Greater(m.steer.fr.forward.x, 0.2f);
            Assert.AreEqual(0.3f * Mathf.Rad2Deg, m.steer.fl.localEulerAngles.y, 0.01f);
            // forward roll: top of the wheel moves towards +Z
            m.SetWheelSpin(Mathf.PI / 2);
            Assert.AreEqual(1f, Vector3.Dot(m.wheels.rl.TransformVector(Vector3.up), Vector3.forward), 0.001f);
            Assert.AreEqual(m.wheels.rl.localRotation.eulerAngles.x, m.extraWheels[0].localRotation.eulerAngles.x, 0.01f);
            m.Dispose();
        }
    }
}
