// Kart model contract (C# port of the header of src/kart/kartModel.js) + a simple placeholder kart behind a factory.
//
//   KartModel Build(KartDef kart, DriverDef driver)   -> {
//     group      root. Origin on the ground, centred between the wheels. Forward = +Z, up = +Y, +X = the driver's RIGHT (Unity space).
//                Roughly 1.6 wide (x), 2.4 long (z), 1.3 tall incl. driver. KartView positions / rotates it.
//     body       chassis + driver; KartView tilts / offsets it for lean, squash and bounce (local euler x = pitch, y = yaw slide, z = roll).
//     driver     driver figure (KartView leans it with the yaw rate).
//     wheelFL/FR/RL/RR   each a Transform whose local X rotation spins the wheel.
//     steerFL/FR         parents of the front wheels; their local Y rotation steers (+ = right).
//     exhausts[] empty transforms at the exhaust tips (particle emit points, facing -Z).
//     wheelRadius, optional: head, steeringWheel, extraWheels[] (auto-follow the rear wheel spin), animate(dt, steer, speed), dispose()
//   }
//
// SWAPPING IN THE REAL MODELS (assembly DriftwoodGP.KartModels, `KartModelBuilder.Build(KartStyle style, DriverLook look, KartMaterials mats)`):
// reference that assembly from DriftwoodGP.asmdef, write an adapter implementing IKartModelFactory that converts KartDef.style / DriverDef.look
// (Data.KartStyle / Data.DriverLook) and the shared KartMaterials, copies group / body / wheels / steer / driver / exhausts / wheelRadius
// into a KartModel, and assign `KartModels.Factory = new MyAdapter();` (e.g. from a [RuntimeInitializeOnLoadMethod]). Nothing else changes.
// Mesh mirroring: karts are symmetric, but any asymmetric detail must follow the Mesher rules (Mesher.Web() for web-copied code).
using System;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class KartModel
    {
        public Transform group, body, driver, head, steeringWheel;
        public Transform wheelFL, wheelFR, wheelRL, wheelRR, steerFL, steerFR;
        public Transform[] exhausts = new Transform[0], extraWheels = new Transform[0];
        public float wheelRadius = 0.32f;
        public Action<float, float, float> animate;       // optional (dt, steer, speed): head yaw / steering wheel, cosmetic
        public Action dispose;
        public Renderer[] renderers = new Renderer[0];    // all renderers (shadow LOD toggles their shadowCastingMode)
    }

    public interface IKartModelFactory { KartModel Build(KartDef kart, DriverDef driver); }

    public static class KartModels
    {
        public static IKartModelFactory Factory = new PlaceholderKartFactory();
        public static KartModel Build(KartDef kart, DriverDef driver) { return Factory.Build(kart, driver); }
    }

    /// <summary>Boxy placeholder kart: coloured chassis, cabin, spoiler, four cylinder wheels, a driver blob, two exhausts. Vertex-coloured, one mesh per part.</summary>
    public sealed class PlaceholderKartFactory : IKartModelFactory
    {
        const float WR = 0.34f;

        static Transform Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, bool cast = true)
        {
            var go = MeshUtil.Make(name, parent, mesh, mat, cast, true);
            go.transform.localPosition = localPos; return go.transform;
        }

        public KartModel Build(KartDef kart, DriverDef driver)
        {
            var st = kart.style; var look = driver.look;
            var m = new KartModel();
            var root = new GameObject("kart_" + kart.id);
            m.group = root.transform;
            var body = new GameObject("body").transform; body.SetParent(root.transform, false); m.body = body;
            var mat = DWMaterials.Lit(false, true);

            // chassis + cabin + spoiler (one mesh)
            var c = new Mesher();
            c.Box(1.35f, 0.32f, 2.2f, st.primary, new Xf { y = 0.45f });                  // tub
            c.Box(1.1f, 0.22f, 0.9f, st.secondary, new Xf { y = 0.66f, z = 0.62f });      // bonnet stripe
            c.Box(1.5f, 0.1f, 2.3f, st.accent, new Xf { y = 0.27f });                     // skid plate
            c.Box(1.0f, 0.5f, 0.12f, st.secondary, new Xf { y = 1.0f, z = -1.0f });       // seat back
            c.Box(1.55f, 0.1f, 0.5f, st.primary, new Xf { y = 1.2f, z = -1.2f });         // spoiler wing
            c.Box(0.1f, 0.4f, 0.1f, st.accent, new Xf { x = 0.5f, y = 0.98f, z = -1.2f });
            c.Box(0.1f, 0.4f, 0.1f, st.accent, new Xf { x = -0.5f, y = 0.98f, z = -1.2f });
            c.Box(1.0f, 0.18f, 0.1f, st.accent, new Xf { y = 0.78f, z = 1.0f });          // nose bar
            var chassis = c.Build("chassis"); Part("chassis", body, chassis, mat, Vector3.zero);

            // driver
            var d = new Mesher();
            d.Box(0.5f, 0.45f, 0.35f, look.outfit, new Xf { y = 0.95f, z = -0.25f });
            d.Sphere(0.27f, look.skin, new Xf { y = 1.4f, z = -0.25f }, 8, 6);
            d.Sphere(0.31f, look.helmet, new Xf { y = 1.5f, z = -0.25f, sy = 0.8f }, 8, 6);
            var drv = new GameObject("driver").transform; drv.SetParent(body, false); drv.localPosition = new Vector3(0f, 0f, 0f); m.driver = drv;
            var driverMesh = d.Build("driver"); Part("driverMesh", drv, driverMesh, mat, Vector3.zero);
            m.head = drv;

            // wheels
            var wm = new Mesher();
            wm.Cyl(WR, WR, 0.3f, 12, 0x222228, new Xf { rz = Mathf.PI / 2f });
            wm.Cyl(0.2f, 0.2f, 0.32f, 8, st.secondary, new Xf { rz = Mathf.PI / 2f });
            var wheelMesh = wm.Build("wheel");
            Func<string, float, float, Transform, Transform> wheel = (n, x, z, parent) =>
            {
                var pivot = new GameObject(n + "_steer").transform; pivot.SetParent(parent, false); pivot.localPosition = new Vector3(x, WR, z);
                var w = Part(n, pivot, wheelMesh, mat, Vector3.zero);
                return w;
            };
            var frontL = new GameObject("steerFL").transform; frontL.SetParent(root.transform, false); frontL.localPosition = new Vector3(-0.78f, WR, 0.85f);
            var frontR = new GameObject("steerFR").transform; frontR.SetParent(root.transform, false); frontR.localPosition = new Vector3(0.78f, WR, 0.85f);
            m.steerFL = frontL; m.steerFR = frontR;
            m.wheelFL = Part("wheelFL", frontL, wheelMesh, mat, Vector3.zero); m.wheelFR = Part("wheelFR", frontR, wheelMesh, mat, Vector3.zero);
            var rl = new GameObject("rearL").transform; rl.SetParent(root.transform, false); rl.localPosition = new Vector3(-0.82f, WR, -0.85f);
            var rr = new GameObject("rearR").transform; rr.SetParent(root.transform, false); rr.localPosition = new Vector3(0.82f, WR, -0.85f);
            m.wheelRL = Part("wheelRL", rl, wheelMesh, mat, Vector3.zero); m.wheelRR = Part("wheelRR", rr, wheelMesh, mat, Vector3.zero);
            m.wheelRadius = WR;

            // exhausts (emit points facing -Z)
            var e1 = new GameObject("exhaustL").transform; e1.SetParent(body, false); e1.localPosition = new Vector3(-0.4f, 0.55f, -1.15f);
            var e2 = new GameObject("exhaustR").transform; e2.SetParent(body, false); e2.localPosition = new Vector3(0.4f, 0.55f, -1.15f);
            m.exhausts = new[] { e1, e2 };
            m.renderers = root.GetComponentsInChildren<Renderer>();
            m.dispose = () => { if (chassis != null) UnityEngine.Object.Destroy(chassis); if (driverMesh != null) UnityEngine.Object.Destroy(driverMesh); if (wheelMesh != null) UnityEngine.Object.Destroy(wheelMesh); };
            return m;
        }
    }
}
