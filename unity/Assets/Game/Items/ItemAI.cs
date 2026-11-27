// ItemAI: item / ability decisions and item-aware steering for AIDriver-controlled karts (rivals and the player's autopilot). Port of src/items/ai.js.
//
//   var ai = sys.AiFor(kart, aiDriver)      (AIDriver resolves it through Race.items.AiFor)
//   ai.DecideItem(dt)     -> true: fire the held item this step (may also set the fire-backwards flag)
//   ai.DecideAbility(dt)  -> true: fire the driver's ability this step
//   ai.SteerHint(dt, out lat, out w)  -> lateral target (metres from the centreline, + right) and blend weight 0..1, or false
// Difficulty scales reaction delay (AiTune.itemDelayMin/Max), aggression (how readily it fires) and awareness (how often it notices boxes / traps).
// No allocations in steady state (lists are reused; per-trap / per-row memories are dictionaries that only grow with new traps).
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class ItemAI : IItemAI
    {
        struct Level { public float aggr, aware, aim; public Level(float a, float w, float m) { aggr = a; aware = w; aim = m; } }
        static readonly Level Junior = new Level(0.25f, 0.06f, 3.2f), Easy = new Level(0.45f, 0.12f, 3.0f), Normal = new Level(0.75f, 0.55f, 2.5f), Hard = new Level(1.0f, 0.92f, 2.1f);
        struct RowSeen { public bool go; public int pass; }

        readonly ItemSystem sys; readonly Kart kart; readonly AIDriver driver; readonly Level L; public readonly string name;
        readonly Rng rng; readonly AiTune diff;
        float heldFor, delay = 1f, cool, think, scanT, abilityThink = 1f, noise; HeldItem lastHeld;
        readonly List<RivalInfo> rv = new List<RivalInfo>();
        readonly Dictionary<TrapEntity, bool> seen = new Dictionary<TrapEntity, bool>();
        readonly Dictionary<int, RowSeen> rowSeen = new Dictionary<int, RowSeen>();
        readonly List<Threat> threats = new List<Threat>();

        public ItemAI(ItemSystem sys, Kart kart, AIDriver driver)
        {
            this.sys = sys; this.kart = kart; this.driver = driver; diff = driver != null ? driver.diff : Cfg.AI.normal;
            name = diff == Cfg.AI.junior ? "junior" : diff == Cfg.AI.easy ? "easy" : diff == Cfg.AI.hard ? "hard" : "normal";
            L = name == "junior" ? Junior : name == "easy" ? Easy : name == "hard" ? Hard : Normal;
            rng = new Rng(kart.index * 7907 + 31);
            noise = (float)(rng.Next() * 6);
            // (the extra roll happens only on levels with mercy, so the other levels keep the web game's random sequence)
            if (diff.mercy > 0f) abilityMercy = rng.Next() < diff.mercy;
        }

        // ------------------------------------------------------------------ mercy (junior): do not attack the human player
        bool merciful, abilityMercy;

        /// <summary>Would firing this item now plausibly hit a human player? (uses the last Scan)</summary>
        bool HumanAtRisk(string id)
        {
            for (int i = 0; i < rv.Count; i++)
            {
                var r = rv[i]; if (!r.kart.isPlayer) continue;
                switch (id)
                {
                    case "coconut": if (sys.S(kart).fireBack ? (r.ds < 0f && r.ds > -45f) : (r.ds > 0f && r.ds < 90f)) return true; break;
                    case "gull": if (sys.KartAhead(kart) == r.kart) return true; break;
                    case "crab": case "slick": if (r.ds < 0f && r.ds > -45f) return true; break;
                    case "jelly": if (r.d < 20f) return true; break;
                    case "storm": if (r.ds > 0f) return true; break;
                    case "anchor": if (sys.IsLeading(r.kart)) return true; break;
                }
            }
            if (id == "anchor" || id == "storm")       // these reach beyond the scan range
            {
                var karts = sys.race.karts;
                for (int i = 0; i < karts.Count; i++)
                {
                    var o = karts[i]; if (!o.isPlayer || o == kart || o.racer == null || kart.racer == null) continue;
                    if (id == "anchor" ? sys.IsLeading(o) : o.racer.position < kart.racer.position) return true;
                }
            }
            return false;
        }

        bool HumanNear()
        {
            for (int i = 0; i < rv.Count; i++) if (rv[i].kart.isPlayer) return true;
            return false;
        }

        public void ClearMemory() { rowSeen.Clear(); seen.Clear(); }

        float RollDelay() { return (float)(diff.itemDelayMin + rng.Next() * (diff.itemDelayMax - diff.itemDelayMin)); }

        void Scan(float dt)
        {
            scanT -= dt;
            if (scanT > 0f) return;
            scanT = 0.15f;
            sys.Rivals(kart, 140f, rv);
        }

        /// <summary>Max absolute curvature over the next ~35 m: &lt; 0.02 counts as a straight.</summary>
        float Curve()
        {
            var tr = sys.track; var P = tr.profile; int N = tr.N; float ds = tr.ds; int i = kart.q.index; float m = 0f;
            for (int d = 4; d <= 36; d += 4) m = Mathf.Max(m, Mathf.Abs(P.curvature[(i + Mathf.RoundToInt(d / ds)) % N]));
            return m;
        }
        bool Straight() { return Curve() < 0.02f && kart.grounded && !kart.drifting; }

        float Progress()
        {
            var r = kart.racer; var race = sys.race;
            return MathX.Clamp((r != null ? r.dist : 0f) / Mathf.Max(1f, race.laps * sys.track.length), 0f, 1f);
        }

        // ------------------------------------------------------------------ items
        public bool DecideItem(float dt)
        {
            var k = kart; var held = k.heldItem;
            if (held == null) { heldFor = 0f; lastHeld = null; return false; }
            if (held != lastHeld) { lastHeld = held; heldFor = 0f; delay = RollDelay(); cool = 0f; think = 0f; merciful = diff.mercy > 0f && rng.Next() < diff.mercy; }
            heldFor += dt; cool -= dt; think -= dt;
            if (heldFor < delay || cool > 0f || think > 0f) return false;
            if (!k.controllable || sys.race.phase == RacePhase.Countdown) return false;
            think = 0.18f;
            Scan(0.2f);
            if (!Want(held)) return false;
            if (merciful && HumanAtRisk(held.id)) return false;         // junior: keep it for another rival
            if (rng.Next() > 0.35 + 0.65 * L.aggr) return false;        // hesitation: easy AI often lets a good moment slip
            cool = held.id == "triple" ? 1.5f : 0.5f;
            return true;
        }

        bool Want(HeldItem held)
        {
            var k = kart; var def = ItemData.ById(held.id); string id = held.id;
            float t = heldFor; bool lead = sys.IsLeading(k);
            bool late = t > def.ai.holdMax * (1.35f - 0.45f * L.aggr);
            float aim = L.aim;
            int aheadN = 0, behindN = 0;
            for (int i = 0; i < rv.Count; i++) { float ds = rv[i].ds; if (ds > 3f && ds < 140f) aheadN++; else if (ds < -3f && ds > -140f) behindN++; }
            var S = sys.S(k);
            switch (id)
            {
                case "chili":
                case "triple":
                    if (k.boosting && k.boostTime > 0.4f) return false;
                    if (id == "triple" && held.uses < held.max && !Straight() && !late) return false;
                    return Straight() || (late && k.grounded);
                case "coconut":
                    {
                        bool fwd = false, back = false, near70 = false;
                        for (int i = 0; i < rv.Count; i++)
                        {
                            var r = rv[i]; if (r.ds > 3f && r.ds < 140f)
                            {
                                if (r.ds > 6f && r.ds < 55f && Mathf.Abs(r.lat) < aim) fwd = true;
                                if (r.ds < 70f) near70 = true;
                            }
                            else if (r.ds < -3f && r.ds > -140f && -r.ds > 5f && -r.ds < 32f && Mathf.Abs(r.lat) < aim - 0.4f) back = true;
                        }
                        if (fwd && Curve() < 0.03f) { S.fireBack = false; S.fireBackSet = true; return true; }
                        if (back && L.aggr > 0.7f && Curve() < 0.03f) { S.fireBack = true; S.fireBackSet = true; return true; }
                        S.fireBack = false; S.fireBackSet = true;
                        return late && near70;
                    }
                case "gull": return sys.KartAhead(k) != null && (aheadN > 0 || late);
                case "crab":
                case "slick":
                    {
                        for (int i = 0; i < rv.Count; i++) { var r = rv[i]; if (r.ds < -3f && r.ds > -140f && -r.ds > 3f && -r.ds < 30f && Mathf.Abs(r.lat) < 8f) return true; }
                        return !lead && late;
                    }
                case "bubble":
                    {
                        int n = sys.ThreatsFor(k, threats);
                        for (int i = 0; i < n; i++) { var th = threats[i]; if (th.kind == "anchor" ? th.time < 1.4f : th.dist < 70f) return true; }
                        if (L.aware > 0.4f)
                            for (int i = 0; i < sys.traps.Count; i++)
                            {
                                var tp = sys.traps[i];
                                if (tp.owner != k && Mathf.Abs(sys.track.DeltaS(tp.s, k.q.s)) < 12f && Mathf.Abs(tp.lat - k.q.lateral) < 3.5f) return true;
                            }
                        if (lead && t > 4f && L.aggr > 0.7f) { for (int i = 0; i < rv.Count; i++) { var r = rv[i]; if (r.ds < -3f && r.ds > -140f && -r.ds < 18f) return true; } }   // leaders: pre-empt a chaser
                        return late;
                    }
                case "jelly":
                    {
                        int near = 0; for (int i = 0; i < rv.Count; i++) if (rv[i].d < 14f) near++;
                        return near >= (L.aggr > 0.9f ? 1 : 2) || (late && near >= 1);
                    }
                case "storm": return aheadN >= 2 || (aheadN >= 1 && late) || (L.aggr > 0.9f && aheadN >= 1 && t > 3f);
                case "anchor": return !lead;
            }
            return true;
        }

        // ------------------------------------------------------------------ abilities
        public bool DecideAbility(float dt)
        {
            var k = kart;
            if (k.abilityUsed || !sys.abilitiesEnabled || !k.controllable || sys.race.phase != RacePhase.Racing || sys.race.time < 5f) return false;
            abilityThink -= dt;
            if (abilityThink > 0f) return false;
            abilityThink = 0.4f;
            var def = ItemData.AbilityOfDriver(k.driverDef); if (def == null) return false;
            Scan(0.2f);
            bool lead = sys.IsLeading(k); float prog = Progress();
            bool late = prog > 0.5f + (1f - L.aggr) * 0.3f;
            int aheadN = 0, near = 0; bool ahead6to80 = false, ahead6to55 = false, heldNear = false;
            for (int i = 0; i < rv.Count; i++)
            {
                var r = rv[i];
                if (r.ds > 3f && r.ds < 140f)
                {
                    aheadN++;
                    if (r.ds > 6f && r.ds < 80f) ahead6to80 = true;
                    if (r.ds > 6f && r.ds < 55f && Mathf.Abs(r.lat) < 4f) ahead6to55 = true;
                }
                if (r.d < 20f) near++;
                if (r.d < 42f && r.kart.heldItem != null) heldNear = true;
            }
            bool ok = false;
            switch (def.id)
            {
                case "overclock": ok = Straight() && (!lead || late) && (prog > 0.12f || !lead); break;
                case "foghorn": ok = near >= (L.aggr > 0.9f ? 1 : 2) || (late && near >= 1); break;
                case "big_wave": ok = ahead6to80 && Curve() < 0.03f && (aheadN >= 2 || late); break;
                case "ink_cloud": ok = aheadN >= 2 || (late && aheadN >= 1); break;
                case "magnet": ok = heldNear || (late && prog > 0.8f); break;
                case "hot_pie": ok = ahead6to55 && Curve() < 0.03f; break;
                case "ghost_run":
                    {
                        int n = sys.ThreatsFor(k, threats); bool th = false;
                        for (int i = 0; i < n; i++) if (threats[i].kind != "anchor" || threats[i].time < 1.3f) { th = true; break; }
                        ok = th || (late && near >= 2) || (prog > 0.85f && !lead);
                        break;
                    }
                case "parrot": ok = !lead && late; break;
            }
            if (!ok && prog > 0.9f) ok = true;                                // use it or lose it on the final stretch
            if (!ok) return false;
            if (abilityMercy && def.id != "overclock" && def.id != "ghost_run" && HumanNear()) return false;   // junior: no attack abilities around the player
            return rng.Next() < 0.4 + 0.6 * L.aggr;
        }

        // ------------------------------------------------------------------ steering hints
        /// <summary>Lateral target (+ weight) to chase item boxes when empty-handed, dodge visible traps, and wobble when blinded.</summary>
        public bool SteerHint(float dt, out float lat, out float w)
        {
            var k = kart; var tr = sys.track; var S = sys.S(k); var q = k.q;
            noise += dt;
            bool has = false; lat = 0f; w = 0f;
            // traps ahead
            TrapEntity best = null; float bd = 1e9f;
            for (int n = 0; n < sys.traps.Count; n++)
            {
                var tp = sys.traps[n];
                if (tp.state != TrapState.Live) continue;
                float ds = tr.DeltaS(tp.s, q.s);
                if (ds < 1.5f || ds > 34f) continue;
                bool sn; if (!seen.TryGetValue(tp, out sn)) { sn = rng.Next() < L.aware; if (seen.Count > 48) PruneSeen(); seen[tp] = sn; }
                if (!sn || (tp.owner == k && tp.t < 2f)) continue;
                float need = tp.radius + 2.0f;
                if (Mathf.Abs(tp.lat - q.lateral) > need + 1.2f) continue;
                if (ds < bd) { bd = ds; best = tp; }
            }
            if (best != null)
            {
                float room = q.halfWidth - 2.2f, side = q.lateral >= best.lat ? 1f : -1f;
                float want = best.lat + side * (best.radius + 2.2f);
                if (Mathf.Abs(want) > room) want = best.lat - side * (best.radius + 2.2f);
                lat = MathX.Clamp(want, -room, room); w = 1f; has = true;
            }
            else if (!S.rolling && k.heldItem == null && L.aware > 0.1f)
            {
                // item boxes ahead
                ItemBoxState pick = null; float pd = 1e9f; var boxes = sys.boxes;
                int pass = Mathf.FloorToInt((k.racer != null ? k.racer.dist : 0f) / tr.length);
                for (int i = 0; i < boxes.Count; i++)
                {
                    var b = boxes[i]; if (!b.active) continue;
                    float ds = tr.DeltaS(b.s, q.s);
                    if (ds < 5f || ds > 55f) continue;
                    RowSeen rs; if (!rowSeen.TryGetValue(b.row, out rs) || rs.pass != pass) { rs = new RowSeen { go = rng.Next() < L.aware, pass = pass }; rowSeen[b.row] = rs; }
                    if (!rs.go) continue;
                    float cost = Mathf.Abs(b.lat - q.lateral) * 2.2f + ds * 0.25f;
                    if (cost < pd) { pd = cost; pick = b; }
                }
                if (pick != null && Mathf.Abs(pick.lat - q.lateral) < 8f) { lat = pick.lat; w = 0.9f; has = true; }
            }
            // blinded (sandstorm / ink): weave randomly
            if (S.blind > 0f || S.ink > 0f)
            {
                float wob = Mathf.Sin(noise * 2.7f) * 3.2f + Mathf.Sin(noise * 5.1f) * 1.5f;
                if (!has) { lat = q.lateral + wob; w = 0.55f; has = true; } else lat += wob * 0.3f;
            }
            return has;
        }

        static readonly List<TrapEntity> pruneBuf = new List<TrapEntity>();
        void PruneSeen()
        {
            pruneBuf.Clear();
            foreach (var kv in seen) if (kv.Key.state != TrapState.Live) pruneBuf.Add(kv.Key);
            for (int i = 0; i < pruneBuf.Count; i++) seen.Remove(pruneBuf[i]);
            pruneBuf.Clear();
        }
    }
}
