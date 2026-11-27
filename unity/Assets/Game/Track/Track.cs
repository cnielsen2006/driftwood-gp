// Track: closed spline -> uniformly spaced samples (1.5 m), surface queries, features (pads, ramps, coins, item boxes) and the
// AI racing-line profile. Port of src/track/Track.js (sim part). Meshes are built by TrackMeshes (view side), not here.
//
// UNITY SPACE: the def's points (web coordinates) are mirrored once in the constructor (x -> -x). Everything below is Unity space:
// +X is the driver's right, heading h has forward = (sin h, 0, cos h) and INCREASES when turning right. Semantic quantities are
// unchanged from the web game: `lateral` / `lat` + = right of the track direction, bank + = leans right, `curv` + = left turn
// (so the AI constants carry over), `s` = distance along the lap.
//
// Per-frame queries reuse QueryResult / Frame objects (no allocations). See TrackDef.cs for the data schema.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class Frame
    {
        public Vector3 pos;      // centreline point
        public Vector3 f;        // 3D forward unit
        public Vector3 r;        // horizontal right unit (y = 0)
        public Vector3 n;        // surface normal
        public float tilt, hw = 8f, sh = 5f, corridor = 13f, bank, s;
        public int index;
    }

    public sealed class QueryResult
    {
        public int index; public float t, s, lateral, height, roadHeight, lift, tilt, halfWidth = 8f, corridor = 13f, bank;
        public string surface = Surf.Road;
        public TrackPad pad; public TrackRamp ramp; public bool gap;
        public Vector3 normal = Vector3.up, tangent = Vector3.forward, right = Vector3.right;
    }

    public sealed class TrackPad { public float s0, len, l0, l1; public PadDef def; }
    public sealed class TrackRamp { public float s0, len, l0, l1, height; public RampDef def; }
    public struct TrackCoin { public float s, lat; public Vector3 pos; }
    public struct TrackItemBox { public int row, index; public float s, lat; public Vector3 pos; }
    public sealed class TrackHazard { public HazardDef def; public Vector3 pos; public string type { get { return def.type; } } }
    public struct TrackGap { public float from, to, respawnBack; }
    public struct TrackBounds { public float minX, maxX, minZ, maxZ; }
    public struct Placement { public Vector3 pos; public float heading; public Frame frame; }

    public sealed class RacingProfile { public float[] offset, speed, curvature; }

    public sealed class Track
    {
        public const float SAMPLE_SPACING = 1.5f;

        public readonly TrackDef def;
        public readonly string id, name, themeId;
        public readonly int laps;
        public float length, ds; public int N;
        public float[] px, py, pz, hw, bank, fx, fy, fz, rx, rz, tilt, nx, ny, nz, heading, curv;
        public TrackBounds bounds;
        public string[] styleName; public List<string> surfNames; public byte[] surfIdx, gapFlag;
        public List<TrackGap> gaps; public float[] gapW, sh, pierW, corr;
        public List<TrackPad> pads; public List<TrackRamp> ramps; public List<TrackCoin> coins; public List<TrackItemBox> itemBoxes; public List<TrackHazard> hazards;
        public int checkpointCount; public float[] checkpoints;
        public RacingProfile profile;

        public Track(TrackDef def)
        {
            this.def = def; id = def.id; name = def.name; themeId = string.IsNullOrEmpty(def.theme) ? "beach" : def.theme;
            laps = def.laps > 0 ? def.laps : 3;
            BuildSamples(); BuildStyles(); BuildFeatures(); BuildProfile();
        }

        public float WrapS(float s) { float L = length; return ((s % L) + L) % L; }
        /// <summary>Signed shortest distance a - b along the lap.</summary>
        public float DeltaS(float a, float b) { float L = length; float d = (a - b) % L; if (d > L / 2) d -= L; else if (d < -L / 2) d += L; return d; }

        // ---------------------------------------------------------------- samples
        static void Poly(double x0, double x1, double x2, double x3, double dt0, double dt1, double dt2, out double c0, out double c1, out double c2, out double c3)
        {
            // non-uniform Catmull-Rom tangents parameterised in [t1,t2], rescaled to [0,1] (same as THREE.CubicPoly)
            double t1 = (x1 - x0) / dt0 - (x2 - x0) / (dt0 + dt1) + (x2 - x1) / dt1;
            double t2 = (x2 - x1) / dt1 - (x3 - x1) / (dt1 + dt2) + (x3 - x2) / dt2;
            t1 *= dt1; t2 *= dt1;
            c0 = x1; c1 = t1; c2 = -3 * x1 + 3 * x2 - 2 * t1 - t2; c3 = 2 * x1 - 2 * x2 + t1 + t2;
        }

        /// <summary>Closed centripetal Catmull-Rom point at t in [0,1] (matches THREE.CatmullRomCurve3(points, true, 'centripetal')).</summary>
        static void CurvePoint(Vector3[] P, double t, out double ox, out double oy, out double oz)
        {
            int l = P.Length;
            double p = l * t; int ip = (int)Math.Floor(p); double w = p - ip;
            int i1 = ((ip % l) + l) % l, i0 = (((ip - 1) % l) + l) % l, i2 = (i1 + 1) % l, i3 = (i1 + 2) % l;
            Vector3 p0 = P[i0], p1 = P[i1], p2 = P[i2], p3 = P[i3];
            double dt0 = Math.Pow(D2(p0, p1), 0.25), dt1 = Math.Pow(D2(p1, p2), 0.25), dt2 = Math.Pow(D2(p2, p3), 0.25);
            if (dt1 < 1e-4) dt1 = 1.0; if (dt0 < 1e-4) dt0 = dt1; if (dt2 < 1e-4) dt2 = dt1;
            double a0, a1, a2, a3;
            Poly(p0.x, p1.x, p2.x, p3.x, dt0, dt1, dt2, out a0, out a1, out a2, out a3); ox = a0 + a1 * w + a2 * w * w + a3 * w * w * w;
            Poly(p0.y, p1.y, p2.y, p3.y, dt0, dt1, dt2, out a0, out a1, out a2, out a3); oy = a0 + a1 * w + a2 * w * w + a3 * w * w * w;
            Poly(p0.z, p1.z, p2.z, p3.z, dt0, dt1, dt2, out a0, out a1, out a2, out a3); oz = a0 + a1 * w + a2 * w * w + a3 * w * w * w;
        }
        static double D2(Vector3 a, Vector3 b) { double x = a.x - b.x, y = a.y - b.y, z = a.z - b.z; return x * x + y * y + z * z; }

        static double Scalar(double[] arr, double u)
        {
            int n = arr.Length; int i = (int)Math.Floor(u); double f = u - i;
            Func<int, double> g = k => arr[(((i + k) % n) + n) % n];
            double p0 = g(-1), p1 = g(0), p2 = g(1), p3 = g(2), t2 = f * f, t3 = t2 * f;
            return 0.5 * ((2 * p1) + (-p0 + p2) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
        }

        void BuildSamples()
        {
            var pts = def.points; int n = pts.Length;
            var P = new Vector3[n]; var WV = new double[n]; var BV = new double[n];
            for (int i = 0; i < n; i++) { P[i] = new Vector3(-pts[i].x, pts[i].y, pts[i].z); WV[i] = pts[i].w; BV[i] = pts[i].bank * Math.PI / 180.0; }
            int K = 64 * n;
            var dense = new double[(K + 1) * 3]; var cum = new double[K + 1];
            for (int k = 0; k <= K; k++)
            {
                double x, y, z; CurvePoint(P, (double)k / K, out x, out y, out z);
                dense[k * 3] = x; dense[k * 3 + 1] = y; dense[k * 3 + 2] = z;
                if (k > 0) { double dx = x - dense[k * 3 - 3], dy = y - dense[k * 3 - 2], dz = z - dense[k * 3 - 1]; cum[k] = cum[k - 1] + Math.Sqrt(dx * dx + dy * dy + dz * dz); }
            }
            double L = cum[K];
            N = Math.Max(16, (int)Math.Round(L / SAMPLE_SPACING));
            double dsd = L / N;
            length = (float)L; ds = (float)dsd;
            px = new float[N]; py = new float[N]; pz = new float[N]; hw = new float[N]; bank = new float[N];
            int kk = 0;
            for (int i = 0; i < N; i++)
            {
                double target = i * dsd;
                while (kk < K - 1 && cum[kk + 1] < target) kk++;
                double c1 = cum[kk + 1] - cum[kk]; if (c1 == 0) c1 = 1;
                double fr = (target - cum[kk]) / c1;
                double u = (kk + fr) / K;
                double x, y, z; CurvePoint(P, u, out x, out y, out z);
                px[i] = (float)x; py[i] = (float)y; pz[i] = (float)z;
                hw[i] = (float)(Math.Max(3, Scalar(WV, u * n)) / 2);
                bank[i] = (float)Scalar(BV, u * n);
            }
            // frames
            fx = new float[N]; fy = new float[N]; fz = new float[N]; rx = new float[N]; rz = new float[N]; tilt = new float[N];
            nx = new float[N]; ny = new float[N]; nz = new float[N]; heading = new float[N];
            for (int i = 0; i < N; i++)
            {
                int a = (i + N - 1) % N, b = (i + 1) % N;
                double tx = px[b] - px[a], ty = py[b] - py[a], tz = pz[b] - pz[a];
                double tl = Math.Sqrt(tx * tx + ty * ty + tz * tz); if (tl == 0) tl = 1; tx /= tl; ty /= tl; tz /= tl;
                fx[i] = (float)tx; fy[i] = (float)ty; fz[i] = (float)tz;
                heading[i] = (float)Math.Atan2(tx, tz);
                // r0 = horizontal right = (fz, 0, -fx)   (Unity: right = up x forward)
                double r0x = tz, r0z = -tx; double r0l = Math.Sqrt(r0x * r0x + r0z * r0z); if (r0l == 0) r0l = 1; r0x /= r0l; r0z /= r0l;
                // n0 = f x r0  (up-ish surface normal)
                double n0x = ty * r0z, n0y = tz * r0x - tx * r0z, n0z = -ty * r0x;
                double cb = Math.Cos(bank[i]), sb = Math.Sin(bank[i]);
                double rX = r0x * cb - n0x * sb, rY = -n0y * sb, rZ = r0z * cb - n0z * sb;
                double hl = Math.Sqrt(rX * rX + rZ * rZ); if (hl == 0) hl = 1;
                rx[i] = (float)(rX / hl); rz[i] = (float)(rZ / hl); tilt[i] = (float)(rY / hl);
                double nX = n0x * cb + r0x * sb, nY = n0y * cb, nZ = n0z * cb + r0z * sb;
                double nl = Math.Sqrt(nX * nX + nY * nY + nZ * nZ); if (nl == 0) nl = 1;
                nx[i] = (float)(nX / nl); ny[i] = (float)(nY / nl); nz[i] = (float)(nZ / nl);
            }
            // curvature (+ = LEFT turn, as in the web game), smoothed. Unity headings increase to the right, hence the minus.
            var kraw = new float[N];
            for (int i = 0; i < N; i++) kraw[i] = -MathX.WrapAngle(heading[(i + 1) % N] - heading[(i + N - 1) % N]) / (2 * ds);
            curv = new float[N];
            for (int i = 0; i < N; i++) { float s = 0; for (int j = -3; j <= 3; j++) s += kraw[(i + j + N) % N]; curv[i] = s / 7f; }
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
            for (int i = 0; i < N; i++) { x0 = Mathf.Min(x0, px[i]); x1 = Mathf.Max(x1, px[i]); z0 = Mathf.Min(z0, pz[i]); z1 = Mathf.Max(z1, pz[i]); }
            bounds = new TrackBounds { minX = x0, maxX = x1, minZ = z0, maxZ = z1 };
        }

        void BuildStyles()
        {
            styleName = new string[N]; for (int i = 0; i < N; i++) styleName[i] = "default";
            sh = new float[N]; for (int i = 0; i < N; i++) sh[i] = def.shoulder;
            pierW = new float[N];
            surfNames = new List<string> { null };           // index 0 = none (plain road)
            surfIdx = new byte[N]; gapFlag = new byte[N]; gaps = new List<TrackGap>();
            foreach (var sec in def.sections)
            {
                int si = 0;
                if (!string.IsNullOrEmpty(sec.surface)) { si = surfNames.IndexOf(sec.surface); if (si < 0) { surfNames.Add(sec.surface); si = surfNames.Count - 1; } }
                if (sec.gap) gaps.Add(new TrackGap { from = sec.from, to = sec.to, respawnBack = sec.respawnBack });
                for (int i = 0; i < N; i++)
                {
                    float s = i * ds;
                    if (s >= sec.from && s <= sec.to)
                    {
                        if (!string.IsNullOrEmpty(sec.style)) styleName[i] = sec.style;
                        if (si != 0) surfIdx[i] = (byte)si;
                        if (sec.gap) gapFlag[i] = 1;
                        if (sec.shoulder.HasValue) sh[i] = sec.shoulder.Value;
                        if (sec.elevated || sec.style == "pier") pierW[i] = 1f;
                    }
                }
            }
            // gapW: 1 inside a gap, ramps to 0 over 6 samples either side (terrain carving)
            gapW = new float[N];
            for (int i = 0; i < N; i++) if (gapFlag[i] != 0) for (int j = -6; j <= 6; j++) { int k = (i + j + N) % N; gapW[k] = Mathf.Max(gapW[k], 1f - Mathf.Abs(j) / 7f); }
            Blur(sh, 8, 2); Blur(pierW, 12, 2);
            corr = new float[N];
            for (int i = 0; i < N; i++) corr[i] = hw[i] + sh[i];
        }

        void Blur(float[] arr, int r, int passes)
        {
            for (int p = 0; p < passes; p++)
            {
                var src = (float[])arr.Clone();
                for (int i = 0; i < N; i++) { float s = 0; for (int j = -r; j <= r; j++) s += src[(i + j + N) % N]; arr[i] = s / (2 * r + 1); }
            }
        }

        public string StyleAt(float s) { return styleName[(int)Mathf.Floor(WrapS(s) / ds) % N]; }
        /// <summary>Section surface name at s ('ice', 'shallow', ... or null for plain road).</summary>
        public string SurfaceAt(float s) { return surfNames[surfIdx[(int)Mathf.Floor(WrapS(s) / ds) % N]]; }
        public bool IsGap(float s) { return gapFlag[(int)Mathf.Floor(WrapS(s) / ds) % N] == 1; }
        /// <summary>Where a kart that fell into the gap at s should restart (lap distance, well before the ramp so it can build speed).</summary>
        public float GapRespawn(float s)
        {
            foreach (var g in gaps) if (DeltaS(s, g.from) >= -2 && DeltaS(s, g.to) <= 2) return g.from - g.respawnBack;
            return s - 30f;
        }
        /// <summary>Lap distance to respawn at when the last safe spot was near `s`: steps back off ramps and gaps (never respawn mid-ramp).</summary>
        public float RespawnS(float s)
        {
            for (int k = 0; k < 25; k++)
            {
                bool onRamp = false;
                foreach (var r in ramps) { float d = DeltaS(s, r.s0); if (d >= -1.5f && d <= r.len + 1.5f) { onRamp = true; break; } }
                if (!onRamp && !IsGap(s)) break;
                s -= 3f;
            }
            return s;
        }

        // ---------------------------------------------------------------- frames & queries
        public Frame FrameAt(float s, Frame o = null)
        {
            if (o == null) o = new Frame();
            float f = WrapS(s) / ds;
            int fl = (int)Mathf.Floor(f); int i = fl % N; float t = f - fl; int j = (i + 1) % N;
            o.pos = new Vector3(px[i] + (px[j] - px[i]) * t, py[i] + (py[j] - py[i]) * t, pz[i] + (pz[j] - pz[i]) * t);
            o.f = new Vector3(fx[i] + (fx[j] - fx[i]) * t, fy[i] + (fy[j] - fy[i]) * t, fz[i] + (fz[j] - fz[i]) * t).normalized;
            float rxx = rx[i] + (rx[j] - rx[i]) * t, rzz = rz[i] + (rz[j] - rz[i]) * t; float rl = Mathf.Sqrt(rxx * rxx + rzz * rzz); if (rl == 0f) rl = 1f;
            o.r = new Vector3(rxx / rl, 0f, rzz / rl);
            o.n = new Vector3(nx[i] + (nx[j] - nx[i]) * t, ny[i] + (ny[j] - ny[i]) * t, nz[i] + (nz[j] - nz[i]) * t).normalized;
            o.tilt = tilt[i] + (tilt[j] - tilt[i]) * t; o.hw = hw[i] + (hw[j] - hw[i]) * t; o.sh = sh[i] + (sh[j] - sh[i]) * t; o.corridor = o.hw + o.sh;
            o.bank = bank[i] + (bank[j] - bank[i]) * t; o.s = WrapS(s); o.index = i;
            return o;
        }

        /// <summary>Height of the drivable surface at lateral offset `lat` metres (+ right) from the centreline of frame `fr`.</summary>
        public float HeightAt(Frame fr, float lat)
        {
            float a = Mathf.Abs(lat);
            if (a <= fr.hw) return fr.pos.y + fr.tilt * lat;
            return fr.pos.y + fr.tilt * Mathf.Sign(lat) * fr.hw - 0.06f * (a - fr.hw);
        }
        public Vector3 PointAt(Frame fr, float lat, float lift = 0f)
        {
            return new Vector3(fr.pos.x + fr.r.x * lat, HeightAt(fr, lat) + lift, fr.pos.z + fr.r.z * lat);
        }

        /// <summary>Nearest-surface query. `hint` = previous index (local search); pass -1 for a global search. Reuse `o`.</summary>
        public QueryResult Query(Vector3 pos, int hint, QueryResult o)
        {
            int best = -1; float bestD = float.PositiveInfinity, bestT = 0f;
            if (hint >= 0)
            {
                for (int k = -10; k <= 10; k++) Seg(((hint + k) % N + N) % N, pos, ref best, ref bestD, ref bestT);
            }
            if (best < 0 || bestD > 900f) for (int i = 0; i < N; i++) Seg(i, pos, ref best, ref bestD, ref bestT);
            int ii = best, jj = (ii + 1) % N; float t = bestT;
            float cx = px[ii] + (px[jj] - px[ii]) * t, cz = pz[ii] + (pz[jj] - pz[ii]) * t, cy = py[ii] + (py[jj] - py[ii]) * t;
            float rxx = rx[ii] + (rx[jj] - rx[ii]) * t, rzz = rz[ii] + (rz[jj] - rz[ii]) * t; float rl = Mathf.Sqrt(rxx * rxx + rzz * rzz); if (rl == 0f) rl = 1f; rxx /= rl; rzz /= rl;
            float lat = (pos.x - cx) * rxx + (pos.z - cz) * rzz;
            float hwi = hw[ii] + (hw[jj] - hw[ii]) * t, shi = sh[ii] + (sh[jj] - sh[ii]) * t, tl = tilt[ii] + (tilt[jj] - tilt[ii]) * t;
            float a = Mathf.Abs(lat);
            float road = a <= hwi ? cy + tl * lat : cy + tl * Mathf.Sign(lat) * hwi - 0.06f * (a - hwi);
            o.index = ii; o.t = t; o.s = (ii + t) * ds; o.lateral = lat;
            o.halfWidth = hwi; o.corridor = hwi + shi; o.tilt = tl; o.bank = bank[ii] + (bank[jj] - bank[ii]) * t;
            o.roadHeight = road; o.lift = 0f; o.pad = null; o.ramp = null;
            o.right = new Vector3(rxx, 0f, rzz);
            o.tangent = new Vector3(fx[ii] + (fx[jj] - fx[ii]) * t, fy[ii] + (fy[jj] - fy[ii]) * t, fz[ii] + (fz[jj] - fz[ii]) * t).normalized;
            o.normal = new Vector3(nx[ii] + (nx[jj] - nx[ii]) * t, ny[ii] + (ny[jj] - ny[ii]) * t, nz[ii] + (nz[jj] - nz[ii]) * t).normalized;
            string surface = a <= hwi ? Surf.Road : Surf.Sand;
            for (int k = 0; k < ramps.Count; k++)
            {
                var r = ramps[k]; float d = DeltaS(o.s, r.s0);
                if (d >= 0 && d <= r.len && lat >= r.l0 && lat <= r.l1) { o.lift = r.height * (d / r.len); o.ramp = r; surface = Surf.Ramp; break; }
            }
            if (surface == Surf.Road)
            {
                for (int k = 0; k < pads.Count; k++)
                {
                    var p = pads[k]; float d = DeltaS(o.s, p.s0);
                    if (d >= 0 && d <= p.len && lat >= p.l0 && lat <= p.l1) { o.pad = p; surface = Surf.Boost; break; }
                }
            }
            if (surface == Surf.Road && surfIdx[ii] != 0) surface = surfNames[surfIdx[ii]];   // ice, shallow, ...
            o.surface = surface;
            o.height = road + o.lift;
            o.gap = false;
            if (gapFlag[ii] != 0 && gapFlag[jj] != 0) { o.gap = true; o.surface = Surf.Gap; o.height = road - 60f; o.lift = 0f; o.ramp = null; o.pad = null; }
            return o;
        }

        void Seg(int i, Vector3 pos, ref int best, ref float bestD, ref float bestT)
        {
            int j = i + 1 == N ? 0 : i + 1;
            float ax = px[i], az = pz[i], dx = px[j] - ax, dz = pz[j] - az;
            float l2 = dx * dx + dz * dz; if (l2 == 0f) l2 = 1e-9f;
            float t = ((pos.x - ax) * dx + (pos.z - az) * dz) / l2; t = t < 0f ? 0f : t > 1f ? 1f : t;
            float cx = ax + dx * t, cz = az + dz * t, cy = py[i] + (py[j] - py[i]) * t;
            float ey = pos.y - cy;
            float d = (pos.x - cx) * (pos.x - cx) + (pos.z - cz) * (pos.z - cz) + ey * ey * 0.25f;
            if (d < bestD) { bestD = d; best = i; bestT = t; }
        }

        /// <summary>World transform for a grid / respawn slot: s along lap, lat in metres. Heading in Unity convention.</summary>
        public Placement PlacementAt(float s, float lat = 0f, float lift = 0.05f)
        {
            var fr = FrameAt(s);
            return new Placement { pos = PointAt(fr, lat, lift), heading = Mathf.Atan2(fr.f.x, fr.f.z), frame = fr };
        }

        // ---------------------------------------------------------------- features
        void BuildFeatures()
        {
            pads = new List<TrackPad>();
            foreach (var p in def.boostPads)
            {
                var fr = FrameAt(p.s); float half = p.widthFrac * fr.hw, c = p.lat * fr.hw;
                pads.Add(new TrackPad { s0 = WrapS(p.s), len = p.len, l0 = c - half, l1 = c + half, def = p });
            }
            ramps = new List<TrackRamp>();
            foreach (var r in def.ramps)
            {
                var fr = FrameAt(r.s); float half = r.widthFrac * fr.hw, c = r.lat * fr.hw;
                ramps.Add(new TrackRamp { s0 = WrapS(r.s), len = r.len, l0 = c - half, l1 = c + half, height = r.height, def = r });
            }
            coins = new List<TrackCoin>();
            foreach (var c in def.coins)
            {
                for (int k = 0; k < c.count; k++)
                {
                    float s = c.s + k * c.spacing; var fr = FrameAt(s);
                    float lat = c.lat * fr.hw, y = 0.9f;
                    if (c.pattern == "zigzag") lat += Mathf.Sin(k * 1.6f) * c.amp * fr.hw;
                    if (c.pattern == "arc") y += Mathf.Sin((k / Mathf.Max(1f, c.count - 1f)) * Mathf.PI) * c.height;
                    var pos = PointAt(fr, lat, y);
                    float lift = 0f;   // coins over a ramp ride up with it
                    foreach (var r in ramps) { float d = DeltaS(fr.s, r.s0); if (d >= 0 && d <= r.len && lat >= r.l0 && lat <= r.l1) lift = r.height * d / r.len; }
                    pos.y += lift;
                    coins.Add(new TrackCoin { s = fr.s, lat = lat, pos = pos });
                }
            }
            itemBoxes = new List<TrackItemBox>();
            for (int ri = 0; ri < def.itemBoxes.Count; ri++)
            {
                var row = def.itemBoxes[ri];
                for (int k = 0; k < row.count; k++)
                {
                    var fr = FrameAt(row.s);
                    float lat = row.count == 1 ? 0f : ((k / (row.count - 1f)) * 2f - 1f) * row.spread * fr.hw;
                    itemBoxes.Add(new TrackItemBox { row = ri, index = k, s = fr.s, lat = lat, pos = PointAt(fr, lat, 1.2f) });
                }
            }
            hazards = new List<TrackHazard>();
            foreach (var h in def.hazards) { var fr = FrameAt(h.s); hazards.Add(new TrackHazard { def = h, pos = PointAt(fr, h.lat * fr.hw, 0f) }); }
            // checkpoints (gate 0 = start/finish line)
            checkpointCount = Mathf.Max(3, Mathf.RoundToInt(length / 90f));
            checkpoints = new float[checkpointCount];
            for (int k = 0; k < checkpointCount; k++) checkpoints[k] = k * length / checkpointCount;
        }

        // ---------------------------------------------------------------- AI profile
        float At(float[] a, int i) { return a[((i % N) + N) % N]; }
        void BuildProfile()
        {
            var offset = new float[N]; var speed = new float[N];
            const float A_LAT = 17f, DECEL = 15f;
            int ahead = Mathf.RoundToInt(25f / ds);
            var cs = new float[N];
            for (int i = 0; i < N; i++) { float s = 0; for (int j = -10; j <= 10; j++) s += At(curv, i + j); cs[i] = s / 21f; }
            for (int i = 0; i < N; i++)
            {
                float o = -(cs[i] * 1.0f - 0.45f * At(cs, i + ahead)) * 38f;
                offset[i] = MathX.Clamp(o, -1f, 1f) * Mathf.Max(0f, hw[i] - 2.6f);
            }
            for (int i = 0; i < N; i++)
            {
                float k = Mathf.Max(Mathf.Abs(At(curv, i)), Mathf.Abs(cs[i]) * 0.8f, 1e-4f);
                speed[i] = Mathf.Min(60f, Mathf.Sqrt((surfNames[surfIdx[i]] == "ice" ? A_LAT * 0.6f : A_LAT) / k));
            }
            // the AI must carry speed over gaps (it never brakes into / across them)
            foreach (var g in gaps) for (float s = g.from - 45; s <= g.to + 12; s += ds) speed[(int)Mathf.Floor(WrapS(s) / ds) % N] = 60f;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = N * 2; i >= 0; i--)
                {
                    int a = i % N, b = (i + 1) % N;
                    speed[a] = Mathf.Min(speed[a], Mathf.Sqrt(speed[b] * speed[b] + 2 * DECEL * ds));
                }
            }
            profile = new RacingProfile { offset = offset, speed = speed, curvature = cs };
        }
    }
}
