using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>The game-side adapter over the DriftwoodGP.KartModels assembly: every kart x driver builds, wired to the game's own materials.</summary>
    public class KartModelAdapterTests
    {
        [Test]
        public void EveryKartAndDriverBuildsWithDriftwoodMaterials()
        {
            foreach (var kd in Karts.All)
                foreach (var dd in Drivers.All)
                {
                    var m = KartModelSource.Build(kd, dd);
                    string tag = kd.id + "/" + dd.id;
                    try
                    {
                        Assert.NotNull(m.group, tag); Assert.NotNull(m.body, tag); Assert.NotNull(m.driver, tag); Assert.NotNull(m.head, tag); Assert.NotNull(m.steeringWheel, tag);
                        Assert.NotNull(m.wheelFL, tag); Assert.NotNull(m.wheelFR, tag); Assert.NotNull(m.wheelRL, tag); Assert.NotNull(m.wheelRR, tag);
                        Assert.NotNull(m.steerFL, tag); Assert.NotNull(m.steerFR, tag);
                        Assert.GreaterOrEqual(m.exhausts.Length, 1, tag + " exhaust emit points"); Assert.Greater(m.wheelRadius, 0.2f, tag);
                        Assert.NotNull(m.animate, tag); Assert.NotNull(m.dispose, tag);
                        Assert.Greater(m.renderers.Length, 3, tag + " shadow casters");
                        foreach (var r in m.group.GetComponentsInChildren<Renderer>())
                        {
                            Assert.NotNull(r.sharedMaterial, tag); Assert.IsTrue(r.sharedMaterial.shader.name.StartsWith("Driftwood/"), tag + " " + r.name + " uses " + r.sharedMaterial.shader.name);
                            Assert.IsFalse(r.receiveShadows, tag + " karts only cast shadows (web parity)");
                        }
                        foreach (var r in m.renderers) Assert.AreEqual(ShadowCastingMode.On, r.shadowCastingMode, tag);
                    }
                    finally { m.dispose(); }
                }
        }

        [Test]
        public void GlassIsTransparentLightsAreUnlitMetalIsChrome()
        {
            var m = KartModelSource.Build(Karts.ById("jet_shell"), Drivers.ById("pepper"));      // the rocket has a canopy
            try
            {
                Material glass = null, lights = null, metal = null;
                foreach (var r in m.group.GetComponentsInChildren<Renderer>())
                {
                    if (r.name == "Glass") glass = r.sharedMaterial; else if (r.name == "Lights") lights = r.sharedMaterial; else if (r.name == "Metal") metal = r.sharedMaterial;
                }
                Assert.NotNull(glass, "canopy glass"); Assert.NotNull(lights, "lights"); Assert.NotNull(metal, "metal");
                Assert.AreEqual((float)BlendMode.SrcAlpha, glass.GetFloat("_SrcBlend")); Assert.AreEqual(0f, glass.GetFloat("_ZWrite"));
                Assert.GreaterOrEqual(glass.renderQueue, (int)RenderQueue.Transparent); Assert.AreEqual(0.3f, glass.GetVector("_Color").w, 1e-4f);
                Assert.AreEqual("Driftwood/Unlit", lights.shader.name);
                Assert.Greater(metal.GetFloat("_Metal"), 0.5f); Assert.Greater(metal.GetFloat("_Spec"), 0.5f);
            }
            finally { m.dispose(); }
        }

        [Test]
        public void PaintColoursAreLinearVertexColours()
        {
            var kd = Karts.ById("dune_hopper"); var m = KartModelSource.Build(kd, Drivers.ById("pepper"));
            try
            {
                Mesh chassis = null;
                foreach (var f in m.group.GetComponentsInChildren<MeshFilter>()) if (f.name == "Chassis") chassis = f.sharedMesh;
                Assert.NotNull(chassis);
                var want = Hex.Linear(kd.style.primary); bool found = false;
                foreach (var c in chassis.colors) if (Mathf.Abs(c.r - want.r) < 0.01f && Mathf.Abs(c.g - want.g) < 0.01f && Mathf.Abs(c.b - want.b) < 0.01f) { found = true; break; }
                Assert.IsTrue(found, "primary paint 0xff7a1a stored as linear " + want + " (project colour space: " + QualitySettings.activeColorSpace + ")");
            }
            finally { m.dispose(); }
        }

        [Test]
        public void AnimateTurnsHeadAndSteeringWheelTowardsTheSteerDirection()
        {
            var m = KartModelSource.Build(Karts.ById("dune_hopper"), Drivers.ById("pepper"));
            try
            {
                for (int i = 0; i < 30; i++) m.animate(1f / 60f, 1f, 20f);          // +1 = steering right
                float headYaw = Mathf.DeltaAngle(0f, m.head.localEulerAngles.y);
                Assert.Greater(headYaw, 5f, "the driver looks to the right");
                Assert.AreNotEqual(0f, Mathf.DeltaAngle(0f, m.steeringWheel.localEulerAngles.z), "the wheel turns");
            }
            finally { m.dispose(); }
        }
    }
}
