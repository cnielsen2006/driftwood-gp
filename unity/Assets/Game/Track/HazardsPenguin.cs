// penguin_cross hazard (port of the penguin_cross entity in src/track/hazards.js): `count` penguins waddle out and back across the road, lingering
// at each kerb; a kart that touches one spins out and the bird is flattened for 1.6 s. The model is the theme's builder (def "model", default 'penguin').
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class PenguinCrossHazard : IHazard, IRaceEntityView
    {
        sealed class Bird { public float off, sOff, flat, lastU = -1f, yaw; public Vector3 pos; public GameObject go; public Frame fr; }
        readonly Bird[] birds; readonly Track track; readonly float s0, lat0, lat1, period, phase; readonly string model; readonly int id;
        float t0;
        public int hits;                                   // karts hit so far (tests / balance)

        public PenguinCrossHazard(HazardDef def, Race race)
        {
            track = race.track; var fr = track.FrameAt(def.s); s0 = def.s;
            int count = Mathf.RoundToInt(def.Num("count", 2f)); period = def.Num("period", 16f); phase = def.Num("phase", 0f);
            lat0 = def.Num("lat0", -1.25f) * fr.hw; lat1 = def.Num("lat1", 1.25f) * fr.hw; model = def.Str("model", "penguin");
            id = 300000 + Mathf.RoundToInt(def.s) * 10;
            birds = new Bird[count];
            for (int i = 0; i < count; i++) { float so = (i % 2 != 0 ? 1f : -1f) * (0.9f + i * 0.35f); var bf = track.FrameAt(s0 + so); birds[i] = new Bird { off = i * 1.6f, sOff = so, fr = bf, yaw = Mathf.Atan2(bf.r.x, bf.r.z) }; }   // the bird's road frame is fixed: no per-frame lookups
            Place(0f);
        }

        // out and back: lingers at each kerb for a moment
        float Walk(float t, float off)
        {
            float u = (((t + off) / period) % 1f + 1f) % 1f;
            float tri = u < 0.5f ? u * 2f : 2f - u * 2f;                 // 0..1..0
            return Mathf.Clamp01((tri - 0.12f) / 0.76f);
        }

        void Place(float t)
        {
            for (int i = 0; i < birds.Length; i++)
            {
                var b = birds[i]; float u = Walk(t, b.off * 0.35f);
                b.pos = track.PointAt(b.fr, Mathf.Lerp(lat0, lat1, u), 0.05f);
            }
        }

        public void Update(float dt, Race race)
        {
            float t = (race.phase == RacePhase.Countdown ? 0f : race.time) + phase; t0 = t;
            Place(t);
            for (int i = 0; i < birds.Length; i++)
            {
                var b = birds[i];
                if (b.flat > 0f) { b.flat -= dt; continue; }
                var ks = race.karts;
                for (int n = 0; n < ks.Count; n++)
                {
                    var k = ks[n]; if (k.respawnT >= 0f) continue;
                    float dx = k.pos.x - b.pos.x, dz = k.pos.z - b.pos.z;
                    if (dx * dx + dz * dz < 1.7f * 1.7f && Mathf.Abs(k.pos.y - b.pos.y) < 1.6f)
                        if (k.Hit("spin", 0.9f, -1f, "penguin")) { b.flat = 1.6f; hits++; }
                }
            }
        }

        public void Dangers(List<Danger> o)
        {
            for (int i = 0; i < birds.Length; i++) o.Add(new Danger { x = birds[i].pos.x, z = birds[i].pos.z, r = 2.4f, id = id + i, blindScale = 0.35f });
        }

        // ---------------------------------------------------------------- view
        GameObject group; Mesh mesh;

        public void Attach(RaceView view)
        {
            mesh = Hazards.ThemeModel(view.race, model, "penguin"); if (mesh == null) return;
            group = new GameObject("penguins"); group.transform.SetParent(view.root, false);
            var mat = DWMaterials.Lit(false, false);
            foreach (var b in birds) { b.go = MeshUtil.Make("penguin", group.transform, mesh, mat, true, false); b.go.transform.localScale = Vector3.one * 1.25f; }
        }

        public void UpdateVisual(float alpha, float dt, RaceView view)
        {
            if (group == null) return;
            for (int i = 0; i < birds.Length; i++)
            {
                var b = birds[i]; float u = Walk(t0 + dt, b.off * 0.35f); bool moving = u > 0.003f && u < 0.997f;
                float dir = b.yaw;                       // face along +right (walking out) ...
                float lastU = b.lastU < 0f ? u : b.lastU; b.lastU = u;
                float dirSign = u >= lastU ? 1f : -1f;                         // ... or back
                var p = b.pos; if (moving) p.y += Mathf.Abs(Mathf.Sin(t0 * 9f + i * 1.7f)) * 0.12f;
                float roll = moving ? Mathf.Sin(t0 * 9f + i * 1.7f) * 0.22f : 0f;
                // Unity space: yaw = atan2(dir) directly (the track frames are already mirrored); roll about the model's z flips sign with the mirrored model
                b.go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, (dir + (dirSign < 0f ? Mathf.PI : 0f)) * Mathf.Rad2Deg, -roll * Mathf.Rad2Deg));
                b.go.transform.localScale = new Vector3(1.25f, b.flat > 0f ? 0.35f : 1.25f, 1.25f);
            }
        }

        public void Dispose() { if (group != null) Object.Destroy(group); if (mesh != null) Object.Destroy(mesh); }
    }
}
