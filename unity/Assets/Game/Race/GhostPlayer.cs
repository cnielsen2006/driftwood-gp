// GhostPlayer: replays a stored time-trial ghost as a translucent kart (port of GhostPlayer in src/race/Ghost.js).
//   var gp = new GhostPlayer(race, ghostData); race.AddEntity(gp);       gp.GapAt(player.dist, race.time) -> seconds behind (+) / ahead (-) of the ghost
// Sim side is trivial (the ghost is a pure function of race time); the render side (IRaceEntityView) builds the kart model from the KartModels factory,
// swaps its materials for one translucent blue-tinted unlit material and places it every frame.
using System;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class GhostPlayer : IRaceEntity, IRaceEntityView
    {
        public readonly GhostTrack track; public readonly GhostData data; readonly Race race;
        KartModel model; Material mat; float wheelSpin, fade = 1f; Vector3 last; bool placed;
        public bool Visible { get { return model != null && model.group != null && model.group.gameObject.activeSelf; } }
        public Transform Root { get { return model != null ? model.group : null; } }
        public Vector3 Position { get { return model != null ? model.group.position : Vector3.zero; } }
        const float BaseAlpha = 0.42f;

        public GhostPlayer(Race race, GhostData g) { this.race = race; data = g; track = new GhostTrack(g); }

        public float GapAt(float dist, float time) { return track.GapAt(dist, time); }
        public void Update(float dt, Race r) { }

        public void Attach(RaceView view)
        {
            model = KartModelSource.Build(Karts.ById(data.kart), Drivers.ById(data.driver));
            model.group.SetParent(view.root, false);
            mat = DWMaterials.New(DWMaterials.UnlitShader, "ghost");
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Fog", 0f); mat.SetFloat("_Cull", 2f); mat.renderQueue = 3002;
            var tint = Hex.Linear(0x9fe3ff); mat.SetVector("_Color", new Vector4(tint.r * 1.25f, tint.g * 1.25f, tint.b * 1.25f, BaseAlpha));
            foreach (var r in model.group.GetComponentsInChildren<Renderer>())
            {
                var ms = new Material[Mathf.Max(1, r.sharedMaterials.Length)]; for (int i = 0; i < ms.Length; i++) ms[i] = mat;
                r.sharedMaterials = ms; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            Place(0f);
        }

        void Place(float t)
        {
            Vector3 p; float h; track.PoseAt(t, out p, out h);
            var g = model.group;
            float moved = placed ? Mathf.Sqrt((p.x - last.x) * (p.x - last.x) + (p.z - last.z) * (p.z - last.z)) : 0f;
            last = p; placed = true;
            g.position = p; g.rotation = Quaternion.Euler(0f, h * Mathf.Rad2Deg, 0f);
            wheelSpin += moved / Mathf.Max(0.05f, model.wheelRadius) * Mathf.Rad2Deg;
            var spin = Quaternion.Euler(wheelSpin, 0f, 0f);
            if (model.wheelFL != null) model.wheelFL.localRotation = spin; if (model.wheelFR != null) model.wheelFR.localRotation = spin;
            if (model.wheelRL != null) model.wheelRL.localRotation = spin; if (model.wheelRR != null) model.wheelRR.localRotation = spin;
            foreach (var w in model.extraWheels) if (w != null) w.localRotation = spin;
        }

        public void UpdateVisual(float alpha, float dt, RaceView view)
        {
            if (model == null) return;
            float t = race.phase == RacePhase.Countdown ? 0f : race.time + alpha / 60f;
            Place(t);
            float over = t - track.duration;
            fade = over > 0f ? Mathf.Max(0f, 1f - over / 1.5f) : 1f;
            var c = mat.GetVector("_Color"); c.w = BaseAlpha * fade; mat.SetVector("_Color", c);
            model.group.gameObject.SetActive(fade > 0.01f);
        }

        public void Dispose()
        {
            if (model != null) { try { if (model.dispose != null) model.dispose(); } catch (Exception) { /* ignore */ } if (model.group != null) UnityEngine.Object.Destroy(model.group.gameObject); model = null; }
            if (mat != null) { UnityEngine.Object.Destroy(mat); mat = null; }
        }
    }
}
