// Placement maths of the data-defined props (PropsDef): expands `place` into instances (rows -> one per step and side), turns each into a world position + yaw and the footprint
// pieces (oriented rectangles, UNITY xz) the validator, the city layout and the scatter blockers need. Pure functions of (track, props): no meshes, no scene.
//   var list = TrackProps.Instances(track, props);          one PropInst per standing prop (cap `limit`)
//   TrackProps.Footprints(track, margin)                    every instance's pieces, grown by `margin` m: the city layout's `blocked` boxes
//   TrackProps.Clearance(track, box, out s)                 metres between a box and the drivable corridor (road + shoulder) of the WHOLE lap; < RoadMargin = on the road
//   TrackProps.GroundY(track, field, theme, inst)           the height the def's origin stands on (lowest of the footprint corners; the theme's placeY on the sidewalk in the city)
// PLACEMENT: `s` + `lat` puts the prop's FRONT |lat| m beyond the corridor edge (+ right, - left; no lat = 6 m on the right) facing the road; `rot` adds to that facing.
// `at` [x, z] is WEB coordinates with an absolute `rot` (0 = the front faces +z / south; positive turns +z toward +x / east) - converted with Coord like every placement.
// `over` (an arch at `s` spanning the road): centred on the centre line, the front faces the oncoming kart; only the parts lower than OverClear count as footprint (arch legs).
// A def is built in web space (see TrackPropsMesh.cs); here the Unity yaw of a web `rot` is Coord.Angle(rot), and a def-local point (x, z) lands at pos + Ax * -x + Az * z.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class PropInst
    {
        public PropPlace place; public int placeIndex; public PropDef def;
        public float x, z, yaw, scale, s; public int side; public bool over;
        public CityBox bound;                                      // the def's whole footprint
        public List<CityBox> pieces = new List<CityBox>();         // what must stay off the road (the bound, or the low parts of an `over` def)
        public float legY = float.NaN;
    }

    public static class TrackProps
    {
        public static PropsDef Of(TrackDef def) { return def == null ? null : TrackExtra.Get<PropsDef>(def.extra, "props"); }

        /// <summary>Number of instances a row makes per side (0 when the row is malformed).</summary>
        public static int RowCount(PropPlace pl)
        {
            if (!pl.hasRow || float.IsNaN(pl.from) || float.IsNaN(pl.to) || float.IsNaN(pl.step) || pl.step < 0.5f || pl.to < pl.from) return 0;
            double n = Math.Floor((pl.to - pl.from) / pl.step + 1e-4) + 1; return (int)Math.Min(n, 100000.0);
        }
        public static int RowSides(PropPlace pl) { return pl.side == "left" || pl.side == "right" ? 1 : 2; }

        sealed class Info { public bool ok; public Vector3 lo, hi; public List<float[]> low = new List<float[]>(); }      // low: [loX, loY, loZ, hiX, hiZ] of parts that start below OverClear (arch: its legs)

        static Info Measure(PropDef def)
        {
            var i = new Info(); i.ok = PropGeo.DefBounds(def, out i.lo, out i.hi); if (!i.ok) return i;
            foreach (var p in def.parts)
            {
                float w, h, d; if (!PropGeo.Extents(p, out w, out h, out d)) continue;
                if (p.shape == "arch")
                {
                    float leg, beam; PropGeo.ArchDims(p, w, h, out leg, out beam); var M = PropGeo.PartMatrix(p);
                    foreach (int sg in new[] { -1, 1 })
                    {
                        float lx = sg * (w / 2f - leg / 2f); Vector3 lo = new Vector3(1e9f, 1e9f, 1e9f), hi = -lo;
                        for (int k = 0; k < 8; k++) { var c = M.MultiplyPoint3x4(new Vector3(lx + ((k & 1) == 0 ? -leg / 2f : leg / 2f), (k & 2) == 0 ? 0f : h - beam, (k & 4) == 0 ? -d / 2f : d / 2f)); lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); }
                        i.low.Add(new[] { lo.x, lo.y, lo.z, hi.x, hi.z });
                    }
                }
                else { Vector3 lo, hi; if (PropGeo.Local(p, out lo, out hi)) i.low.Add(new[] { lo.x, lo.y, lo.z, hi.x, hi.z }); }
            }
            return i;
        }

        /// <summary>A def-space rectangle (web x, z extents) as a CityBox for an instance at (px, pz) with Unity yaw and scale.</summary>
        static CityBox Box(float px, float pz, float yaw, float scale, float x0, float z0, float x1, float z1)
        {
            var b = new CityBox { yaw = yaw, hw = (x1 - x0) * 0.5f * scale, hd = (z1 - z0) * 0.5f * scale };
            b.c = new Vector2(px, pz) + b.Ax * (-(x0 + x1) * 0.5f * scale) + b.Az * ((z0 + z1) * 0.5f * scale); return b;
        }

        public static List<PropInst> Instances(Track t, PropsDef P, int limit = 2000)
        {
            var res = new List<PropInst>(); if (P == null || t == null) return res;
            var info = new Dictionary<string, Info>();
            for (int i = 0; i < P.place.Count; i++)
            {
                var pl = P.place[i]; var def = P.Def(pl.def); if (def == null) continue;
                Info di; if (!info.TryGetValue(def.name, out di)) info[def.name] = di = Measure(def);
                if (!di.ok) continue;
                float scale = float.IsNaN(pl.scale) ? 1f : Mathf.Clamp(pl.scale, PropsDef.MinScale, PropsDef.MaxScale);
                float lat = pl.lat ?? 6f, gap = Mathf.Abs(float.IsNaN(lat) ? 6f : lat);
                if (pl.hasRow)
                {
                    int n = RowCount(pl); float step = Mathf.Max(0.5f, pl.step);
                    for (int k = 0; k < n; k++)
                        foreach (int side in pl.side == "left" ? new[] { -1 } : pl.side == "right" ? new[] { 1 } : new[] { -1, 1 })
                        {
                            if (res.Count >= limit) return res;
                            res.Add(Make(t, pl, i, def, di, pl.from + k * step, side, gap, scale));
                        }
                }
                else if (pl.hasS) { if (res.Count >= limit) return res; res.Add(Make(t, pl, i, def, di, pl.s, lat < 0f ? -1 : 1, gap, scale)); }
                else if (pl.hasAt) { if (res.Count >= limit) return res; res.Add(Make(t, pl, i, def, di, 0f, 0, 0f, scale)); }
            }
            return res;
        }

        static PropInst Make(Track t, PropPlace pl, int idx, PropDef def, Info di, float s, int side, float gap, float scale)
        {
            var o = new PropInst { place = pl, placeIndex = idx, def = def, scale = scale, side = side, over = pl.over && pl.hasS && !pl.hasRow };
            float rot = Coord.Angle(float.IsNaN(pl.rot) ? 0f : pl.rot) * Mathf.Deg2Rad;
            if (side == 0) { o.x = -pl.atX; o.z = pl.atZ; o.yaw = rot; o.s = float.NaN; }
            else
            {
                var fr = t.FrameAt(s); o.s = fr.s;
                if (o.over) { o.x = fr.pos.x; o.z = fr.pos.z; var f = new Vector2(fr.f.x, fr.f.z); f = f.sqrMagnitude < 1e-8f ? Vector2.up : f.normalized; o.yaw = Mathf.Atan2(-f.x, -f.y) + rot; }
                else
                {
                    float off = fr.corridor + gap + di.hi.z * scale; o.x = fr.pos.x + fr.r.x * side * off; o.z = fr.pos.z + fr.r.z * side * off;
                    o.yaw = Mathf.Atan2(-fr.r.x * side, -fr.r.z * side) + rot;
                }
            }
            o.bound = Box(o.x, o.z, o.yaw, scale, di.lo.x, di.lo.z, di.hi.x, di.hi.z);
            if (o.over) { foreach (var q in di.low) if (q[1] * scale < PropsDef.OverClear) o.pieces.Add(Box(o.x, o.z, o.yaw, scale, q[0], q[2], q[3], q[4])); }
            else o.pieces.Add(o.bound);
            return o;
        }

        /// <summary>Every instance's footprint pieces grown by `margin` metres (the city layout keeps its buildings off them).</summary>
        public static List<CityBox> Footprints(Track t, float margin)
        {
            var res = new List<CityBox>();
            foreach (var o in Instances(t, Of(t.def), PropsDef.MaxInstances)) foreach (var b in o.pieces) { var g = b; g.hw += margin; g.hd += margin; res.Add(g); }
            return res;
        }

        /// <summary>Metres between `b` and the drivable corridor (road + shoulder) of the whole lap; negative = it overlaps. atS = lap distance of the nearest road sample.</summary>
        public static float Clearance(Track t, CityBox b, out float atS)
        {
            float best = 1e9f, R = b.Radius; int bi = 0;
            for (int i = 0; i < t.N; i++)
            {
                float dx = t.px[i] - b.c.x, dz = t.pz[i] - b.c.y, lim = best + R + t.corr[i];
                if (dx * dx + dz * dz > lim * lim) continue;
                float v = b.Dist(new Vector2(t.px[i], t.pz[i])) - t.corr[i];
                if (v < best) { best = v; bi = i; }
            }
            atS = bi * t.ds; return best;
        }

        /// <summary>Distance from (x, z) to the nearest road centre sample.</summary>
        public static float RoadDistance(Track t, float x, float z)
        {
            float best = 1e18f; for (int i = 0; i < t.N; i++) { float dx = t.px[i] - x, dz = t.pz[i] - z, d = dx * dx + dz * dz; if (d < best) best = d; }
            return Mathf.Sqrt(best);
        }

        /// <summary>The y the def's origin stands on: the lowest ground under the footprint (an `over` arch: the lowest under its legs, and never above the road).</summary>
        public static float GroundY(Track t, TerrainField field, Theme theme, PropInst o)
        {
            Func<float, float, float> g = (x, z) => theme.placeY != null ? theme.placeY(t, field, x, z) : field.Height(x, z) - 0.1f;
            float y = 1e9f;
            if (o.over)
            {
                y = t.FrameAt(o.s).pos.y - 0.1f;
                foreach (var b in o.pieces) y = Mathf.Min(y, g(b.c.x, b.c.y));
                return y;
            }
            var bb = o.bound; y = g(bb.c.x, bb.c.y);
            for (int k = 0; k < 4; k++) { var q = bb.Local((k & 1) == 0 ? -bb.hw : bb.hw, (k & 2) == 0 ? -bb.hd : bb.hd); y = Mathf.Min(y, g(q.x, q.y)); }
            return y;
        }
    }
}
