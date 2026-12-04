// City theme, part 2: the LAYOUT, a pure function of (track, CityDef, seed, placements) with no meshes or GameObjects, so tests can run it headless:
//   CityPlan plan = CityTheme.Plan(track, def, seed, placements);
//   plan.lots     every footprint (CityBox: centre, yaw, half width / depth, UNITY xz) with its kind, side, lap distance, height and variant
//   plan.streets  the closed-off side streets (mouth at the barrier, direction away from the road, carriageway width, length)
//   CityTheme.Clearance(track, box)  metres between a footprint and the nearest barrier outer face of the WHOLE lap (negative = it intrudes)
// `blocked` (designer props' footprints, TrackProps.Footprints) start in the box list, so nothing generated overlaps them.
// Order: side streets (fixed s or automatic on straights) -> designer placements (grandstand / tower reserve a lot, the rest a small circle) -> the street
// fronts of both sides, walked along the lap zone by zone (a lot that does not fit is shrunk, then skipped) -> buildings flanking each side street and closing
// its far end -> a second row behind the first -> plain infill blocks on a grid out to the skyline. Every lot must clear the barrier by min(1.5, setback) m (3 m more on the inside of bends tighter than ~40 m,
// so the chase camera keeps its view) and must not overlap any other lot or street; parks and grandstands are lots too.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    /// <summary>Oriented rectangle on the ground (Unity x, z): centre, yaw (local +z = (sin yaw, cos yaw) = the front), half width along local x, half depth along local z.</summary>
    public struct CityBox
    {
        public Vector2 c; public float yaw, hw, hd;
        public Vector2 Ax { get { return new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw)); } }
        public Vector2 Az { get { return new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)); } }
        public float Radius { get { return Mathf.Sqrt(hw * hw + hd * hd); } }
        /// <summary>Distance from p to the rectangle (0 inside).</summary>
        public float Dist(Vector2 p)
        {
            var d = p - c; float lx = Mathf.Abs(Vector2.Dot(d, Ax)) - hw, lz = Mathf.Abs(Vector2.Dot(d, Az)) - hd;
            float ox = Mathf.Max(lx, 0f), oz = Mathf.Max(lz, 0f); return Mathf.Sqrt(ox * ox + oz * oz);
        }
        /// <summary>True when the two rectangles, each grown by margin / 2, overlap (separating axis test).</summary>
        public bool Overlaps(CityBox o, float margin)
        {
            var d = o.c - c; if (d.sqrMagnitude > Sq(Radius + o.Radius + margin)) return false;
            Vector2 a0 = Ax, a1 = Az, b0 = o.Ax, b1 = o.Az;
            foreach (var ax in new[] { a0, a1, b0, b1 })
            {
                float ra = hw * Mathf.Abs(Vector2.Dot(a0, ax)) + hd * Mathf.Abs(Vector2.Dot(a1, ax)), rb = o.hw * Mathf.Abs(Vector2.Dot(b0, ax)) + o.hd * Mathf.Abs(Vector2.Dot(b1, ax));
                if (Mathf.Abs(Vector2.Dot(d, ax)) > ra + rb + margin) return false;
            }
            return true;
        }
        public Vector2 Local(float x, float z) { return c + Ax * x + Az * z; }
        static float Sq(float v) { return v * v; }
    }

    /// <summary>One lot: a building, a park, a grandstand. `row` = 0 for the street front along the lap, 1 = flanking / closing a side street, 2 = second row, 3 = placed by the designer, 4 = infill (plain block).</summary>
    public sealed class CityLot { public string kind; public int side, variant, row; public float s, w, d, h; public CityBox box; }
    /// <summary>A closed-off side street: carriageway from the barrier outward along `dir` (unit, Unity xz), `width` wide, `length` long, sidewalks of `walk` either side.</summary>
    public sealed class CityStreet { public float s, width = 11f, walk = 2.5f, length; public int side; public Vector2 mouth, dir; public CityBox box; public bool closedEnd; }
    public sealed class CityPlan
    {
        public float setback; public List<CityLot> lots = new List<CityLot>(); public List<CityStreet> streets = new List<CityStreet>(); public List<float> crossS = new List<float>();
        public List<Vector3> reserved = new List<Vector3>();      // (x, z, r) circles kept free (placements, banner pylons)
    }

    public static partial class CityTheme
    {
        static readonly string[] BuildingKinds = { "downtown", "shops", "rowhouses", "warehouse" };
        static bool IsBuilding(string k) { return Array.IndexOf(BuildingKinds, k) >= 0 || k == "filler"; }

        /// <summary>Metres between `b` and the nearest barrier outer face (corridor + 0.45 m) anywhere on the lap; negative = it intrudes into the barrier / corridor.
        /// cornerExtra: also subtract `extra` m for samples of bends tighter than ~40 m whose inside the box lies on (the layout's camera margin).</summary>
        public static float Clearance(Track t, CityBox b, float cornerExtra = 0f)
        {
            float best = 1e9f, R = b.Radius;
            for (int i = 0; i < t.N; i++)
            {
                float dx = t.px[i] - b.c.x, dz = t.pz[i] - b.c.y, lim = best + R + t.corr[i] + WallThick + cornerExtra;
                if (dx * dx + dz * dz > lim * lim) continue;
                float v = b.Dist(new Vector2(t.px[i], t.pz[i])) - t.corr[i] - WallThick;
                if (cornerExtra > 0f)
                {
                    float k = t.curv[i], lat = -dx * t.rx[i] - dz * t.rz[i];        // box centre lateral of sample i (+ right)
                    if (lat * k < 0f) v -= cornerExtra * MathX.Smoothstep(1f / 70f, 1f / 35f, Mathf.Abs(k));      // inside of a left (k > 0) bend is the left side
                }
                if (v < best) best = v;
            }
            return best;
        }

        /// <summary>The zone kind at lap distance s on `side` (the last listed zone that covers it), or the default seeded mix (null zones).</summary>
        static string ZoneAt(Track t, CityDef def, float s, int side, int seed, int outside)
        {
            for (int k = def.zones.Count - 1; k >= 0; k--)
            {
                var z = def.zones[k]; if ((side < 0 && !z.left) || (side > 0 && !z.right)) continue;
                if (s >= z.from && s < z.to) return z.kind ?? "shops";
            }
            if (def.zones.Count == 0 && side == outside && Mathf.Abs(t.DeltaS(s, 0f)) < 55f) return "grandstand";       // default: a stand along the start / finish line
            int seg = Mathf.FloorToInt((s + 37f * side + seed % 50) / 115f);
            return Hash(seg, side, seed) < 0.5f ? "shops" : "downtown";
        }

        static void Dims(string kind, float h1, float h2, float h3, out float w, out float d, out float h, out float gap, out float wMin)
        {
            switch (kind)
            {
                case "downtown": w = 16f + 8f * h1; d = 16f + 8f * h2; h = 25f + 45f * h3 * h3; gap = 0.6f + 1.4f * h2; wMin = 12f; break;
                case "rowhouses": { int units = 2 + (h1 > 0.55f ? 1 : 0); w = units * (6.2f + h2 * 0.8f); d = 11f + 2f * h3; h = (3 + (h3 > 0.5f ? 1 : 0)) * 3.2f + 1.0f; gap = 0f; wMin = 6.2f; break; }
                case "warehouse": w = 18f + 6f * h1; d = 18f + 8f * h2; h = 6.5f + 2.5f * h3; gap = 2f + 3f * h3; wMin = 12f; break;
                case "grandstand": w = 30f + 18f * h1; d = 13f; h = 9f; gap = 1.2f; wMin = 14f; break;
                case "park": w = 16f + 14f * h1; d = 14f + 4f * h2; h = 0f; gap = 0f; wMin = 8f; break;
                default: { int fl = 2 + (int)(h3 * 3.99f); w = 10f + 6f * h1; d = 12f + 4f * h2; h = 4.4f + (fl - 1) * 3.3f; gap = h2 < 0.3f ? 0.8f : 0f; wMin = 7f; break; }   // shops
            }
        }

        /// <summary>`blocked`: footprints (UNITY xz boxes) of designer props (TrackProps.Footprints) that no street or building may overlap.</summary>
        public static CityPlan Plan(Track t, CityDef def, int seed, IList<PlacementDef> placements, IList<CityBox> blocked = null)
        {
            def = def ?? new CityDef();
            var plan = new CityPlan { setback = Mathf.Clamp(float.IsNaN(def.setback) ? 3f : def.setback, CityDef.MinSetback, CityDef.MaxSetback) };
            float L = t.length, setback = plan.setback, minClear = Mathf.Min(1.5f, setback), off0 = WallThick + setback;
            var boxes = new List<CityBox>(); if (blocked != null) boxes.AddRange(blocked);
            Func<CityBox, float, bool> free = (b, margin) =>
            {
                foreach (var o in boxes) if (o.Overlaps(b, margin)) return false;
                foreach (var r in plan.reserved) if (b.Dist(new Vector2(r.x, r.y)) < r.z) return false;
                return true;
            };
            float turn = 0f; for (int i = 0; i < t.N; i++) turn += t.curv[i]; int outside = turn > 0f ? 1 : -1;      // a counter-clockwise lap turns left: its outside is the right

            // ---- side streets
            var cross = def.crossStreets != null ? new List<float>(def.crossStreets) : AutoCrossStreets(t, seed);
            cross.Sort();
            foreach (float s0 in cross)
            {
                if (s0 < 0f || s0 >= L || CurvMax(t, s0, 12f) > 1f / 60f) continue;
                bool any = false; var fr = t.FrameAt(s0);
                foreach (int side in new[] { -1, 1 })
                {
                    var st = new CityStreet { s = s0, side = side }; Vector3 rr = fr.r * side; st.dir = new Vector2(rr.x, rr.z).normalized;
                    st.mouth = new Vector2(fr.pos.x, fr.pos.z) + st.dir * (fr.corridor + WallThick);
                    float half = st.width * 0.5f + st.walk, len = 0f;
                    for (float l = 12f; l <= 72f; l += 6f)
                    {
                        var b = StreetBox(st, l, half); if (Clearance(t, b) < -0.15f || !free(b, 0.2f)) break; len = l;
                    }
                    if (len < 18f) continue;
                    st.length = len; st.closedEnd = len >= 72f; st.box = StreetBox(st, len, half); boxes.Add(st.box); plan.streets.Add(st); any = true;
                }
                if (any) plan.crossS.Add(s0);
            }

            // ---- designer placements: stands and towers get a lot, everything else keeps a small circle free
            if (placements != null)
                foreach (var p in placements)
                {
                    if (p == null || p.kind == null) continue;
                    Vector2 at; float s; int side; float lat;
                    if (p.hasAt) { at = new Vector2(-p.atX, p.atZ); s = NearestS(t, at, out lat); side = lat >= 0f ? 1 : -1; }
                    else { s = t.WrapS(p.s); side = p.lat >= 0f ? 1 : -1; var f = t.FrameAt(s); var q = f.pos + f.r * side * (f.corridor + Mathf.Abs(p.lat)); at = new Vector2(q.x, q.z); }
                    if (p.kind == "banner")
                    {
                        var f = t.FrameAt(p.hasAt ? s : t.WrapS(p.s));
                        foreach (int sg in new[] { -1, 1 }) { var q = f.pos + f.r * sg * (f.corridor + 1.1f); plan.reserved.Add(new Vector3(q.x, q.z, 1.6f)); }
                        continue;
                    }
                    if (p.kind == "grandstand" || p.kind == "tower")
                    {
                        float sc = Mathf.Clamp(p.scale, 0.4f, 3f); bool stand = p.kind == "grandstand";
                        float w = stand ? 36f * sc : 20f * sc, d = stand ? 13f : 20f * sc, h = stand ? 9f : 62f * sc;
                        var f = t.FrameAt(s); float off = f.corridor + WallThick + Mathf.Max(setback, p.hasAt ? 0f : Mathf.Abs(p.lat));
                        if (p.hasAt) { var a3 = new Vector3(at.x, 0f, at.y) - f.pos; off = Mathf.Max(off, Mathf.Abs(Vector3.Dot(a3, f.r)) - d * 0.5f); }
                        var lot = MakeLot(t, stand ? "grandstand" : "downtown", s, side, off, w, d, h, (int)(Hash(s, side, 77) * 997f)); lot.row = 3;
                        if (Clearance(t, lot.box) >= minClear - 0.01f && free(lot.box, 0.3f)) { plan.lots.Add(lot); boxes.Add(lot.box); }
                        continue;
                    }
                    plan.reserved.Add(new Vector3(at.x, at.y, 1.5f));
                }

            // ---- street fronts, both sides, zone by zone
            foreach (int side in new[] { -1, 1 })
            {
                float s = Hash(seed, side, 3) * 4f; int guard = 0;
                while (s < L - 3f && guard++ < 2000)
                {
                    string kind = ZoneAt(t, def, s, side, seed, outside);
                    if (kind == "open") { s += 3f; continue; }
                    float h1 = Hash(s * 1.37f + seed * 17f, side, 11), h2 = Hash(s * 1.37f + seed * 17f, side, 12), h3 = Hash(s * 1.37f + seed * 17f, side, 13);
                    float w, d, h, gap, wMin; Dims(kind, h1, h2, h3, out w, out d, out h, out gap, out wMin);
                    if (kind == "park" || kind == "grandstand")       // fill the zone: never run far past its end
                    {
                        float end = ZoneEnd(def, s, side, L); if (end > s) w = Mathf.Max(wMin, Mathf.Min(w, end - s - gap));
                    }
                    bool ok = false;
                    for (int tryN = 0; tryN < 3 && !ok; tryN++)
                    {
                        float ww = tryN == 0 ? w : tryN == 1 ? Mathf.Max(wMin, w * 0.7f) : wMin;
                        float sMid = s + ww * 0.5f;
                        var f = t.FrameAt(sMid);
                        var lot = MakeLot(t, kind, sMid, side, f.corridor + off0, ww, d, h, (int)(h3 * 9973f));
                        if (Clearance(t, lot.box, 3f) >= minClear - 0.01f && free(lot.box, kind == "rowhouses" || kind == "shops" ? 0.05f : 0.3f))
                        { plan.lots.Add(lot); boxes.Add(lot.box); s += ww + gap; ok = true; }
                    }
                    if (!ok) s += 3f;
                }
            }

            // ---- side streets: buildings along both flanks, one closing the far end
            foreach (var st in plan.streets)
            {
                float yawSt = Mathf.Atan2(st.dir.x, st.dir.y); Vector2 perp = new Vector2(st.dir.y, -st.dir.x);
                string kind = ZoneAt(t, def, st.s, st.side, seed, outside); if (!IsBuilding(kind)) kind = "shops";
                foreach (int fl in new[] { -1, 1 })
                {
                    float u = setback + 6f; int guard = 0;
                    while (u < st.length - 6f && guard++ < 40)
                    {
                        float h1 = Hash(u, st.s * 3f + fl, 21), h2 = Hash(u, st.s * 3f + fl, 22), h3 = Hash(u, st.s * 3f + fl, 23);
                        float w, d, h, gap, wMin; Dims(kind, h1, h2, h3, out w, out d, out h, out gap, out wMin); w = Mathf.Min(w, 18f);
                        var front = st.mouth + st.dir * (u + w * 0.5f) + perp * fl * (st.width * 0.5f + st.walk);
                        var b = new CityBox { c = front + perp * fl * (d * 0.5f), yaw = Mathf.Atan2(-perp.x * fl, -perp.y * fl), hw = w * 0.5f, hd = d * 0.5f };
                        if (Clearance(t, b, 3f) >= minClear && free(b, 0.2f)) { plan.lots.Add(new CityLot { kind = kind, side = st.side, row = 1, s = st.s, w = w, d = d, h = h, box = b, variant = (int)(h3 * 9973f) }); boxes.Add(b); u += w + gap; }
                        else u += 3f;
                    }
                }
                if (st.closedEnd)
                {
                    float w = st.width + 2f * st.walk + 8f, d = 16f; var b = new CityBox { c = st.mouth + st.dir * (st.length + 2f + d * 0.5f), yaw = yawSt + Mathf.PI, hw = w * 0.5f, hd = d * 0.5f };
                    if (Clearance(t, b, 3f) >= minClear && free(b, 0.2f)) { plan.lots.Add(new CityLot { kind = "downtown", side = st.side, row = 1, s = st.s, w = w, d = d, h = 34f + 30f * Hash(st.s, 31), box = b, variant = (int)(Hash(st.s, 32) * 9973f) }); boxes.Add(b); }
                }
            }

            // ---- a second row behind the street front (taller, plainer): fills the gaps of the skyline between the street and the horizon
            int firstCount = plan.lots.Count;
            for (int k = 0; k < firstCount; k++)
            {
                var lot = plan.lots[k]; if (lot.row != 0 || !IsBuilding(lot.kind)) continue;
                float hh = Hash(lot.s, lot.side, 41), w = Mathf.Clamp(lot.w * (0.85f + 0.3f * hh), 10f, 26f), d = 14f + 8f * Hash(lot.s, lot.side, 42);
                float h = lot.kind == "downtown" ? 36f + 50f * hh : lot.kind == "warehouse" ? 8f + 6f * hh : 14f + 20f * hh;
                var b = new CityBox { c = lot.box.c - lot.box.Az * (lot.box.hd + 4f + d * 0.5f), yaw = lot.box.yaw, hw = w * 0.5f, hd = d * 0.5f };
                if (Clearance(t, b, 3f) >= minClear && free(b, 0.3f)) { plan.lots.Add(new CityLot { kind = lot.kind == "warehouse" ? "warehouse" : "filler", side = lot.side, row = 2, s = lot.s, w = w, d = d, h = h, box = b, variant = (int)(hh * 9973f) }); boxes.Add(b); }
            }

            // ---- infill (row 4): plain blocks on a 34 m grid aligned with the start straight, 25-230 m from the barriers, wherever nothing else stands (one cell in 8 stays empty)
            var f0 = t.FrameAt(0f); float yaw0 = Mathf.Atan2(f0.f.x, f0.f.z); Vector2 ax = new Vector2(Mathf.Cos(yaw0), -Mathf.Sin(yaw0)), az = new Vector2(Mathf.Sin(yaw0), Mathf.Cos(yaw0));
            var B = t.bounds; Vector2 mid = new Vector2((B.minX + B.maxX) * 0.5f, (B.minZ + B.maxZ) * 0.5f); float ext = Mathf.Max(B.maxX - B.minX, B.maxZ - B.minZ) * 0.5f + 230f;
            const float GRID = 34f;
            for (float u = -ext; u <= ext; u += GRID)
                for (float v = -ext; v <= ext; v += GRID)
                {
                    float h1 = Hash(u + seed * 0.37f, v, 51), h2 = Hash(u, v + seed * 0.53f, 52), h3 = Hash(u, v, 53 + seed); if (h3 < 0.125f) continue;
                    float w = 18f + 10f * h1, d = 18f + 10f * h2;
                    var b = new CityBox { c = mid + ax * (u + (h2 - 0.5f) * 4f) + az * (v + (h1 - 0.5f) * 4f), yaw = yaw0, hw = w * 0.5f, hd = d * 0.5f };
                    float cl = Clearance(t, b); if (cl < 25f || cl > 230f || !free(b, 3f)) continue;
                    float h = cl < 70f ? 14f + 24f * h3 : 22f + 60f * h3 * h3;
                    plan.lots.Add(new CityLot { kind = "infill", side = 0, row = 4, s = -1f, w = w, d = d, h = h, box = b, variant = (int)(h3 * 9973f) }); boxes.Add(b);
                }
            return plan;
        }

        static CityLot MakeLot(Track t, string kind, float s, int side, float off, float w, float d, float h, int variant)
        {
            var f = t.FrameAt(s); var r = new Vector2(f.r.x, f.r.z) * side; var front = new Vector2(f.pos.x, f.pos.z) + r * off;
            var b = new CityBox { c = front + r * (d * 0.5f), yaw = Mathf.Atan2(-r.x, -r.y), hw = w * 0.5f, hd = d * 0.5f };
            return new CityLot { kind = kind, side = side, s = t.WrapS(s), w = w, d = d, h = h, box = b, variant = variant };
        }

        static CityBox StreetBox(CityStreet st, float len, float half)
        {
            return new CityBox { c = st.mouth + st.dir * (len * 0.5f), yaw = Mathf.Atan2(st.dir.x, st.dir.y), hw = half, hd = len * 0.5f };
        }

        static float ZoneEnd(CityDef def, float s, int side, float L)
        {
            float end = L; bool any = false;
            foreach (var z in def.zones) { if ((side < 0 && !z.left) || (side > 0 && !z.right)) continue; if (s >= z.from && s < z.to) { end = Mathf.Min(end, z.to); any = true; } else if (z.from > s) end = Mathf.Min(end, z.from); }
            return any || def.zones.Count > 0 ? end : -1f;
        }

        /// <summary>Largest |curvature| within +-span metres of s.</summary>
        public static float CurvMax(Track t, float s, float span)
        {
            float m = 0f; int n = Mathf.CeilToInt(span / t.ds), i0 = Mathf.FloorToInt(t.WrapS(s) / t.ds);
            for (int k = -n; k <= n; k++) m = Mathf.Max(m, Mathf.Abs(t.curv[((i0 + k) % t.N + t.N) % t.N]));
            return m;
        }

        static float NearestS(Track t, Vector2 p, out float lat)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < t.N; i++) { float dx = t.px[i] - p.x, dz = t.pz[i] - p.y, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = i; } }
            lat = (p.x - t.px[best]) * t.rx[best] + (p.y - t.pz[best]) * t.rz[best]; return best * t.ds;
        }

        /// <summary>Automatic side streets: on every straight (curvature under 1/250) of 60+ m, one every 95-140 m, 25+ m from its ends and 35+ m from the start line.</summary>
        public static List<float> AutoCrossStreets(Track t, int seed)
        {
            var res = new List<float>(); int N = t.N; int s0 = -1;
            for (int i = 0; i < N; i++) if (Mathf.Abs(t.curv[i]) >= 1f / 250f) { s0 = i; break; }
            if (s0 < 0) s0 = 0;
            int runStart = -1;
            for (int k = 1; k <= N; k++)
            {
                int i = (s0 + k) % N; bool straight = Mathf.Abs(t.curv[i]) < 1f / 250f;
                if (straight && runStart < 0) runStart = s0 + k;
                if ((!straight || k == N) && runStart >= 0)
                {
                    float a = runStart * t.ds, b = (s0 + k) * t.ds, len = b - a; runStart = -1;
                    if (len < 60f) continue;
                    int n = Mathf.Max(1, Mathf.FloorToInt((len - 50f) / 118f) + 1); float step = (len - 50f) / n;
                    for (int q = 0; q < n; q++)
                    {
                        float s = t.WrapS(a + 25f + step * (q + 0.5f) + (Hash(a, q, seed) - 0.5f) * Mathf.Min(20f, step * 0.3f));
                        if (Mathf.Abs(t.DeltaS(s, 0f)) < 35f) continue;
                        res.Add(s);
                    }
                }
            }
            return res;
        }
    }
}
