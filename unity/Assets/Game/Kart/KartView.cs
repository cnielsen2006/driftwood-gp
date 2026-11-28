// KartView: renders one Kart (visual half of src/kart/Kart.js): positions the model, applies lean / pitch / bounce / wheel spin / steer,
// flicker + shield, and emits the kart's particle FX. Reads the Kart's smoothed visual state (Kart.UpdateVisual) - never writes sim state.
//
// Euler angle conversion (web model frames are mirror images of Unity's): the web applied rotation.x = pitch, .y = drift slide, .z = roll to the
// body; Kart.UpdateVisual already produced the Unity-signed values (pitch, driftVis, roll, driverRoll, wheelSteer), so they are applied directly.
using UnityEngine;
using DriftwoodGP.Data;
using K = DriftwoodGP.Cfg.KartTune;

namespace DriftwoodGP
{
    public sealed class KartView
    {
        public readonly Kart kart; public readonly KartModel model; public readonly GameObject root;
        GameObject shield; Material shieldMat;
        float[] wheelAngle = new float[4];
        float fxFlame, fxSlip, fxDust, fxSplash, fxSpark, fxSmoke;
        bool shadowNear = true, shadowInit;
        static readonly Vector3 zero = Vector3.zero;

        public KartView(Kart kart, Transform parent)
        {
            this.kart = kart;
            model = KartModelSource.Build(kart.kartDef, kart.driverDef);
            root = model.group.gameObject;
            if (parent != null) root.transform.SetParent(parent, false);
            Apply();
        }

        void EnsureShield()
        {
            if (shield != null) return;
            shield = new GameObject("shield"); shield.transform.SetParent(model.group, false); shield.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            var mesh = new Mesher(); mesh.Sphere(1.7f, 0x8be9ff, default(Xf), 16, 12);
            var m = mesh.Build("shield");
            shieldMat = DWMaterials.New(DWMaterials.UnlitShader, "shield");
            shieldMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); shieldMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            shieldMat.SetFloat("_ZWrite", 0f); shieldMat.SetFloat("_Fog", 0f); shieldMat.renderQueue = 3001;
            shield.AddComponent<MeshFilter>().sharedMesh = m;
            var r = shield.AddComponent<MeshRenderer>(); r.sharedMaterial = shieldMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            shield.SetActive(false);
        }

