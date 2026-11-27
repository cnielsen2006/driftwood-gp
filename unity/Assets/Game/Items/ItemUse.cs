// What each item / driver ability does when used (ports of src/items/<id>.js and src/items/abilities/<id>.js). Plain C# (see ItemSystem).
//   ItemUse.UseItem(sys, kart, held, backward) -> false when the item could not be used (it stays in the slot)
//   ItemUse.UseAbility(sys, kart, abilityId)   -> false when it could not be used (e.g. no target for the parrot)
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static class ItemUse
    {
        public const float StormTime = 4f, InkTime = 4.5f, GhostTime = 4.5f, OverclockTime = 4.5f, JellyRadius = 16f, FoghornRadius = 22f, CoinRadius = 48f, StealRadius = 45f;
        static float R() { return ItemSystem.R(); }

        public static bool UseItem(ItemSystem sys, Kart kart, HeldItem held, bool backward)
        {
            switch (held.id)
            {
                case "chili": Chili(sys, kart); return true;
                case "coconut": Coconut(sys, kart, backward); return true;
                case "gull": return Gull(sys, kart);
                case "crab": Crab(sys, kart); return true;
                case "slick": Slick(sys, kart); return true;
                case "bubble": Bubble(sys, kart); return true;
                case "jelly": Jelly(sys, kart); return true;
                case "storm": Storm(sys, kart); return true;
                case "triple": Triple(sys, kart); return true;
                case "anchor": return Anchor(sys, kart);
            }
            kart.heldItem = null; return false;
        }

        public static bool UseAbility(ItemSystem sys, Kart kart, string id)
        {
            switch (id)
            {
                case "overclock": Overclock(sys, kart); return true;
                case "foghorn": Foghorn(sys, kart); return true;
                case "big_wave": BigWave(sys, kart); return true;
                case "ink_cloud": InkCloud(sys, kart); return true;
                case "magnet": Magnet(sys, kart); return true;
                case "hot_pie": HotPie(sys, kart); return true;
                case "ghost_run": GhostRun(sys, kart); return true;
                case "parrot": return Parrot(sys, kart);
            }
            return false;
        }

        // ------------------------------------------------------------------ chili / triple
        public static void FlameBurst(ItemSystem sys, Kart kart, int n = 18)
        {
            if (sys.fx == null) return;
            var f = kart.forward; var p = kart.pos;
            for (int i = 0; i < n; i++)
                sys.Emit(true, p.x - f.x * 1.2f + (R() - 0.5f) * 0.8f, p.y + 0.5f + R() * 0.4f, p.z - f.z * 1.2f + (R() - 0.5f) * 0.8f,
                    -f.x * (6f + R() * 8f) + (R() - 0.5f) * 2f, R() * 2f, -f.z * (6f + R() * 8f) + (R() - 0.5f) * 2f, 0.4f + R() * 0.25f, 0.8f, 0.15f, 0xffe27a, 0xff3a10, 1f, 0f);
        }

        static void Chili(ItemSystem sys, Kart kart)
        {
            kart.ApplyBoost(1.0f, 2.0f, "item", true);
            FlameBurst(sys, kart, 20);
            sys.ShakeFor(kart, 0.18f);
        }

        static void Triple(ItemSystem sys, Kart kart)
        {
            kart.ApplyBoost(0.75f, 1.0f, "item", true);
            FlameBurst(sys, kart, 12);
        }

        // ------------------------------------------------------------------ coconut / pie
        /// <summary>Launch a projectile from the kart (web coconut.js launch()). dirAngle in Unity heading convention (+ = right).</summary>
        public static ProjectileEntity Launch(ItemSystem sys, Kart kart, bool backward, float dirAngle, float speed, string kind, string itemId, bool pie, int bounces, float radius, HitSpec hit, TrailSpec trail)
        {
            float sgn = backward ? -1f : 1f, a = kart.heading + dirAngle + (backward ? Mathf.PI : 0f);
            float dx = Mathf.Sin(a), dz = Mathf.Cos(a);
            var f = kart.forward;
            var pos = new Vector3(kart.pos.x + f.x * 2.3f * sgn, kart.pos.y + 0.6f, kart.pos.z + f.z * 2.3f * sgn);
            var p = new ProjectileEntity(sys, kart, kind, itemId, pos, dx, dz, speed + (backward ? 0f : Mathf.Max(0f, kart.vF) * 0.25f), bounces, radius, hit, trail, pie);
            sys.Add(p);
            return p;
        }

        static void Coconut(ItemSystem sys, Kart kart, bool backward)
        {
            Launch(sys, kart, backward, 0f, 56f, "coconut", "coconut", false, 2, 0.55f, new HitSpec("spin", 1.4f),
                new TrailSpec { has = true, add = false, color0 = 0xd8c9a8, color1 = 0xb9a98a, size = 0.3f });
            sys.race.Sfx(kart, "fire_shot", 0.9f);
            if (sys.fx == null) return;
            var f = kart.forward; float s = backward ? -1f : 1f;
            for (int i = 0; i < 8; i++)
                sys.Emit(true, kart.pos.x + f.x * 2.2f * s, kart.pos.y + 0.7f, kart.pos.z + f.z * 2.2f * s, f.x * s * (4f + R() * 6f) + (R() - 0.5f) * 3f, R() * 2f, f.z * s * (4f + R() * 6f) + (R() - 0.5f) * 3f, 0.25f, 0.5f, 0.1f, 0xfff0b0, 0xff9a30, 1f, 0f);
        }

        // ------------------------------------------------------------------ gull / parrot
        /// <summary>Gull: the racer directly ahead (or the nearest rival if leading). Parrot (preferLeader): the leader, or the one behind if we lead.</summary>
        public static Kart PickHomingTarget(ItemSystem sys, Kart kart, bool preferLeader)
        {
            if (preferLeader)
            {
                var lead = sys.Leader();
                if (lead != null && lead != kart) return lead;
                return sys.KartBehind(kart);
            }
            var ahead = sys.KartAhead(kart);
            if (ahead != null) return ahead;
            var rv = new List<RivalInfo>(); sys.Rivals(kart, 400f, rv);
            Kart best = null; float bd = float.MaxValue;
            for (int i = 0; i < rv.Count; i++) { float d = Mathf.Abs(rv[i].ds); if (d < bd) { bd = d; best = rv[i].kart; } }
            return best;
        }

        static bool Gull(ItemSystem sys, Kart kart)
        {
            var target = PickHomingTarget(sys, kart, false);
            if (target == null) return false;
            sys.Add(new HomerEntity(sys, kart, target, "gull", new HitSpec("stun", 1.4f), 47f, 0xffffff, 0xcfd8e6));
            sys.race.Sfx(kart, "bird", 0.9f);
            if (target.isPlayer) sys.race.Sfx(target, "bird", 0.9f);
            return true;
        }

        static bool Parrot(ItemSystem sys, Kart kart)
        {
            var target = PickHomingTarget(sys, kart, true);
            if (target == null) return false;
            sys.Add(new HomerEntity(sys, kart, target, "parrot", new HitSpec("stun", 1.5f), 52f, 0x3ecf5b, 0xe63946));
            sys.race.Sfx(kart, "bird", 1f);
            if (target.isPlayer) sys.race.Sfx(target, "bird", 0.9f);
            return true;
        }

        // ------------------------------------------------------------------ traps
        static void Crab(ItemSystem sys, Kart kart)
        {
            var f = kart.forward;
            var pos = new Vector3(kart.pos.x - f.x * 2.9f, kart.pos.y, kart.pos.z - f.z * 2.9f);
            sys.Add(new TrapEntity(sys, kart, pos, "crab", 1.35f, 30f, new HitSpec("stun", 1.5f), 0.55f, false));
            sys.race.Sfx(kart, "drop_trap", 0.9f);
            if (sys.fx == null) return;
            for (int i = 0; i < 8; i++) sys.Emit(false, pos.x, pos.y + 0.2f, pos.z, (R() - 0.5f) * 4f, 1f + R() * 2f, (R() - 0.5f) * 4f, 0.6f, 0.5f, 1.6f, 0xe9d6a0, 0xd9c48c, 0.5f, 0f, 0f, 2f);
        }

        static void Slick(ItemSystem sys, Kart kart)
        {
            var f = kart.forward;
            var pos = new Vector3(kart.pos.x - f.x * 3.3f, kart.pos.y, kart.pos.z - f.z * 3.3f);
            sys.Add(new TrapEntity(sys, kart, pos, "slick", 2.1f, 30f, new HitSpec("slide", 2.6f, -1f, 0.6f), 0.5f, true));
            sys.race.Sfx(kart, "drop_trap", 0.9f);
            sys.Add(new RingEntity(pos.x, pos.y + 0.2f, pos.z, 0xffe066, 0.5f, 3.2f, 0.35f));
        }

        // ------------------------------------------------------------------ bubble
        static void Bubble(ItemSystem sys, Kart kart)
        {
            kart.Shield(8f);
            sys.race.Sfx(kart, "shield_up", 1f);
            var p = kart.pos;
            sys.Add(new RingEntity(p.x, p.y + 0.15f, p.z, 0x9be9ff, 1f, 4.5f, 0.5f));
            if (sys.fx == null) return;
            for (int i = 0; i < 18; i++)
            {
                float a = R() * 6.28f;
                sys.Emit(true, p.x + Mathf.Cos(a) * 2f, p.y + 0.3f, p.z + Mathf.Sin(a) * 2f, -Mathf.Cos(a) * 2f, 2f + R() * 2f, -Mathf.Sin(a) * 2f, 0.6f, 0.3f, 0.08f, 0xffffff, 0x7fe3ff, 1f, 0f);
            }
        }

        // ------------------------------------------------------------------ jelly
        static void Jelly(ItemSystem sys, Kart kart)
        {
            var p = kart.pos;
            sys.Add(new JellyPopEntity(kart));        // the jellyfish pops up over the kart, pulses, then discharges
            sys.race.Sfx(kart, "zap", 1f);
            sys.Add(new DomeEntity(p.x, p.y + 1f, p.z, 0xff7ad9, 1f, JellyRadius, 0.5f, 0.4f) { follow = kart });
            sys.Add(new DomeEntity(p.x, p.y + 1f, p.z, 0xfff3a0, 0.5f, JellyRadius * 0.8f, 0.35f, 0.35f) { follow = kart });
            sys.Add(new RingEntity(p.x, p.y + 0.2f, p.z, 0xffee70, 1f, JellyRadius, 0.5f));
            sys.Add(new RingEntity(p.x, p.y + 0.25f, p.z, 0xff7ad9, 1f, JellyRadius * 0.7f, 0.4f));
            if (sys.fx != null)
                for (int i = 0; i < 40; i++)
                {
                    float a = R() * 6.28f, sp = 6f + R() * 10f;
                    sys.Emit(true, p.x, p.y + 1f, p.z, Mathf.Cos(a) * sp, R() * 4f, Mathf.Sin(a) * sp, 0.5f, 0.4f, 0.06f, 0xfff3a0, 0xff7ad9, 1f, 0f, 0f, 1.5f);
                }
            sys.ShakeFor(kart, 0.3f);
            var ks = sys.race.karts;
            for (int n = 0; n < ks.Count; n++)
            {
                var k = ks[n];
                if (k == kart || k.respawnT >= 0f) continue;
                float dx = k.pos.x - p.x, dz = k.pos.z - p.z;
                if (dx * dx + dz * dz > JellyRadius * JellyRadius || Mathf.Abs(k.pos.y - p.y) > 5f) continue;
                // lightning to the victim even if the shield eats the hit
                sys.Add(new BoltEntity(kart, 1.4f, k, 0.9f, 0.4f));
                if (sys.Hit(k, "stun", 0.8f, -1f, kart, "jelly", 0.9f))
                {
                    k.Hit("slow", 2.6f, 0.55f, null, true);
                    sys.race.Sfx(k, "zap", 0.7f);
                    if (sys.fx != null)
                        for (int i = 0; i < 18; i++)
                            sys.Emit(true, k.pos.x + (R() - 0.5f) * 1.4f, k.pos.y + 0.3f + R() * 1.2f, k.pos.z + (R() - 0.5f) * 1.4f, (R() - 0.5f) * 4f, 2f + R() * 3f, (R() - 0.5f) * 4f, 0.45f, 0.3f, 0.05f, 0xffffff, 0xffe14d, 1f, 0f, 8f);
                }
            }
        }

        // ------------------------------------------------------------------ storm
        static void Storm(ItemSystem sys, Kart kart)
        {
            var p = kart.pos; var f = kart.forward;
            sys.race.Sfx(kart, "whoosh", 1f);
            sys.Add(new RingEntity(p.x, p.y + 0.2f, p.z, 0xe9c577, 1f, 12f, 0.6f) { additive = false, opacity = 0.6f });
            if (sys.fx != null)
            {
                float baseAng = Mathf.Atan2(f.x, f.z);
                for (int i = 0; i < 70; i++)       // a rolling wall of sand blown forward
                {
                    float spread = (R() - 0.5f) * 1.6f, sp = 18f + R() * 18f, ang = baseAng + spread;
                    sys.Emit(false, p.x + f.x * 1.5f, p.y + 0.4f + R() * 1.8f, p.z + f.z * 1.5f, Mathf.Sin(ang) * sp, R() * 2f, Mathf.Cos(ang) * sp, 0.9f, 0.8f, 3.2f, 0xecc97f, 0xc79a4a, 0.75f, 0f, 0f, 1.3f);
                }
            }
            float myDist = kart.racer != null ? kart.racer.dist : 0f;
            var rs = sys.race.racers;
            for (int n = 0; n < rs.Count; n++)
            {
                var r = rs[n]; var k = r.kart;
                if (k == kart || r.dist <= myDist) continue;
                if (sys.Hit(k, "slow", StormTime, 0.68f, kart, "storm"))
                {
                    sys.S(k).blind = StormTime;
                    sys.Add(new SwirlEntity(k, StormTime, 0xe9c577, 0xc79a4a, 70f, false));
                    sys.race.Sfx(k, "whoosh", 0.7f);
                }
            }
        }

        // ------------------------------------------------------------------ anchor
        static bool Anchor(ItemSystem sys, Kart kart)
        {
            var target = sys.Leader();                 // the leader; if that is us, the best-placed rival
            if (target == null || target == kart) { target = null; foreach (var r in sys.race.order) if (r.kart != kart) { target = r.kart; break; } }
            if (target == null) return false;
            sys.Add(new AnchorEntity(sys, kart, target));
            sys.race.Sfx(kart, "whoosh", 0.7f);
            if (target.isPlayer) sys.race.Sfx(target, "horn", 0.5f);
            return true;
        }

        // ================================================================== abilities
        static void Overclock(ItemSystem sys, Kart kart)
        {
            kart.ApplyBoost(1.25f, OverclockTime, "ability", true);
            sys.race.Sfx(kart, "whoosh", 1f);
            FlameBurst(sys, kart, 34);
            var p = kart.pos;
            sys.Add(new RingEntity(p.x, p.y + 0.2f, p.z, 0xff8a1a, 1f, 7f, 0.5f));
            sys.Add(new SparksEntity(kart, OverclockTime));      // sparks swirl around the kart while the burn lasts
            sys.ShakeFor(kart, 0.25f);
        }

        static void Foghorn(ItemSystem sys, Kart kart)
        {
            var p = kart.pos;
            sys.race.Sfx(kart, "horn", 1f);
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                sys.Add(new TimerEntity(i * 0.11f, s =>
                {
                    s.Add(new RingEntity(kart.pos.x, kart.pos.y + 0.3f, kart.pos.z, idx % 2 == 1 ? 0x9bd0ff : 0xffffff, 1f, FoghornRadius, 0.55f));
                    s.Add(new DomeEntity(kart.pos.x, kart.pos.y + 1f, kart.pos.z, 0xbfe0ff, 1.5f, FoghornRadius * 0.75f, 0.45f, 0.18f));
                }));
            }
            sys.ShakeFor(kart, 0.5f);
            if (sys.fx != null)
                for (int i = 0; i < 30; i++)
                {
                    float a = R() * 6.28f, sp = 10f + R() * 14f;
                    sys.Emit(true, p.x, p.y + 1f, p.z, Mathf.Cos(a) * sp, R() * 3f, Mathf.Sin(a) * sp, 0.45f, 0.5f, 0.1f, 0xffffff, 0x7fb8ff, 0.9f, 0f, 0f, 1.5f);
                }
            var ks = sys.race.karts;
            for (int n = 0; n < ks.Count; n++)
            {
                var k = ks[n];
                if (k == kart || k.respawnT >= 0f) continue;
                float dx = k.pos.x - p.x, dz = k.pos.z - p.z;
                if (dx * dx + dz * dz > FoghornRadius * FoghornRadius || Mathf.Abs(k.pos.y - p.y) > 5f) continue;
                sys.Hit(k, "spin", 1.5f, -1f, kart, "foghorn");
            }
        }

        static void BigWave(ItemSystem sys, Kart kart)
        {
            kart.ApplyBoost(0.95f, 2.4f, "ability", true);
            sys.race.Sfx(kart, "wave", 1f);
            sys.Add(new WaveEntity(sys, kart));
            sys.ShakeFor(kart, 0.3f);
        }

        static void InkCloud(ItemSystem sys, Kart kart)
        {
            var p = kart.pos; var f = kart.forward;
            sys.race.Sfx(kart, "ink", 1f);
            sys.Add(new DomeEntity(p.x + f.x * 2f, p.y + 1f, p.z + f.z * 2f, 0x2a1a55, 0.6f, 7f, 0.7f, 0.6f) { additive = false });
            sys.Add(new RingEntity(p.x, p.y + 0.2f, p.z, 0x7a4cff, 1f, 9f, 0.5f));
            if (sys.fx != null)
            {
                float baseAng = Mathf.Atan2(f.x, f.z);
                for (int i = 0; i < 70; i++)
                {
                    float spread = (R() - 0.5f) * 1.8f, sp = 12f + R() * 20f, ang = baseAng + spread;
                    sys.Emit(false, p.x + f.x * 1.5f, p.y + 0.6f + R() * 1.5f, p.z + f.z * 1.5f, Mathf.Sin(ang) * sp, R() * 3f, Mathf.Cos(ang) * sp, 1.0f, 0.8f, 3.4f, 0x3a2870, 0x120a2a, 0.9f, 0f, 0f, 1.4f);
                }
            }
            float myDist = kart.racer != null ? kart.racer.dist : 0f;
            var rs = sys.race.racers;
            for (int n = 0; n < rs.Count; n++)
            {
                var r = rs[n]; var k = r.kart;
                if (k == kart || r.dist <= myDist || k.ghosted || k.respawnT >= 0f) continue;
                sys.S(k).ink = InkTime;
                sys.Add(new SwirlEntity(k, InkTime, 0x3a2870, 0x120a2a, 55f, true));
                sys.race.Sfx(k, "ink", 0.7f);
                sys.stats.hits++;
                // ink applies no kart status, but still reports through 'item:hit' for the HUD / stats
                Events.Bus.Emit("item:hit", new EvData { race = sys.race, target = k, kart = k, racer = k.racer, sourceKart = kart, item = "ink_cloud", type = "ink" });
            }
        }

        static void Magnet(ItemSystem sys, Kart kart)
        {
            var race = sys.race; var p = kart.pos;
            race.Sfx(kart, "magnet", 1f);
            sys.Add(new RingEntity(p.x, p.y + 0.3f, p.z, 0xff4a5a, 1f, 14f, 0.6f));
            sys.Add(new RingEntity(p.x, p.y + 0.4f, p.z, 0x4a7aff, 14f, 1f, 0.6f));
            int pulled = 0;                           // coins (only the human's kart banks coins)
            if (kart.isPlayer && kart.racer != null)
            {
                var coins = race.track.coins;
                for (int i = 0; i < coins.Count; i++)
                {
                    if (race.coinState[i] == 0) continue;
                    var c = coins[i].pos; float dx = c.x - p.x, dz = c.z - p.z;
                    if (dx * dx + dz * dz > CoinRadius * CoinRadius) continue;
                    race.coinState[i] = 0; race.coinsLeft--; kart.racer.coins += Cfg.Race.coinValue; pulled++;
                    sys.Add(new CoinPullEntity(c, kart, Mathf.Sqrt(dx * dx + dz * dz) / 120f));
                }
            }
            // steal an item: nearest rival holding one (prefer the ones ahead)
            Kart best = null; float bd = 1e9f; float myDist = kart.racer != null ? kart.racer.dist : 0f;
            var rs = race.racers;
            for (int n = 0; n < rs.Count; n++)
            {
                var r = rs[n]; var k = r.kart;
                if (k == kart || k.heldItem == null || k.ghosted || k.respawnT >= 0f) continue;
                float d = Mathf.Sqrt((k.pos.x - p.x) * (k.pos.x - p.x) + (k.pos.z - p.z) * (k.pos.z - p.z)) + (r.dist > myDist ? 0f : 10f);
                if (d < StealRadius && d < bd) { bd = d; best = k; }
            }
            string stolen = null;
            if (best != null)
            {
                stolen = best.heldItem.id; int uses = best.heldItem.uses;
                best.heldItem = null;
                sys.Add(new BoltEntity(best, 1.2f, kart, 1.2f, 0.5f, 0xffffff, 0xff5a6a, 0.45f, 0.35f));
                if (sys.fx != null)
                    for (int i = 0; i < 18; i++)
                        sys.Emit(true, best.pos.x, best.pos.y + 1f, best.pos.z, (kart.pos.x - best.pos.x) * 1.2f + (R() - 0.5f) * 5f, 2f + R() * 3f, (kart.pos.z - best.pos.z) * 1.2f + (R() - 0.5f) * 5f, 0.5f, 0.4f, 0.08f, 0xff8a8a, 0x4a7aff, 1f, 0f);
                sys.GiveItem(kart, stolen, uses);
                Events.Bus.Emit("item:hit", new EvData { race = race, target = best, kart = best, racer = best.racer, sourceKart = kart, item = "magnet", type = "steal", name = stolen });
            }
            sys.lastMagnet = stolen; sys.lastMagnetPulled = pulled;
        }

        static void HotPie(ItemSystem sys, Kart kart)
        {
            float[] fan = { -0.2f, 0f, 0.2f };
            for (int i = 0; i < fan.Length; i++)
            {
                float a = -fan[i];                    // web angle (+ = left) -> Unity heading (+ = right)
                sys.Later(i * 0.12f, s =>
                {
                    if (kart.respawnT >= 0f) return;
                    Launch(s, kart, false, a, 50f, "pie", "hot_pie", true, 1, 0.7f, new HitSpec("spin", 1.3f),
                        new TrailSpec { has = true, add = true, color0 = 0xffd27a, color1 = 0xe0562a, size = 0.38f, a0 = 0.8f, life = 0.35f });
                    s.race.Sfx(kart, "fire_shot", 0.7f);
                });
            }
            if (sys.fx == null) return;
            var p = kart.pos;
            for (int i = 0; i < 12; i++) sys.Emit(true, p.x, p.y + 1.2f, p.z, (R() - 0.5f) * 5f, 2f + R() * 3f, (R() - 0.5f) * 5f, 0.5f, 0.4f, 0.06f, 0xffe9a0, 0xe0782a, 1f, 0f, 6f);
        }

        static void GhostRun(ItemSystem sys, Kart kart)
        {
            var S = sys.S(kart);
            S.ghost = GhostTime; kart.ghosted = true; kart.intangible = true;
            sys.race.Sfx(kart, "ghost", 1f);
            var p = kart.pos;
            sys.Add(new RingEntity(p.x, p.y + 0.2f, p.z, 0xc8d8ff, 1f, 6f, 0.5f));
            sys.Add(new GhostAuraEntity(kart));
        }
    }
}
