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
// The real models live in assembly DriftwoodGP.KartModels (KartModelBuilder); KartModelAdapter (KartModelAdapter.cs) is the factory the game uses.
// `KartModelSource.Factory` can be re-assigned (tests, previews).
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
        public Renderer[] renderers = new Renderer[0];    // the SHADOW-CASTING renderers (KartView toggles their shadowCastingMode for the distance LOD)
    }

    public interface IKartModelFactory { KartModel Build(KartDef kart, DriverDef driver); }

    /// <summary>Entry point used by KartView. (Named KartModelSource, not KartModels, so it does not collide with the namespace DriftwoodGP.KartModels.)</summary>
    public static class KartModelSource
    {
        static IKartModelFactory factory = new KartModelAdapter();
        /// <summary>Swapping the factory drops the cached menu portraits (they show the old models).</summary>
        public static IKartModelFactory Factory { get { return factory; } set { factory = value; Menus.Portraits.Clear(); } }
        public static KartModel Build(KartDef kart, DriverDef driver) { return factory.Build(kart, driver); }
    }
}