        void Apply()
        {
            var g = model.group;
            g.position = kart.visPos;
            float h = kart.visHeading + kart.spinAngle;
            Vector3 z = new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h));
            Vector3 up = kart.visNormal;
            z -= up * Vector3.Dot(z, up); if (z.sqrMagnitude < 1e-8f) z = Vector3.forward; z.Normalize();
            g.rotation = Quaternion.LookRotation(z, up);
        }

        /// <summary>Per-frame update (after Kart.UpdateVisual). fx may be null; camPos = camera position for FX distance culling.</summary>
        public void Tick(float dt, ParticleFx fx, Vector3 camPos, bool hasCam, bool shadowsOn, bool isCameraTarget)
        {
            Apply();
            const float R = Mathf.Rad2Deg;
            if (model.body != null)
            {
                model.body.localRotation = Quaternion.Euler(kart.pitch * R, kart.driftVis * R, kart.roll * R);
                model.body.localPosition = new Vector3(0f, kart.bounceY * 0.5f, 0f);
            }
            if (model.driver != null && model.driver != model.body)
                model.driver.localRotation = Quaternion.Euler(0f, 0f, kart.driverRoll * R);
            // wheels
            float spin = kart.vF * dt / Mathf.Max(0.05f, model.wheelRadius) * R;
            Spin(model.wheelFL, 0, spin); Spin(model.wheelFR, 1, spin); Spin(model.wheelRL, 2, spin); Spin(model.wheelRR, 3, spin);
            if (model.extraWheels != null) foreach (var w in model.extraWheels) if (w != null) w.localRotation = Quaternion.Euler(wheelAngle[2], 0f, 0f);
            float sa = kart.wheelSteer * R;
            if (model.steerFL != null) model.steerFL.localRotation = Quaternion.Euler(0f, sa, 0f);
            if (model.steerFR != null) model.steerFR.localRotation = Quaternion.Euler(0f, sa, 0f);
            if (model.animate != null) model.animate(dt, kart.control.steer, kart.vF);
            // flicker when invulnerable after respawn; hidden during the respawn teleport
            bool vis = kart.VisibleFlicker();
            if (root.activeSelf != vis) root.SetActive(vis);
            if (kart.shieldTime > 0f || shield != null)
            {
                EnsureShield();
                bool on = kart.shieldTime > 0f; if (shield.activeSelf != on) shield.SetActive(on);
                if (on)
                {
                    float pulse = 1f + Mathf.Sin(kart.time * 6f) * 0.05f; shield.transform.localScale = Vector3.one * pulse;
                    float a = kart.shieldTime < 2f ? 0.12f + 0.16f * (Mathf.Floor(kart.time * 8f) % 2f) : 0.28f;
                    var c = Hex.Linear(0x8be9ff); shieldMat.SetVector("_Color", new Vector4(c.r, c.g, c.b, a));
                }
            }
            // shadow LOD: rivals more than ~40 m from the camera stop casting (their shadow is a few pixels; saves draw calls in the shadow pass)
            if (shadowsOn && hasCam)
            {
                float dx = kart.visPos.x - camPos.x, dz = kart.visPos.z - camPos.z;
                bool near = isCameraTarget || dx * dx + dz * dz < 1600f;
                if (!shadowInit || near != shadowNear)
                {
                    shadowInit = true; shadowNear = near;
                    var mode = near ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    foreach (var r in model.renderers) if (r != null) r.shadowCastingMode = mode;
                }
            }
            if (fx != null && (!hasCam || (camPos - kart.visPos).sqrMagnitude < 100f * 100f)) EmitFx(dt, fx);
        }

        void Spin(Transform w, int i, float deg)
        {
            if (w == null) return;
            wheelAngle[i] += deg; if (wheelAngle[i] > 360f || wheelAngle[i] < -360f) wheelAngle[i] %= 360f;
            w.localRotation = Quaternion.Euler(wheelAngle[i], 0f, 0f);
        }

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        void EmitFx(float dt, ParticleFx fx)
        {
            var m = model; float speed = Mathf.Abs(kart.vF);
            var f = kart.forward; var r = kart.right;
            // boost flames at the exhausts
            if (kart.boostTime > 0f)
            {
                fxFlame += dt * 90f;
                while (fxFlame >= 1f)
                {
                    fxFlame -= 1f;
                    foreach (var ex in m.exhausts)
                    {
                        if (ex == null) continue; var p = ex.position;
                        fx.Emit(true, V(p.x + (Fx.Rand() - 0.5f) * 0.1f, p.y + (Fx.Rand() - 0.5f) * 0.1f, p.z + (Fx.Rand() - 0.5f) * 0.1f),
                            V(-f.x * (5f + Fx.Rand() * 4f) + (Fx.Rand() - 0.5f) * 1.2f, (Fx.Rand() - 0.5f) * 1.2f, -f.z * (5f + Fx.Rand() * 4f) + (Fx.Rand() - 0.5f) * 1.2f),
                            0.2f + Fx.Rand() * 0.1f, 0.62f, 0.08f, 0xfff6b0, 0xffb300, 1f, 0f);
                    }
                }
            }
            else fxFlame = 0f;
            // slipstream: faint wind streaks along the sides
            if (kart.slipActive && speed > 10f)
            {
                fxSlip += dt * 45f;
                while (fxSlip >= 1f)
                {
                    fxSlip -= 1f;
                    float side = Fx.Rand() < 0.5f ? -1f : 1f, o = 1.1f + Fx.Rand() * 0.8f;
                    fx.Emit(true, V(kart.visPos.x + r.x * side * o + f.x * (1f + Fx.Rand() * 2f), kart.visPos.y + 0.4f + Fx.Rand() * 0.7f, kart.visPos.z + r.z * side * o + f.z * (1f + Fx.Rand() * 2f)),
                        V(-f.x * speed * 0.55f, 0f, -f.z * speed * 0.55f), 0.22f, 0.14f, 0.05f, 0xffffff, 0xbfe6ff, 0.6f, 0f);
                }
            }
            else fxSlip = 0f;
            if (!kart.grounded || kart.respawnT >= 0f) return;
            Transform rw = Fx.Rand() < 0.5f ? m.wheelRL : m.wheelRR;
            // dust on sand
            string surf = kart.q.surface;
            if (surf == Surf.Sand && speed > 4f)
            {
                fxDust += dt * (30f + speed);
                while (fxDust >= 1f)
                {
                    fxDust -= 1f; var w = (Fx.Rand() < 0.5f ? m.wheelRL : m.wheelRR).position;
                    float kick = Mathf.Min(1f, speed / 22f);
                    if (Fx.Rand() < 0.4f)
                        fx.Emit(false, V(w.x, w.y - 0.15f, w.z), V(-f.x * 2f + (Fx.Rand() - 0.5f) * 3f, 1.2f + Fx.Rand() * 1.5f, -f.z * 2f + (Fx.Rand() - 0.5f) * 3f),
                            0.7f + Fx.Rand() * 0.4f, 0.5f, 1.9f, 0xfff0c8, 0xf0dcae, 0.4f, 0f, 0f, 1.5f);
                    else
                        fx.Emit(false, V(w.x, w.y - 0.2f, w.z), V(-f.x * (2.5f + 5f * kick) + (Fx.Rand() - 0.5f) * 2.2f, 2.2f + Fx.Rand() * (2f + 3.5f * kick), -f.z * (2.5f + 5f * kick) + (Fx.Rand() - 0.5f) * 2.2f),
                            0.45f + Fx.Rand() * 0.3f, 0.34f + Fx.Rand() * 0.16f, 0.2f, 0xffefc2, 0xe8cc92, 0.95f, 0.5f, 11f, 0.4f);
                }
            }
            else fxDust = 0f;
            // shallow water: spray; ice: powder kicked up while sliding
            if ((surf == Surf.Shallow && speed > 3f) || (surf == Surf.Ice && speed > 8f && Mathf.Abs(kart.vS) > 1.5f))
            {
                bool water = surf == Surf.Shallow;
                fxSplash += dt * (water ? 26f + speed * 1.4f : 14f + Mathf.Abs(kart.vS) * 4f);
                while (fxSplash >= 1f)
                {
                    fxSplash -= 1f; var w = (Fx.Rand() < 0.5f ? m.wheelRL : m.wheelRR).position;
                    fx.Emit(water, V(w.x, w.y - 0.1f, w.z), V(-f.x * 1.5f + (Fx.Rand() - 0.5f) * 4f, (water ? 2.5f : 1.2f) + Fx.Rand() * 2.5f, -f.z * 1.5f + (Fx.Rand() - 0.5f) * 4f),
                        water ? 0.5f + Fx.Rand() * 0.3f : 0.55f + Fx.Rand() * 0.3f, water ? 0.34f : 0.5f, water ? 0.12f : 1.5f, water ? 0xffffff : 0xffffff, water ? 0x7fe8f6 : 0xdcefff,
                        water ? 0.65f : 0.5f, 0f, water ? 9f : 0f, water ? 0.2f : 1.4f);
                }
            }
            else fxSplash = 0f;
            // drift: tyre smoke + sparks
            if (kart.drifting)
            {
                int col = kart.driftTier > 0 ? K.driftColors[kart.driftTier - 1] : 0xfff2c0;
                fxSpark += dt * (kart.driftTier > 0 ? 80f : 26f); fxSmoke += dt * 28f;
                while (fxSpark >= 1f)
                {
                    fxSpark -= 1f; var w = (Fx.Rand() < 0.5f ? m.wheelRL : m.wheelRR).position;
                    float side = -kart.driftDir;       // sparks fly to the outside of the drift
                    fx.Emit(true, V(w.x, w.y - 0.1f, w.z),
                        V(-f.x * 2f + r.x * side * (1f + Fx.Rand() * 3f) + (Fx.Rand() - 0.5f) * 2f, 2f + Fx.Rand() * 3f, -f.z * 2f + r.z * side * (1f + Fx.Rand() * 3f) + (Fx.Rand() - 0.5f) * 2f),
                        0.35f + Fx.Rand() * 0.25f, kart.driftTier > 0 ? 0.32f : 0.2f, 0.05f, col, col, 1f, 0f, 9f);
                }
                while (fxSmoke >= 1f)
                {
                    fxSmoke -= 1f; var w = (Fx.Rand() < 0.5f ? m.wheelRL : m.wheelRR).position;
                    fx.Emit(false, V(w.x, w.y - 0.1f, w.z), V((Fx.Rand() - 0.5f) * 1.5f, 0.8f + Fx.Rand(), (Fx.Rand() - 0.5f) * 1.5f), 0.55f, 0.45f, 1.5f, 0xffffff, 0xfff1d6, 0.5f, 0f);
                }
            }
            else { fxSpark = 0f; fxSmoke = 0f; }
        }

        public void Dispose()
        {
            if (shieldMat != null) Object.Destroy(shieldMat);
            if (model.dispose != null) model.dispose();
            if (root != null) Object.Destroy(root);
        }
    }
}
