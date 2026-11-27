// Small helpers for theme set pieces (themes' `decorate` code): a web-space view of track frames (so the web decorate code can be ported
// nearly verbatim on top of Mesher.Web()), road-aligned frame lists, ribbon meshes, an open centripetal Catmull-Rom curve, ownership of
// generated Unity objects, hashes.
//
// COORDINATES: theme decorate code is written in WEB space (numbers copied from src/track/themes/*_deco.js) and builds geometry with
// Mesher.Web() (mirrors x on the way in). Track frames are Unity space; WFrame mirrors them back to web space (pos, f, r, n: x -> -x), so
// `fr.pos.x + fr.r.x * lat` etc. read exactly like the web code. Use fr.P(track, lat, up) for track.pointAt in web space and
// field.Height(Coord.X(x), z) (see DecoKit.HeightWeb) for terrain heights at web coordinates. Anything that is NOT built through a Web mesher
// (GameObject transforms, glow sprites, raw meshes) takes Unity coordinates: convert with Coord.P.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    /// <summary>A track Frame expressed in web coordinates (x mirrored). `u` is the underlying Unity-space frame.</summary>
    public sealed class WFrame
    {
        public Frame u; public Vector3 pos, f, r, n; public float s, hw, sh, corridor, tilt, bank;
        public WFrame(Frame fr)
        {
            u = fr; pos = M(fr.pos); f = M(fr.f); r = M(fr.r); n = M(fr.n); s = fr.s; hw = fr.hw; sh = fr.sh; corridor = fr.corridor; tilt = fr.tilt; bank = fr.bank;
        }
        static Vector3 M(Vector3 v) { return new Vector3(-v.x, v.y, v.z); }
        public static WFrame At(Track t, float s) { return new WFrame(t.FrameAt(s)); }
        /// <summary>web track.pointAt(fr, lat, up): point at lateral offset `lat` (+ right) and `up` above the road surface, WEB coordinates.</summary>
        public Vector3 P(Track t, float lat, float up = 0f) { var p = t.PointAt(u, lat, up); p.x = -p.x; return p; }
        public float HeightAt(Track t, float lat) { return t.HeightAt(u, lat); }
        /// <summary>Heading of the forward direction in web space: atan2(f.x, f.z) (web Mesher yaw).</summary>
        public float Yaw { get { return Mathf.Atan2(f.x, f.z); } }
    }

    /// <summary>Destroys generated meshes / materials / textures (and runs a callback) when its GameObject is destroyed.</summary>
    public sealed class DecoOwner : MonoBehaviour
    {
        public readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>(); public Action onDestroy;
        void OnDestroy()
        {
            foreach (var o in owned) if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            owned.Clear(); if (onDestroy != null) { var a = onDestroy; onDestroy = null; a(); }
        }
    }

    public static class DecoKit
    {
        /// <summary>web hash(a, b, c) used by the set-piece code.</summary>
        public static float Hash(double a, double b = 0, double c = 0) { return (float)Prim.Hash3(a, b, c); }

        public static void Own(GameObject go, params UnityEngine.Object[] objs)
        {
            var o = go.GetComponent<DecoOwner>() ?? go.AddComponent<DecoOwner>();
            foreach (var x in objs) if (x != null) o.owned.Add(x);
        }
        public static void OnDestroyed(GameObject go, Action a) { (go.GetComponent<DecoOwner>() ?? go.AddComponent<DecoOwner>()).onDestroy += a; }

        /// <summary>frames(track, from, to, step): WFrames along the lap (s wraps).</summary>
        public static List<WFrame> Frames(Track t, float from, float to, float step = 1.5f)
        {
            var o = new List<WFrame>(); int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            for (int j = 0; j <= n; j++) o.Add(WFrame.At(t, from + (to - from) * j / n));
            return o;
        }

        /// <summary>Terrain height at WEB coordinates.</summary>
        public static float HeightWeb(TerrainField f, float xWeb, float z) { return f.Height(-xWeb, z); }

        /// <summary>Lit set-piece mesh (flat shaded, double sided like MeshLambertMaterial side: DoubleSide).</summary>
        public static GameObject LitMesh(Mesher m, string name, Transform parent, bool cast = true, bool receive = true, bool doubleSided = true)
        {
            var mesh = m.Build(name); if (mesh == null) return null;
            var go = MeshUtil.Make(name, parent, mesh, DWMaterials.Lit(doubleSided, receive), cast, receive); Own(go, mesh); return go;
        }
        /// <summary>Emissive set-piece mesh (MeshBasicMaterial vertexColors; fogged).</summary>
        public static GameObject GlowMesh(Mesher m, string name, Transform parent)
        {
            var mesh = m.Build(name); if (mesh == null) return null;
            var go = MeshUtil.Make(name, parent, mesh, DWMaterials.Unlit(), false, false); Own(go, mesh); return go;
        }

        public struct RibbonPt { public float x, y, z, w, dx, dz; }

        /// <summary>Ribbon mesh (kit.js ribbonGeometry) in UNITY coordinates: position, uv (x 0..1 across, y metres / uvScale along). Double sided shaders only.</summary>
        public static Mesh Ribbon(IList<RibbonPt> pts, float uvScale = 8f)
        {
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>(); float acc = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                if (i > 0) { var q = pts[i - 1]; acc += Mathf.Sqrt((p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y) + (p.z - q.z) * (p.z - q.z)); }
                pos.Add(new Vector3(p.x - p.dx * p.w, p.y, p.z - p.dz * p.w)); pos.Add(new Vector3(p.x + p.dx * p.w, p.y, p.z + p.dz * p.w));
                uv.Add(new Vector2(0f, acc / uvScale)); uv.Add(new Vector2(1f, acc / uvScale));
                if (i < pts.Count - 1) { int a = i * 2; idx.Add(a); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 3); }
            }
            var m = new Mesh { name = "ribbon" }; m.SetVertices(pos); m.SetUVs(0, uv); m.SetIndices(idx, MeshTopology.Triangles, 0); m.RecalculateBounds(); return m;
        }
    }

    /// <summary>Open centripetal Catmull-Rom curve (THREE.CatmullRomCurve3(points, false, 'centripetal')): GetPoint(u) by parameter, GetTangent, Length.</summary>
    public sealed class CatmullRomOpen
    {
        readonly Vector3[] P; double length = -1;
        public CatmullRomOpen(IList<Vector3> pts) { P = new Vector3[pts.Count]; pts.CopyTo(P, 0); }

        static void Poly(double x0, double x1, double x2, double x3, double dt0, double dt1, double dt2, out double c0, out double c1, out double c2, out double c3)
        {
            double t1 = (x1 - x0) / dt0 - (x2 - x0) / (dt0 + dt1) + (x2 - x1) / dt1;
            double t2 = (x2 - x1) / dt1 - (x3 - x1) / (dt1 + dt2) + (x3 - x2) / dt2;
            t1 *= dt1; t2 *= dt1;
            c0 = x1; c1 = t1; c2 = -3 * x1 + 3 * x2 - 2 * t1 - t2; c3 = 2 * x1 - 2 * x2 + t1 + t2;
        }
        static double D2(Vector3 a, Vector3 b) { double x = a.x - b.x, y = a.y - b.y, z = a.z - b.z; return x * x + y * y + z * z; }

        public Vector3 GetPoint(double t)
        {
            int l = P.Length; double p = (l - 1) * t; int ip = (int)Math.Floor(p); double w = p - ip;
            if (w == 0 && ip == l - 1) { ip = l - 2; w = 1; }
            Vector3 p0 = ip > 0 ? P[ip - 1] : P[0] - P[1] + P[0];
            Vector3 p1 = P[ip % l], p2 = P[(ip + 1) % l];
            Vector3 p3 = ip + 2 < l ? P[(ip + 2) % l] : P[l - 1] - P[l - 2] + P[l - 1];
            double dt0 = Math.Pow(D2(p0, p1), 0.25), dt1 = Math.Pow(D2(p1, p2), 0.25), dt2 = Math.Pow(D2(p2, p3), 0.25);
            if (dt1 < 1e-4) dt1 = 1.0; if (dt0 < 1e-4) dt0 = dt1; if (dt2 < 1e-4) dt2 = dt1;
            double a0, a1, a2, a3;
            Poly(p0.x, p1.x, p2.x, p3.x, dt0, dt1, dt2, out a0, out a1, out a2, out a3); double x = a0 + a1 * w + a2 * w * w + a3 * w * w * w;
            Poly(p0.y, p1.y, p2.y, p3.y, dt0, dt1, dt2, out a0, out a1, out a2, out a3); double y = a0 + a1 * w + a2 * w * w + a3 * w * w * w;
            Poly(p0.z, p1.z, p2.z, p3.z, dt0, dt1, dt2, out a0, out a1, out a2, out a3); double z = a0 + a1 * w + a2 * w * w + a3 * w * w * w;
            return new Vector3((float)x, (float)y, (float)z);
        }

        public Vector3 GetTangent(double t)
        {
            const double delta = 0.0001; double t1 = Math.Max(0, t - delta), t2 = Math.Min(1, t + delta);
            var d = GetPoint(t2) - GetPoint(t1); return d.sqrMagnitude > 1e-20f ? d.normalized : Vector3.forward;
        }

        public float Length
        {
            get
            {
                if (length < 0) { double sum = 0; var last = GetPoint(0); for (int i = 1; i <= 200; i++) { var p = GetPoint(i / 200.0); sum += (p - last).magnitude; last = p; } length = sum; }
                return (float)length;
            }
        }
    }
}
