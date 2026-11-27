// cannon_shot hazard (port of the cannon_shot entity in src/track/themes/reef.js): a beach cannon lobs a ball at a marked spot on the road. A red ring
// pulses while it aims (warn), the ball arcs in (fly), and on impact it spins whoever is in the radius. The cannon model is the theme's 'cannon' builder.
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class CannonShotHazard : IHazard, IRaceEntityView
    {
        public enum State { Idle, Warn, Fly }
        public readonly Vector3 target, cannonPos, muzzle; public readonly float R, period, phase, warn, flight; public readonly int side;
        public State state = State.Idle, prev = State.Idle; public float tt; public Vector3 ball;
        public int fired, impacts, hits; readonly int id;

        public CannonShotHazard(HazardDef def, Race race)
        {
            var tr = race.track; var fr = tr.FrameAt(def.s);
            R = def.Num("radius", 3f); period = def.Num("period", 7f); phase = def.Num("phase", 0f); warn = def.Num("warn", 1.3f); flight = def.Num("flight", 0.65f);
            target = tr.PointAt(fr, (def.lat != 0f ? def.lat : 0.4f) * fr.hw, 0.06f);
            side = Mathf.RoundToInt(def.Num("side", 1f));
            var cp = tr.PointAt(fr, side * (fr.corridor + 8f), 0f); cp.y = Mathf.Max(target.y - 1.0f, 0.3f);
            cannonPos = cp; muzzle = new Vector3(cp.x, cp.y + 1.9f, cp.z);
            id = 200000 + Mathf.RoundToInt(def.s);
        }

        public void Update(float dt, Race race)
        {
            prev = state;
            if (race.phase == RacePhase.Countdown) { state = State.Idle; return; }
            tt = Hazards.Wrap(race.time + phase, period);
            state = tt >= period - flight ? State.Fly : tt >= period - flight - warn ? State.Warn : State.Idle;
            if (prev == State.Warn && state == State.Fly) fired++;                         // fire: muzzle smoke (view)
            if (state == State.Fly)
            {
                float u = (tt - (period - flight)) / flight;
                ball = Vector3.Lerp(muzzle, target, u); ball.y += Mathf.Sin(u * Mathf.PI) * 9f;
            }
            if (prev == State.Fly && state != State.Fly)                                  // impact
            {
                impacts++;
                var ks = race.karts;
                for (int i = 0; i < ks.Count; i++)
                    if (Hazards.Near(ks[i], target, R, 3f)) { if (ks[i].Hit("spin", 1.0f, -1f, "cannonball")) { ks[i].Launch(5f); hits++; } }
            }
        }

        public void Dangers(List<Danger> o) { if (state != State.Idle) o.Add(new Danger { x = target.x, z = target.z, r = R + 0.8f, id = id, blindScale = 1f }); }

        // ---------------------------------------------------------------- view
        GameObject group, cannon, ring, disc, ballGo; Material ringMat, discMat, ballMat; Mesh cannonMesh, ringMesh, discMesh, ballMesh; int seenFired, seenImpacts;

        public void Attach(RaceView view)
        {
            group = new GameObject("cannonShot"); group.transform.SetParent(view.root, false);
            cannonMesh = Hazards.ThemeModel(view.race, "cannon", "cannon");
            if (cannonMesh != null)
            {
                cannon = MeshUtil.Make("cannon", group.transform, cannonMesh, DWMaterials.Lit(false, false), true, false);
                cannon.transform.SetPositionAndRotation(cannonPos, Quaternion.Euler(0f, Mathf.Atan2(target.x - cannonPos.x, target.z - cannonPos.z) * Mathf.Rad2Deg, 0f));
                cannon.transform.localScale = Vector3.one * 1.7f;
            }
            ringMesh = Hazards.DiscMesh(R, 28, R * 0.78f, "cannonRing"); discMesh = Hazards.DiscMesh(R * 0.78f, 24, 0f, "cannonDisc");
            ringMat = Hazards.Overlay(false, -4f); Hazards.SetTint(ringMat, 0xff3a2a, 0f); discMat = Hazards.Overlay(false, -4f); Hazards.SetTint(discMat, 0xff5a3a, 0f);
            var at = target + new Vector3(0f, 0.05f, 0f);
            ring = MeshUtil.Make("ring", group.transform, ringMesh, ringMat, false, false); ring.transform.position = at;
            disc = MeshUtil.Make("disc", group.transform, discMesh, discMat, false, false); disc.transform.position = at;
            var bm = new Mesher(); bm.Sphere(0.62f, 0x1c1c22, default(Xf), 10, 8); ballMesh = bm.Build("ball");
            ballMat = DWMaterials.New(DWMaterials.UnlitShader, "cannonBall");
            ballGo = MeshUtil.Make("ball", group.transform, ballMesh, ballMat, false, false); ballGo.SetActive(false);
            seenFired = fired; seenImpacts = impacts;
        }

        public void UpdateVisual(float alpha, float dt, RaceView view)
        {
            if (group == null) return;
            float w = state == State.Warn ? Mathf.Clamp01((tt - (period - flight - warn)) / warn) : state == State.Fly ? 1f : 0f;
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.realtimeSinceStartup * 1000f * 0.025f);
            Hazards.SetTint(ringMat, 0xff3a2a, state == State.Idle ? 0f : 0.35f + 0.55f * pulse);
            Hazards.SetTint(discMat, 0xff5a3a, state == State.Idle ? 0f : 0.12f + 0.3f * w);
            ring.SetActive(state != State.Idle); disc.SetActive(state != State.Idle);
            ring.transform.localScale = Vector3.one * (state == State.Warn ? 1.35f - 0.35f * w : 1f);
            ballGo.SetActive(state == State.Fly); if (state == State.Fly) ballGo.transform.position = ball;
            var fx = view.particles;
            if (fired != seenFired)
            {
                seenFired = fired;
                for (int n = 0; n < 14; n++) fx.Emit(false, muzzle, new Vector3((Fx.Rand() - 0.5f) * 4f, 1f + Fx.Rand() * 2f, (Fx.Rand() - 0.5f) * 4f), 0.9f, 0.8f, 3f, 0xdadada, 0x9a9a9a, 0.6f, 0f, 0f, 1.2f);
            }
            if (state == State.Fly) fx.Emit(false, ball, new Vector3(0f, 0.2f, 0f), 0.5f, 0.5f, 1.0f, 0xcfcfcf, 0x8a8a8a, 0.4f, 0f);
            if (impacts != seenImpacts)
            {
                seenImpacts = impacts;
                for (int n = 0; n < 26; n++)
                {
                    float a = Fx.Rand() * 6.28f, sp = 2f + Fx.Rand() * 7f; bool smoke = n % 3 != 0;
                    fx.Emit(!smoke, new Vector3(target.x, target.y + 0.2f, target.z), new Vector3(Mathf.Cos(a) * sp, 3f + Fx.Rand() * 6f, Mathf.Sin(a) * sp), 0.7f, 0.7f, smoke ? 2.4f : 0.2f,
                        smoke ? 0xe9d6a0 : 0xffd060, smoke ? 0xcdb98a : 0xff6a20, 0.7f, 0f, 8f, 0.6f);
                }
            }
        }

        public void Dispose()
        {
            if (group != null) Object.Destroy(group);
            foreach (var o in new Object[] { ringMat, discMat, ballMat, cannonMesh, ringMesh, discMesh, ballMesh }) if (o != null) Object.Destroy(o);
        }
    }
}
