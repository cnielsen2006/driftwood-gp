// lava_burst hazard (port of the lava_burst entity in src/track/hazards.js): a geyser at the road edge. A glowing patch telegraphs it ("warn"),
// then it erupts ("burst"): karts inside the radius are spun and launched. period / phase are race-clock based so every viewer sees the same cycle.
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class LavaBurstHazard : IHazard, IRaceEntityView
    {
        public enum State { Idle, Warn, Burst }
        public readonly Vector3 pos; public readonly float R, period, phase, warn, burst; public readonly HazardDef def;
        public State state = State.Idle; public float tInCycle;
        int lastCycle = -1; readonly List<Kart> hitSet = new List<Kart>(); readonly int id;
        public int hits;                                   // karts hit so far (tests / balance)

        public LavaBurstHazard(HazardDef def, Race race)
        {
            this.def = def; var tr = race.track; var fr = tr.FrameAt(def.s);
            pos = tr.PointAt(fr, (def.lat != 0f ? def.lat : 0.8f) * fr.hw, 0.06f);
            R = def.Num("radius", 2.6f); period = def.Num("period", 6f); phase = def.Num("phase", 0f); warn = def.Num("warn", 1.1f); burst = def.Num("burst", 0.9f);
            id = 100000 + Mathf.RoundToInt(def.s);
        }

        public void Update(float dt, Race race)
        {
            float t = Hazards.Clock(race, phase);
            tInCycle = Hazards.Wrap(t, period);
            int cycle = Mathf.FloorToInt(t / period);
            float eruptStart = period - warn - burst, burstStart = period - burst;
            state = tInCycle >= burstStart ? State.Burst : tInCycle >= eruptStart ? State.Warn : State.Idle;
            if (cycle != lastCycle) { lastCycle = cycle; hitSet.Clear(); }
            if (state != State.Burst) return;
            var ks = race.karts;
            for (int i = 0; i < ks.Count; i++)
            {
                var k = ks[i];
                if (hitSet.Contains(k) || k.respawnT >= 0f) continue;
                if (Hazards.Near(k, pos, R * 0.9f, 3f))
                {
                    hitSet.Add(k);
                    if (k.Hit("spin", 1.2f, -1f, "lava_burst")) { k.Launch(7f); hits++; }
                }
            }
        }

        public void Dangers(List<Danger> o) { if (state != State.Idle) o.Add(new Danger { x = pos.x, z = pos.z, r = R + 0.6f, id = id, blindScale = 1f }); }

        // ---------------------------------------------------------------- view
        GameObject group, disc, col; Material discMat, colMat; Mesh discMesh, colMesh; float acc;

        public void Attach(RaceView view)
        {
            group = new GameObject("lavaBurst"); group.transform.SetParent(view.root, false); group.transform.position = pos;
            discMesh = Hazards.DiscMesh(R, 20, 0f, "burstDisc");
            discMat = Hazards.Overlay(false, -4f); Hazards.SetTint(discMat, 0xff4a10, 0f);
            disc = MeshUtil.Make("disc", group.transform, discMesh, discMat, false, false); disc.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            // fiery column: wide hot base to narrow bright core (additive, so colours are "light")
            var m = new Mesher(); m.Cyl(0.45f, 1.0f, 1f, 10, 0xff5a10, new Xf { y = 0.5f }); m.Cyl(0.2f, 0.55f, 1f, 8, 0xffc23a, new Xf { y = 0.5f });
            colMesh = m.Build("burstColumn");
            colMat = Hazards.Overlay(true, 0f); Hazards.SetTint(colMat, 0xffffff, 0.9f);
            col = MeshUtil.Make("column", group.transform, colMesh, colMat, false, false); col.SetActive(false);
        }

        public void UpdateVisual(float alpha, float dt, RaceView view)
        {
            float w = state == State.Warn ? Mathf.Clamp01((tInCycle - (period - warn - burst)) / warn) : 0f;
            float op = state == State.Burst ? 0.9f : state == State.Warn ? 0.25f + 0.5f * w * (0.6f + 0.4f * Mathf.Sin(Time.realtimeSinceStartup * 1000f * 0.02f)) : 0f;
            Hazards.SetTint(discMat, 0xff4a10, op);
            disc.SetActive(state != State.Idle);
            col.SetActive(state == State.Burst);
            var fx = view.particles;
            if (state == State.Burst)
            {
                float b = Mathf.Clamp01((tInCycle - (period - burst)) / burst);
                float h = (b < 0.25f ? b / 0.25f : 1f - (b - 0.25f) / 0.75f * 0.7f) * 9f;
                col.transform.localScale = new Vector3(R * 0.9f * (1f - b * 0.4f), Mathf.Max(0.1f, h), R * 0.9f * (1f - b * 0.4f));
                // fountain: 5 particles per 60 Hz step
                acc += dt * 300f; int n = (int)acc; acc -= n;
                for (int i = 0; i < n; i++)
                    fx.Emit(true, new Vector3(pos.x + (Fx.Rand() - 0.5f) * R * 0.7f, pos.y + 0.3f, pos.z + (Fx.Rand() - 0.5f) * R * 0.7f),
                        new Vector3((Fx.Rand() - 0.5f) * 4f, 9f + Fx.Rand() * 9f, (Fx.Rand() - 0.5f) * 4f), 0.8f + Fx.Rand() * 0.5f, 0.55f, 0.1f, 0xffd36a, 0xff3a08, 1f, 0f, 14f);
            }
            else if (state == State.Warn)
            {
                acc += dt * 30f * 0.5f; int n = (int)acc; acc -= n;       // web: 50% chance per step
                for (int i = 0; i < n; i++)
                    fx.Emit(true, new Vector3(pos.x + (Fx.Rand() - 0.5f) * R, pos.y + 0.2f, pos.z + (Fx.Rand() - 0.5f) * R), new Vector3(0f, 2f + Fx.Rand() * 2f, 0f), 0.6f, 0.35f, 0.05f, 0xffb030, 0xff3000, 0.9f, 0f, 0f);
            }
            else acc = 0f;
        }

        public void Dispose()
        {
            if (group != null) Object.Destroy(group);
            if (discMat != null) Object.Destroy(discMat); if (colMat != null) Object.Destroy(colMat);
            if (discMesh != null) Object.Destroy(discMesh); if (colMesh != null) Object.Destroy(colMesh);
        }
    }
}
