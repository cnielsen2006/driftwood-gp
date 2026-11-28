// The object returned by KartModelBuilder.Build. Same contract as the web buildKartModel() result, in Unity terms.
//
// Space: root origin on the ground, centred between the wheels. Forward = +Z, up = +Y, +X = the driver's RIGHT (Unity).
// Roughly 1.9-2.1 wide (x), 2.3-2.8 long (z), up to ~1.9 tall incl. driver / cage (toy proportions, docs/STYLE.md 3.1). The caller positions / rotates root.
//
// Sign conventions (all driver-relative, so they read the same as the web game once you remember Unity is left-handed):
//   * wheel spin: localRotation = Euler(angle, 0, 0); +angle rolls the wheel forward (same as web rotation.x).
//   * steer pivots: localRotation = Euler(0, yaw, 0); +yaw turns the front wheels to the RIGHT (Unity convention;
//     the web value is the negation: web steer.fl.rotation.y > 0 = left). SetFrontSteer() does this for you.
//   * Animate(dt, steer, speed): steer in -1..1, +1 = steering RIGHT (same sign as the web kart control.steer).
using System;
using UnityEngine;

namespace DriftwoodGP.KartModels
{
    public sealed class WheelSet { public Transform fl, fr, rl, rr; }
    public sealed class SteerSet { public Transform fl, fr; }

    public sealed class KartModelInfo
    {
        public string body;
        /// <summary>Total triangles drawn (each wheel instance counted).</summary>
        public int triangles;
        /// <summary>Number of MeshRenderers (draw calls).</summary>
        public int renderers;
    }

    public sealed class KartModel : IDisposable
    {
        /// <summary>Root GameObject (origin on the ground between the wheels).</summary>
        public GameObject root;
        /// <summary>Chassis + driver + steering wheel; tilt / offset / squash this for lean, pitch and bounce.</summary>
        public Transform body;
        /// <summary>Wheels (spin about local X). fl = front left, rr = rear right, driver-relative.</summary>
        public WheelSet wheels = new WheelSet();
        /// <summary>Parents of the front wheels; yaw about local Y steers (+ = right).</summary>
        public SteerSet steer = new SteerSet();
        /// <summary>Driver figure (caller may roll it for lean).</summary>
        public Transform driver;
        /// <summary>The driver's head pivot (yaw it to look around).</summary>
        public Transform head;
        /// <summary>The visible steering wheel (Animate turns it about local Z).</summary>
        public Transform steeringWheel;
        /// <summary>Empty transforms at the exhaust tips at the rear (particle emit points; emit towards -Z).</summary>
        public Transform[] exhausts = new Transform[0];
        /// <summary>Decorative wheels (rover middle axle); they follow the rear wheel spin automatically.</summary>
        public Transform[] extraWheels = new Transform[0];
        public float wheelRadius;
        public KartModelInfo info = new KartModelInfo();
        /// <summary>All renderers of this kart (chassis, metal, lights, glass, steering wheel, driver, wheels).</summary>
        public Renderer[] renderers = new Renderer[0];

        internal string[] heldKeys = new string[0];
        float headYaw, wheelTurn;
        bool disposed;

        /// <summary>Front wheel steering angle in radians; + = right.</summary>
        public void SetFrontSteer(float yawRadiansRight)
        {
            var q = Quaternion.Euler(0f, yawRadiansRight * Mathf.Rad2Deg, 0f);
            if (steer.fl != null) steer.fl.localRotation = q;
            if (steer.fr != null) steer.fr.localRotation = q;
        }

        /// <summary>Set the spin angle (radians) of all four wheels; +angle rolls forward.</summary>
        public void SetWheelSpin(float radians)
        {
            var q = Quaternion.Euler(radians * Mathf.Rad2Deg, 0f, 0f);
            wheels.fl.localRotation = q; wheels.fr.localRotation = q; wheels.rl.localRotation = q; wheels.rr.localRotation = q;
            SyncExtraWheels();
        }

        /// <summary>Copies the rear wheels' spin to the decorative middle wheels (done automatically on the rover).</summary>
        public void SyncExtraWheels()
        {
            if (extraWheels.Length < 2) return;
            extraWheels[0].localRotation = wheels.rl.localRotation;   // [0] = left, [1] = right
            extraWheels[1].localRotation = wheels.rr.localRotation;
        }

        /// <summary>
        /// Cosmetic: eases head yaw and steering-wheel turn towards `steer` (-1..1, +1 = steering right).
        /// Safe to call every frame (no allocations). `speed` is accepted for contract parity (unused).
        /// </summary>
        public void Animate(float dt, float steerInput, float speed)
        {
            float k = 1f - Mathf.Exp(-Mathf.Min(dt, 0.1f) * 10f);
            headYaw += (steerInput * 0.5f - headYaw) * k;
            wheelTurn += (-steerInput * 1.6f - wheelTurn) * k;
            if (head != null) head.localRotation = Quaternion.Euler(0f, headYaw * Mathf.Rad2Deg, -headYaw * 0.12f * Mathf.Rad2Deg);
            if (steeringWheel != null) steeringWheel.localRotation = Quaternion.Euler(0f, 0f, wheelTurn * Mathf.Rad2Deg);
            SyncExtraWheels();
        }

        /// <summary>Releases the shared mesh references and destroys the GameObject hierarchy. Safe to call twice.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var k in heldKeys) ModelCache.Release(k);
            heldKeys = new string[0];
            ModelCache.DestroyObject(root);
        }
    }

    /// <summary>Keeps the rover's decorative middle wheels spinning with the rear wheels without the caller doing anything.</summary>
    internal sealed class ExtraWheelSync : MonoBehaviour
    {
        [System.NonSerialized] public KartModel model;
        void LateUpdate() { if (model != null) model.SyncExtraWheels(); }
    }
}
