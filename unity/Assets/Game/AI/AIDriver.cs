// AIDriver: writes into kart.control every sim step. Used for the 7 rivals and for the player's autopilot.
// Port of src/ai/AIDriver.js.
//   var ai = new AIDriver(kart, race, new AiOptions { difficulty = "normal", rubber = true });
//   ai.Update(dt)          // call once per sim step before kart.Update
// Behaviour: pure pursuit on a racing line (track.profile.offset), speed from track.profile.speed (pre-braked),
// drifts long corners, dodges karts ahead/alongside, recovers when stuck, mild rubber-banding.
//
// UNITY SPACE NOTE: headings increase to the right, so the two places where the web code steers by an angle error flip sign
// (forward: steer = +err * 2.4; reversing: steer = -d * 2). Curvature (+ = left), lat (+ = right) and drift directions are semantic and unchanged.
//
// ITEM EXTENSION POINTS (milestone 3): Race.items (IItemSystem) may return an IItemAI from AiFor(kart, ai); it supplies situational item use
// (DecideItem), ability use (DecideAbility) and a steering hint (SteerHint: chase item boxes / dodge traps). Without it the AI fires a held
// item on a random timer.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public sealed class AiOptions
    {
        public string difficulty; public float skill = -1f; public float lineBias = float.NaN; public bool rubber = true; public int seed = int.MinValue;
    }

    /// <summary>Per-kart item brain supplied by the items system.</summary>
    public interface IItemAI
    {
        bool DecideItem(float dt);
        bool DecideAbility(float dt);
        /// <summary>Optional steering hint: target lateral offset (metres from centre, + right) blended in with weight w (0..1). Return false for none.</summary>
        bool SteerHint(float dt, out float lat, out float w);
    }

    /// <summary>A circle hazards publish into race.dangers for the AI to steer around. id &lt; 0 = derive a key from the position.</summary>
    public struct Danger { public float x, z, r; public int id; public float blindScale; }

    public sealed class AIDriver
    {
        public readonly Kart kart; public readonly Race race; public readonly Track track;
        public readonly AiTune diff; readonly Rng rng;
        public float skill, lineBias, speedMul = 1f; public bool rubber, enabled = true;
        public float driftAppetite;
        float avoid, avoidTimer, stuckTimer, reverseTimer, driftCool, driftHold; int driftDir; float exitT; bool exiting;
        float itemTimer, itemDelay, mistakeTimer, mistakeOff, mistakeFor, startPress;
        IItemAI itemAI; bool itemAIResolved;
        struct HzSeen { public bool miss; public float t, last; }
        readonly Dictionary<int, HzSeen> hz = new Dictionary<int, HzSeen>();

        public AIDriver(Kart kart, Race race, AiOptions opts = null)
        {
            if (opts == null) opts = new AiOptions();
            this.kart = kart; this.race = race; track = race.track;
            diff = Cfg.AI.Get(opts.difficulty);
            rng = new Rng(opts.seed != int.MinValue ? opts.seed : kart.index * 7919 + 13);
            skill = opts.skill >= 0f ? opts.skill : (float)(0.93 + rng.Next() * 0.07);
            lineBias = !float.IsNaN(opts.lineBias) ? opts.lineBias : (float)((rng.Next() - 0.5) * 0.5);
            rubber = opts.rubber;
            driftAppetite = (float)(diff.drift * (0.75 + rng.Next() * 0.25));
            itemDelay = RollItemDelay();
            mistakeTimer = (float)(1 + rng.Next() * 6);
            startPress = RollStartPress();
        }

        float RollItemDelay() { return (float)(diff.itemDelayMin + rng.Next() * (diff.itemDelayMax - diff.itemDelayMin)); }
        float RollStartPress()
        {
            // seconds before GO at which the AI presses throttle; inside (0, 0.28) = perfect start boost
            double r = rng.Next();
            if (r < 0.45 * (1 - diff.mistake * 4)) return (float)(0.05 + rng.Next() * 0.2);
            if (r < 0.8) return (float)(0.3 + rng.Next() * 0.25);
            return (float)(-0.15 - rng.Next() * 0.25);                    // late
        }

        IItemAI ItemAI
        {
            get
            {
                if (!itemAIResolved && race.items != null) { itemAI = race.items.AiFor(kart, this); itemAIResolved = true; }
                return itemAI;
            }
        }

        /// <summary>Items agent hook: return true to fire the held item this step.</summary>
        public bool DecideItem(Kart k, float dt)
        {
            var ia = ItemAI;
            if (ia != null) return ia.DecideItem(dt);                    // situational item use scaled by difficulty
            itemTimer += dt;
            if (itemTimer < itemDelay) return false;
            itemTimer = 0f; itemDelay = RollItemDelay();
            return true;
        }

        public void Update(float dt)
        {
            var k = kart; var c = k.control; var P = track.profile; int N = track.N; float ds = track.ds; var q = k.q;
            c.useItem = false; c.ability = false; c.lookBack = false;

            // ---- countdown
            if (race.phase == RacePhase.Countdown)
            {
                c.steer = 0f; c.brake = 0f; c.drift = false;
                c.throttle = race.cdRemaining <= startPress ? 1f : 0f;
                return;
            }
            if (!k.controllable) { c.steer = 0f; c.throttle = 0f; c.brake = 0f; c.drift = false; return; }

            int i = q.index; float speed = k.vF;

            // ---- stuck recovery (reverse out, then drive on)
            if (reverseTimer > 0f)
            {
                reverseTimer -= dt;
                float th = Mathf.Atan2(q.tangent.x, q.tangent.z), d = MathX.AngleDiff(th, k.heading);
                c.throttle = 0f; c.brake = 1f; c.drift = false;
                c.steer = MathX.Clamp(-d * 2f, -1f, 1f);                  // reversing flips steering (Unity: heading + = right), so -d rotates heading toward the track
                if (reverseTimer <= 0f) stuckTimer = 0f;
                return;
            }
            if (race.phase == RacePhase.Racing && Mathf.Abs(speed) < 1.5f && !k.finished)
            {
                stuckTimer += dt;
                if (stuckTimer > 1.0f) { reverseTimer = 0.9f; stuckTimer = 0f; }
            }
            else stuckTimer = Mathf.Max(0f, stuckTimer - dt);

            // ---- target on the racing line
            float look = MathX.Clamp(5.5f + Mathf.Abs(speed) * 0.3f, 6f, 17f);
            int ti = (i + Mathf.RoundToInt(look / ds)) % N;
            float hw = track.hw[ti];
            mistakeTimer -= dt;
            if (mistakeTimer <= 0f)
            {
                if (rng.Next() < diff.mistake * 3) { mistakeFor = (float)(0.6 + rng.Next() * 0.6); mistakeOff = (float)((rng.Next() - 0.5) * hw * 0.9); }
                mistakeTimer = (float)(2 + rng.Next() * 4);
            }
            if (mistakeFor > 0f) mistakeFor -= dt; else mistakeOff = 0f;
            Avoidance(dt, k, hw);
            float off = P.offset[ti] * skill + lineBias * hw * 0.5f + avoid + mistakeOff;
            var ia = ItemAI;
            float hintLat, hintW;
            if (ia != null && ia.SteerHint(dt, out hintLat, out hintW)) off += (hintLat - off) * hintW;     // chase item boxes, dodge traps, weave when blinded
            off = MathX.Clamp(off, -(hw - 2.0f), hw - 2.0f);
            float tx = track.px[ti] + track.rx[ti] * off, tz = track.pz[ti] + track.rz[ti] * off;
            float desired = Mathf.Atan2(tx - k.pos.x, tz - k.pos.z);
            float err = MathX.AngleDiff(desired, k.heading);

            // ---- drifting
            float kapAhead = AvgCurv(i, 6, 20);
            float kapNow = P.curvature[(i + Mathf.RoundToInt(5f / ds)) % N];
            driftCool -= dt;
            if (!k.drifting)
            {
                if (driftCool <= 0f && Mathf.Abs(kapAhead) > 0.046f - 0.012f * driftAppetite && speed > 15f && k.grounded && Mathf.Abs(err) < 0.5f)
                {
                    driftDir = kapAhead < 0f ? 1 : -1;      // right turn has negative curvature
                    driftHold = 0.2f;
                }
                else driftDir = 0;
            }
            bool wantDrift = false;
            if (k.drifting)
            {
                bool same = Mathf.Sign(kapNow) == -k.driftDir;
                wantDrift = !(Mathf.Abs(kapNow) < 0.028f || !same) || k.driftTime < 0.5f;
                if ((q.lateral - off) * k.driftDir > 1.5f && k.driftTime > 0.3f) wantDrift = false;   // cutting inside: bail out, grip back
                // unwind the slide before releasing (otherwise the kart cuts inside and the mini-turbo drives it into the wall)
                float slipD = -Mathf.Atan2(k.vS, Mathf.Max(k.vF, 1f)) * k.driftDir;
                exiting = false;
                if (!wantDrift && slipD > 0.13f && exitT < 1.0f && k.driftTime > 0.3f) { exitT += dt; wantDrift = true; exiting = true; }
                if (!wantDrift) { driftCool = 1.2f; exitT = 0f; }
            }
            else if (driftDir != 0) wantDrift = true;

            // ---- steering
            float steer;
            if (k.drifting || (driftDir != 0 && wantDrift))
            {
                int d = k.drifting ? k.driftDir : driftDir;
                // feed-forward: pick the drift "mix" that makes the path match the corner, then correct from the lateral error
                float v = Mathf.Max(speed, 5f);
                float turnEff = k.stats.turn * (0.38f + 0.62f * Mathf.Min(1f, v / 6f)) * (1f - 0.4f * Mathf.Min(1.15f, v / k.stats.maxSpeed));
                float mixT = MathX.Clamp(Mathf.Abs(v * kapNow) / (turnEff * Cfg.KartTune.driftYawScale) * 1.05f, 0.1f, 1.45f);
                float latErr = off - q.lateral;
                steer = k.drifting ? d * (mixT - 0.7f) / 0.65f + MathX.Clamp(latErr * 0.2f, -0.8f, 0.8f) : d * 0.9f;
                if (exiting) steer = -d;
            }
            else steer = MathX.Clamp(err * 2.4f, -1f, 1f);

            // ---- speed
            float vt = P.speed[i] * Mathf.Sqrt(k.stats.turn / 2.55f) * skill * diff.corner;
            if (k.drifting) vt *= 1.12f;
            float cap = k.stats.maxSpeed * diff.speed;
            vt = Mathf.Min(vt, cap * 1.08f);
            Rubber(k);
            float over = speed - vt;
            float throttle = over < 1.0f ? 1f : 0f;
            float brake = over > 3f ? MathX.Clamp((over - 3f) / 8f, 0.35f, 1f) : 0f;
            if (k.drifting) { brake = 0f; throttle = 1f; }
            if (Mathf.Abs(err) > 1.2f && speed > 8f) { brake = Mathf.Max(brake, 0.5f); throttle = 0f; }

            c.steer = steer; c.throttle = throttle; c.brake = brake; c.drift = wantDrift;
            if (k.heldItem != null && DecideItem(k, dt)) c.useItem = true;
            if (!k.abilityUsed && ia != null && ia.DecideAbility(dt)) c.ability = true;
        }

        float AvgCurv(int i, int from, int to)
        {
            var P = track.profile; int N = track.N; float ds = track.ds;
            float s = 0; int n = 0;
            for (int d = from; d <= to; d += 3) { s += P.curvature[(i + Mathf.RoundToInt(d / ds)) % N]; n++; }
            return s / n;
        }

        void Avoidance(float dt, Kart k, float hw)
        {
            avoidTimer -= dt;
            if (avoidTimer > 0f) return;
            avoidTimer = 0.12f;
            float target = 0f;
            var f = k.forward; var r = k.right;
            var karts = race.karts;
            for (int n = 0; n < karts.Count; n++)
            {
                var o = karts[n];
                if (o == k || o.respawnT >= 0f) continue;
                float dx = o.pos.x - k.pos.x, dz = o.pos.z - k.pos.z;
                float fwd = dx * f.x + dz * f.z, lat = dx * r.x + dz * r.z;
                if (fwd > -2.5f && fwd < 15f && Mathf.Abs(lat) < 2.8f && Mathf.Abs(o.pos.y - k.pos.y) < 3f)    // (not for karts on the other level of a bridge crossing)
                {
                    int dir = lat > 0.3f ? -1 : lat < -0.3f ? 1 : (k.index % 2 != 0 ? 1 : -1);
                    float room = dir > 0 ? hw - 2f - k.q.lateral : hw - 2f + k.q.lateral;
                    target = dir * Mathf.Min(3.2f, Mathf.Max(0f, room)) * (1f - Mathf.Abs(fwd) / 18f);
                    if (Mathf.Abs(target) < 0.3f) target = -dir * 2f;
                    break;
                }
            }
            // hazard circles published by track hazards (race.dangers): steer around them like a slow kart
            if (target == 0f && race.dangers != null)
            {
                for (int n = 0; n < race.dangers.Count; n++)
                {
                    var d = race.dangers[n];
                    float dx = d.x - k.pos.x, dz = d.z - k.pos.z;
                    float fwd = dx * f.x + dz * f.z, lat = dx * r.x + dz * r.z;
                    if (fwd < 30f && fwd > -1f && HazardMissed(d, fwd)) continue;
                    if (fwd > -1f && fwd < 24f && Mathf.Abs(lat) < d.r + 1.4f)
                    {
                        int dir = lat > 0.3f ? -1 : lat < -0.3f ? 1 : (k.index % 2 != 0 ? 1 : -1);
                        float room = dir > 0 ? hw - 2f - k.q.lateral : hw - 2f + k.q.lateral;
                        target = dir * Mathf.Min(d.r + 1.5f, Mathf.Max(0f, room)) * (1f - Mathf.Max(0f, fwd) / 28f);
                        if (Mathf.Abs(target) < 0.3f) target = -dir * 1.5f;
                        break;
                    }
                }
            }
            avoid += (target - avoid) * 0.6f;
        }

        /// <summary>Per approach, a rival may simply not notice a hazard (so geysers / cannons / penguins now and then catch the AI too). Decided once per hazard visit.</summary>
        bool HazardMissed(Danger d, float fwd)
        {
            int key = d.id >= 0 ? d.id : Mathf.RoundToInt(d.x / 4f) * 7919 + Mathf.RoundToInt(d.z / 4f);
            HzSeen e; bool have = hz.TryGetValue(key, out e);
            if (!have || (e.last - fwd > 40f || race.time - e.t > 6f))      // new visit (the hazard is far behind again / long ago)
            {
                float bs = d.blindScale > 0f ? d.blindScale : 1f;
                e = new HzSeen { miss = rng.Next() < diff.hazardBlind * bs, t = race.time, last = fwd };
            }
            e.last = fwd; e.t = race.time; hz[key] = e;
            return e.miss;
        }

        void Rubber(Kart k)
        {
            float mul = 1f;
            if (rubber && race.humanLeadRef != null)
            {
                float gap = (k.racer != null ? k.racer.dist : 0f) - race.humanLeadRef.dist;     // + means AI ahead of the human
                mul = 1f - MathX.Clamp(gap / 120f, -1f, 1f) * diff.rubber;
            }
            speedMul += (mul - speedMul) * 0.05f;
            k.speedScale = diff.speed * skill * speedMul;
        }
    }
}
