// City theme, part 4: Decorate. Runs CityTheme.Plan (the pure layout) and turns it into a few merged, chunked meshes:
//   city_ground  sidewalks behind the barriers (cut at side-street mouths and under decks, split half-way where two parts of the lap run close), side-street
//                asphalt and their sidewalks                                                   (lit, receives shadows)
//   city_marks   crosswalks, stop lines, centre / edge lines of the side streets, the mortar lines of `brick` sections (polygon offset, no z-fighting)
//   city_lit     buildings, parks, grandstands, the closures (water-filled barriers, tyre stacks, ROAD CLOSED, traffic lights, street-name signs), parked cars,
//                side-street lamps, sponsor banner arches, concrete piers under elevated sections                     (casts shadows)
//   city_glass   window glass (specular)                         city_skyline  the infill blocks and the ring of tall blocks on the horizon (no shadows)
// Banner arches: every `banner` placement, else one over the middle of the longest straight (none within 60 m after a ramp, whose arch would be raised).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class CityTheme
    {
        static void Decorate(DecorateContext ctx)
        {
            var track = ctx.track; var field = ctx.field; var group = ctx.group;
            var D = TrackExtra.Get<CityDef>(track.def.extra, "city") ?? new CityDef();
            var plan = Plan(track, D, track.def.scenery.seed, track.def.scenery.placements, TrackProps.Footprints(track, 1.5f));
            var lit = new Mesher { crease = 0f }; var glass = new Mesher { crease = 0f }; var ground = new Mesher { crease = 0f }; var marks = new Mesher { crease = 0f }; var sky = new Mesher { crease = 0f };
            var lc = new LotCtx { trees = new[] { BuildStreetTree(0), BuildStreetTree(1), BuildStreetTree(2) }, bench = BuildBench(), lamp = BuildStreetlight() };
            Mesher barrier = BuildWaterBarrier(), tyres = BuildTyreStack(), closed = BuildRoadClosedSign(), light = BuildTrafficLight(); var cars = new Mesher[6]; for (int k = 0; k < cars.Length; k++) cars[k] = BuildCar(k);
            Action<Mesher, Mesher, Vector3, float, float> put = (dst, src, p, yaw, sc) => dst.AppendTransformed(src, Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f), Vector3.one * sc), Color.white);
            float setback = plan.setback;

            // ---- sidewalks (both sides, the whole lap)
            const float STEP = 1.5f; int M = Mathf.Max(8, Mathf.RoundToInt(track.length / STEP));
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 pi = Vector3.zero, po = Vector3.zero; bool has = false;
                for (int j = 0; j <= M; j++)
                {
                    float s = track.length * j / M; var fr = track.FrameAt(s); int i = fr.index;
                    bool skip = track.pierW[i] > 0.5f || track.gapFlag[i] != 0;
                    foreach (var st in plan.streets) if (st.side == side && Mathf.Abs(track.DeltaS(s, st.s)) < st.width * 0.5f + st.walk) skip = true;
                    if (skip) { has = false; continue; }
                    float y = track.HeightAt(fr, side * fr.hw) + SidewalkUp, lat0 = fr.corridor + WallThick - 0.05f, w = setback + 0.05f;
                    for (int k = 0; k < 4; k++)       // keep to this part of the lap: where another stretch is nearer, stop half-way
                    {
                        var q = fr.pos + fr.r * side * (lat0 + w);
                        if (!field.grid.Nearest(q.x, q.z, 60f) || Mathf.Abs(track.DeltaS(field.grid.i * track.ds, s)) < 40f) break;
                        w *= 0.6f;
                    }
                    Vector3 a = fr.pos + fr.r * side * lat0, b = fr.pos + fr.r * side * (lat0 + w); a.y = b.y = y;
                    if (has)
                    {
                        int col = ((j >> 1) & 1) == 0 ? 0xbebbb3 : 0xb5b2aa;
                        ground.Quad(pi, po, a, b, col, Vector3.up);
                        ground.Quad(po, po + Vector3.down * 0.6f, b, b + Vector3.down * 0.6f, 0x9c9992, fr.r * side);      // kerb face where no building stands
                    }
                    pi = a; po = b; has = true;
                }
            }

            // ---- `brick` sections: mortar lines across the road
            foreach (var sec in track.def.sections)
            {
                if (sec.style != "brick") continue;
                for (float s = sec.from; s < sec.to; s += 0.32f)
                {
                    var fr = track.FrameAt(s); var f = new Vector3(fr.f.x, 0f, fr.f.z).normalized * 0.025f;
                    Vector3 a = track.PointAt(fr, -fr.hw, 0.01f), b = track.PointAt(fr, fr.hw, 0.01f);
                    marks.Quad(a - f, b - f, a + f, b + f, 0xd9c7b4, Vector3.up);
                }
            }

            // ---- side streets: asphalt, sidewalks, markings, the closure at the barrier, parked cars, lamps
            int si = 0;
            foreach (var st in plan.streets)
            {
                si++;
                var dir3 = new Vector3(st.dir.x, 0f, st.dir.y); var perp = new Vector3(st.dir.y, 0f, -st.dir.x); var m0 = new Vector3(st.mouth.x, 0f, st.mouth.y);
                float half = st.width * 0.5f; var fr = track.FrameAt(st.s); float y0 = track.HeightAt(fr, st.side * fr.hw);
                Func<float, float> Y = u => { var p = m0 + dir3 * u; return MathX.Lerp(y0, field.Height(p.x, p.z) + 0.25f, MathX.Smoothstep(4f, 20f, u)); };     // the road's edge level at the mouth, then the ground
                const int SEG = 6;
                for (int k = 0; k < SEG; k++)
                {
                    float u0 = st.length * k / SEG, u1 = st.length * (k + 1) / SEG, ya = Y(u0) + 0.005f, yb = Y(u1) + 0.005f;
                    Vector3 A = m0 + dir3 * u0, B = m0 + dir3 * u1; A.y = ya; B.y = yb;
                    ground.Quad(A - perp * half, A + perp * half, B - perp * half, B + perp * half, 0x45474c, Vector3.up);
                    foreach (int fl in new[] { -1, 1 })
                    {
                        Vector3 i0 = A + perp * fl * half, i1 = B + perp * fl * half, o0 = A + perp * fl * (half + st.walk), o1 = B + perp * fl * (half + st.walk);
                        i0.y = o0.y = ya + SidewalkUp + 0.04f; i1.y = o1.y = yb + SidewalkUp + 0.04f;
                        ground.Quad(i0, o0, i1, o1, 0xbab7af, Vector3.up); ground.Quad(i0, i0 + Vector3.down * 0.2f, i1, i1 + Vector3.down * 0.2f, 0x9c9992, -perp * fl);
                    }
                }
                Func<float, float, Vector3> P = (u, v) => { var p = m0 + dir3 * u + perp * v; p.y = Y(u) + 0.02f; return p; };
                // crosswalk along the main road's sidewalk line, stop line, centre double yellow, parking-lane edge lines
                float cw0 = 0.5f, cw1 = WallThick + setback;
                for (float v = -half + 0.5f; v < half - 0.3f; v += 1.1f) marks.Quad(P(cw0, v), P(cw0, v + 0.55f), P(cw1, v), P(cw1, v + 0.55f), 0xf2f2ec, Vector3.up);
                float us = cw1 + 0.9f; marks.Quad(P(us, 0.1f), P(us, half - 0.2f), P(us + 0.45f, 0.1f), P(us + 0.45f, half - 0.2f), 0xf2f2ec, Vector3.up);
                foreach (float v in new[] { -0.2f, 0.08f }) marks.Quad(P(us, v), P(us, v + 0.12f), P(st.length, v), P(st.length, v + 0.12f), 0xf2c230, Vector3.up);
                foreach (float v in new[] { -half + 2.3f, half - 2.42f }) marks.Quad(P(us + 4f, v), P(us + 4f, v + 0.12f), P(st.length, v), P(st.length, v + 0.12f), 0xe8e8e2, Vector3.up);
                // closure: a row of water-filled barriers across the street, tyre stacks at the corners, the ROAD CLOSED barricade
                float ub = cw1 + 2.4f, yawIn = Mathf.Atan2(-dir3.x, -dir3.z);
                for (float v = -half + 2f; v <= half - 1.9f; v += 4.1f) put(lit, barrier, P(ub, v) + Vector3.down * 0.02f, yawIn, 1f);
                foreach (int fl in new[] { -1, 1 }) { put(lit, tyres, P(1.3f, fl * (half - 1.9f)), yawIn + 0.3f * fl, 1f); put(lit, tyres, P(2.4f, fl * (half - 1.2f)), yawIn - 0.2f * fl, 1f); }
                put(lit, closed, P(ub + 2.2f, (Hash(st.s, 5) - 0.5f) * 2f), yawIn, 1f);
                // a traffic light on each corner (one facing the track, one the side street) and a street-name sign readable from the track
                put(lit, light, P(cw1 - 0.6f, half + st.walk * 0.55f) + Vector3.up * SidewalkUp, yawIn, 1f);
                put(lit, light, P(cw1 - 0.6f, -half - st.walk * 0.55f) + Vector3.up * SidewalkUp, yawIn + Mathf.PI, 1f);
                put(lit, BuildStreetSign(StreetNames[(int)(Hash(st.s, st.side, track.def.scenery.seed) * StreetNames.Length) % StreetNames.Length]), P(cw1 - 0.4f, -half - st.walk * 0.45f) + Vector3.up * SidewalkUp + dir3 * -1.4f, yawIn, 1f);
                // parked cars along both kerbs, lamps along both sidewalks
                foreach (int fl in new[] { -1, 1 })
                {
                    for (float u = us + 6f; u < st.length - 3f; u += 6.3f)
                    {
                        float hh = Hash(u, st.s + fl, 9); if (hh < 0.28f) continue;
                        put(lit, cars[(int)(hh * 97f) % cars.Length], P(u, fl * (half - 1.25f)) - Vector3.up * 0.02f, Mathf.Atan2(dir3.x, dir3.z) + (fl > 0 ? Mathf.PI : 0f) + (hh - 0.5f) * 0.06f, 1f);
                    }
                    for (float u = 14f + 6f * fl; u < st.length - 4f; u += 22f) put(lit, lc.lamp, P(u, fl * (half + st.walk - 0.5f)) + Vector3.up * (SidewalkUp + 0.04f), Mathf.Atan2(-perp.x * fl, -perp.z * fl), 1f);
                }
            }

            // ---- the intersections seen from the race: zebra crossings across the race road on both sides of every closed side street, and a mast-arm signal
            //      reaching over the road from the far corner (heads 6+ m up, facing the karts; none within 60 m after a ramp)
            var head = new Mesher { crease = 0f }; PrSignalHead(head, 0f, 0f, 0f);
            foreach (float cs in plan.crossS)
            {
                var fr = track.FrameAt(cs); float span = 11f * 0.5f + 2.5f - 1.7f;
                foreach (float off in new[] { -span, span })
                {
                    var f2 = track.FrameAt(cs + off); var fw = new Vector3(f2.f.x, 0f, f2.f.z).normalized;
                    for (float l = -f2.hw + 0.9f; l < f2.hw - 0.7f; l += 1.15f)
                    {
                        Vector3 c0 = track.PointAt(f2, l, 0.012f), c1 = track.PointAt(f2, l + 0.6f, 0.012f);
                        marks.Quad(c0 - fw * 1.5f, c1 - fw * 1.5f, c0 + fw * 1.5f, c1 + fw * 1.5f, 0xf2f2ec, Vector3.up);
                    }
                }
                bool rampNear = false; foreach (var r in track.ramps) { float dd = track.DeltaS(cs, r.s0); if (dd > -5f && dd < 60f) rampNear = true; }
                if (rampNear) continue;
                CityStreet st = null; foreach (var x in plan.streets) if (x.s == cs && (st == null || x.side > 0)) st = x;
                var dir3 = new Vector3(st.dir.x, 0f, st.dir.y); var perp = new Vector3(st.dir.y, 0f, -st.dir.x); var fwd = new Vector3(fr.f.x, 0f, fr.f.z).normalized;
                float fl = Vector3.Dot(perp, fwd) >= 0f ? 1f : -1f, yRoad = track.HeightAt(fr, 0f);
                var pole = new Vector3(st.mouth.x, 0f, st.mouth.y) + dir3 * 0.7f + perp * fl * (st.width * 0.5f + st.walk * 0.45f); pole.y = yRoad + SidewalkUp;
                float armY = yRoad + 7.0f, reach = fr.corridor + WallThick + 0.7f + fr.hw * 0.1f; var tip = pole - dir3 * reach; tip.y = armY;
                lit.Tube(pole + Vector3.down * 0.4f, new Vector3(pole.x, armY + 0.5f, pole.z), 0.17f, 0.12f, 6, 0x4a5058);
                lit.Tube(new Vector3(pole.x, armY, pole.z), tip, 0.1f, 0.06f, 4, 0x4a5058);
                lit.Tube(new Vector3(pole.x, armY + 0.45f, pole.z), new Vector3(pole.x, armY, pole.z) - dir3 * reach * 0.45f, 0.04f, 0.04f, 4, 0x4a5058);
                float yawHead = Mathf.Atan2(-fwd.x, -fwd.z);
                foreach (float k in new[] { 0.45f, 0.75f, 0.98f }) put(lit, head, Vector3.Lerp(new Vector3(pole.x, armY, pole.z), tip, k) + Vector3.down * 0.62f, yawHead, 1f);
                var blade = BuildStreetSign(StreetNames[(int)(Hash(cs, 7, track.def.scenery.seed) * StreetNames.Length) % StreetNames.Length], false);
                put(lit, blade, Vector3.Lerp(new Vector3(pole.x, armY, pole.z), tip, 0.22f) + Vector3.down * 3.45f, yawHead, 1f);
            }

            // ---- buildings, parks, grandstands
            var tmp = new Mesher { crease = 0f }; var tmpG = new Mesher { crease = 0f };
            foreach (var lot in plan.lots)
            {
                if (lot.row == 4)        // infill: skyline detail, no shadows
                {
                    float gy = field.Height(lot.box.c.x, lot.box.c.y); tmp.Clear(); tmpG.Clear(); Filler(tmp, tmpG, lot.w, lot.d, lot.h, lot.variant, 1.5f, true);
                    var M5 = Matrix4x4.TRS(new Vector3(lot.box.c.x, gy, lot.box.c.y), Quaternion.Euler(0f, lot.box.yaw * Mathf.Rad2Deg, 0f), Vector3.one);
                    sky.AppendTransformed(tmp, M5, Color.white); sky.AppendTransformed(tmpG, M5, Color.white); continue;
                }
                float baseY;
                if (lot.row == 0 || lot.row == 3) { var fr = track.FrameAt(lot.s); baseY = track.HeightAt(fr, lot.side * fr.hw) + SidewalkUp; }
                else baseY = field.Height(lot.box.c.x, lot.box.c.y) + 0.35f;
                float gmin = baseY; foreach (var cn in new[] { lot.box.Local(-lot.box.hw, -lot.box.hd), lot.box.Local(lot.box.hw, -lot.box.hd), lot.box.Local(-lot.box.hw, lot.box.hd), lot.box.Local(lot.box.hw, lot.box.hd) }) gmin = Mathf.Min(gmin, field.Height(cn.x, cn.y));
                lc.local.Clear(); lc.localGlass.Clear();
                LotBuild(lot, lc, Mathf.Max(0.6f, baseY - gmin + 0.6f));
                var M4 = Matrix4x4.TRS(new Vector3(lot.box.c.x, baseY, lot.box.c.y), Quaternion.Euler(0f, lot.box.yaw * Mathf.Rad2Deg, 0f), Vector3.one);
                float tnt = 0.95f + 0.1f * Hash(lot.variant, 3);
                lit.AppendTransformed(lc.local, M4, new Color(tnt, tnt, tnt, 1f)); glass.AppendTransformed(lc.localGlass, M4, Color.white);
            }

            // ---- sponsor banner arches over the road
            var bannerS = new List<float>();
            float latDummy;
            foreach (var p in track.def.scenery.placements) if (p.kind == "banner") bannerS.Add(p.hasAt ? NearestS(track, new Vector2(-p.atX, p.atZ), out latDummy) : track.WrapS(p.s));
            if (bannerS.Count == 0) { float bs = LongestStraightMid(track); if (bs >= 0f) bannerS.Add(bs); }
            int bi = 0;
            foreach (float bs in bannerS)
            {
                var fr = track.FrameAt(bs); float clear = 7f;
                foreach (var r in track.ramps) { float dd = track.DeltaS(bs, r.s0); if (dd > -2f && dd < 60f) clear = 9.5f; }
                int sv = track.def.scenery.seed + bi++; if (Sponsors[((sv % Sponsors.Length) + Sponsors.Length) % Sponsors.Length] == "DRIFTWOOD GP") sv++;      // the start gantry already says it
                put(lit, BuildBannerArch(fr.corridor + 1.1f, clear, sv), new Vector3(fr.pos.x, track.HeightAt(fr, 0f), fr.pos.z), Mathf.Atan2(fr.f.x, fr.f.z), 1f);
            }

            // ---- concrete piers under elevated sections (overpasses)
            for (float s = 0f; s < track.length; s += 16f)
            {
                var fr = track.FrameAt(s); int i = fr.index; if (track.pierW[i] < 0.9f || track.gapFlag[i] != 0) continue;
                float top = fr.pos.y - 1.05f, yaw = Mathf.Atan2(fr.f.x, fr.f.z);
                foreach (float sg in new[] { -1f, 1f })
                {
                    var p = fr.pos + fr.r * sg * Mathf.Max(1.5f, fr.hw - 2f); float g = field.Height(p.x, p.z) - 0.5f; if (top - g < 1f) continue;
                    lit.Box(1.3f, top - g, 1.3f, 0xbcb8af, new Xf { x = p.x, y = (top + g) * 0.5f, z = p.z, ry = yaw });
                }
                lit.Box(fr.hw * 2f, 0.8f, 1.6f, 0xb0ada5, new Xf { x = fr.pos.x, y = top - 0.4f, z = fr.pos.z, ry = yaw });
            }

            // ---- skyline: a ring of tall plain blocks beyond the city
            if (D.skyline)
            {
                var B = track.bounds; float cx = (B.minX + B.maxX) * 0.5f, cz = (B.minZ + B.maxZ) * 0.5f, R0 = Mathf.Max(B.maxX - B.minX, B.maxZ - B.minZ) * 0.5f + 240f; float ly = Level(track) - 1f;
                const int N = 64;
                for (int k = 0; k < N; k++)
                {
                    float a = (k + Hash(k, 1, track.def.scenery.seed) * 0.6f) / N * Mathf.PI * 2f, r = R0 + 260f * Hash(k, 2, track.def.scenery.seed);
                    float w = 24f + 26f * Hash(k, 3), d = 24f + 26f * Hash(k, 4), h = 45f + 120f * Mathf.Pow(Hash(k, 5, track.def.scenery.seed), 1.6f);
                    var sb = new CityBox { c = new Vector2(cx + Mathf.Cos(a) * r, cz + Mathf.Sin(a) * r), yaw = Hash(k, 6) * 90f * Mathf.Deg2Rad, hw = w * 0.5f, hd = d * 0.5f }; bool hit = false;
                    foreach (var lot in plan.lots) if (lot.box.Overlaps(sb, 4f)) { hit = true; break; }
                    if (hit) continue;
                    tmp.Clear(); tmpG.Clear(); Filler(tmp, tmpG, w, d, h, k * 7 + 3, 1f, true);
                    var M4 = Matrix4x4.TRS(new Vector3(sb.c.x, ly, sb.c.y), Quaternion.Euler(0f, sb.yaw * Mathf.Rad2Deg, 0f), Vector3.one);
                    sky.AppendTransformed(tmp, M4, Color.white); sky.AppendTransformed(tmpG, M4, Color.white);
                }
            }

            // ---- build
            Action<Mesher, string, Material, bool, bool> make = (m, name, mat, cast, recv) => { var mesh = m.Build(name); if (mesh != null) MeshChunker.Make(name, group, mesh, mat, cast, recv); };
            make(ground, "city_ground", DWMaterials.Lit(false, true), false, true);
            make(marks, "city_marks", DWMaterials.Lit(false, true, -2f, -2f), false, true);
            make(lit, "city_lit", DWMaterials.Lit(false, Gfx.Enhanced), true, false);
            make(glass, "city_glass", DWMaterials.LitSpec(0.9f, 70f, 0.15f, "cityglass"), false, false);
            make(sky, "city_skyline", DWMaterials.Lit(false, false), false, false);
        }

        /// <summary>Lap distance of the middle of the longest straight (curvature under 1/250) of 120+ m, away from the start line; -1 when there is none.</summary>
        static float LongestStraightMid(Track t)
        {
            float best = 0f, at = -1f; int N = t.N, run = 0;
            for (int k = 0; k < 2 * N; k++)
            {
                int i = k % N; if (Mathf.Abs(t.curv[i]) < 1f / 250f) { run++; if (run * t.ds > best && run < N) { float mid = t.WrapS((k - run * 0.5f) * t.ds); if (Mathf.Abs(t.DeltaS(mid, 0f)) > 50f) { best = run * t.ds; at = mid; } } }
                else run = 0;
            }
            return best >= 120f ? at : -1f;
        }
    }
}
