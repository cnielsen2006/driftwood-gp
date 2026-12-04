// Track meshes: road, kerbs, walls, embankment skirts, glow kerbs, start line, gantry, boost pads, ramps, piles (port of Track.buildMeshes
// and its helpers in src/track/Track.js). View side only - the Track itself stays plain data. Everything is built in UNITY space with
// Mesher (Unity mode); "lat" (+ right) and bank semantics are unchanged from the web code.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static class MeshUtil
    {
        /// <summary>Make + the GameObject owns (destroys) the mesh: use for meshes built for this object only.</summary>
        public static GameObject MakeOwned(string name, Transform parent, Mesh mesh, Material mat, bool cast = false, bool receive = false)
        {
            var go = Make(name, parent, mesh, mat, cast, receive); if (mesh != null) go.AddComponent<ChunkOwner>().mesh = mesh; return go;
        }

        public static GameObject Make(string name, Transform parent, Mesh mesh, Material mat, bool cast = false, bool receive = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = cast ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = receive;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }
    }

    /// <summary>The built track visuals; Update scrolls the boost-pad texture.</summary>
    public sealed class TrackVisual
    {
        public GameObject group; public Material padMat; Vector4 uvOff;
        public void Update(float dt)
        {
            if (padMat == null) return;
            uvOff.y -= dt * 0.9f; if (uvOff.y < -64f) uvOff.y += 64f;
            padMat.SetVector("_UVOffset", uvOff);
        }
    }

    public static class TrackMeshes
    {
        static readonly Vector3 up = Vector3.up;

        /// <summary>Build all track geometry for `theme` (theme.road palette). groundH(x,z) = terrain height, used for embankment skirts.</summary>
        public static TrackVisual Build(Track track, Theme theme, Func<float, float, float> groundH, Transform parent)
        {
            var R = theme.road;
            var group = new GameObject("track"); if (parent != null) group.transform.SetParent(parent, false);
            float L = track.length;
            const float step = 0.75f; int M = Mathf.Max(16, Mathf.RoundToInt(L / step));
            var frames = new Frame[M + 1];
            for (int j = 0; j <= M; j++) frames[j] = track.FrameAt((j % M) * L / M);
            const float KW = 0.9f; float WALL_H = R.wallHeight;
            var road = new Mesher(); var walls = new Mesher(); var skirt = new Mesher(); var glow = new Mesher();
            var palCache = new Dictionary<string, RoadDef>();
            Func<Frame, float, float, Vector3> pt = (fr, lat, lift) => track.PointAt(fr, lat, lift);

            Func<Frame, Row> rowOf = fr =>
            {
                float hw = fr.hw, c = fr.corridor;
                float[] lats = { -hw - KW, -hw, -hw + 0.35f, -hw + 0.65f, -0.12f, 0.12f, hw - 0.65f, hw - 0.35f, hw, hw + KW };
                var rw = new Row { road = new Vector3[10] };
                for (int k = 0; k < 10; k++) rw.road[k] = pt(fr, lats[k], 0f);
                rw.shL = new[] { pt(fr, -c, 0f), pt(fr, -hw - KW, 0f) }; rw.shR = new[] { pt(fr, hw + KW, 0f), pt(fr, c, 0f) };
                if (R.jersey)
                {
                    // Jersey barrier: foot, 55 degree slope, near-vertical upper face, top, sloped outer face (0.75 m at the base)
                    rw.wl = new Vector3[JP.Length]; rw.wr = new Vector3[JP.Length];
                    for (int k = 0; k < JP.Length; k++) { rw.wl[k] = pt(fr, -c - JP[k].x, JP[k].y * WALL_H); rw.wr[k] = pt(fr, c + JP[k].x, JP[k].y * WALL_H); }
                    return rw;
                }
                rw.wl = new[] { pt(fr, -c, 0f), pt(fr, -c, WALL_H), pt(fr, -c - 0.45f, WALL_H), pt(fr, -c - 0.45f, 0f) };
                rw.wr = new[] { pt(fr, c, 0f), pt(fr, c, WALL_H), pt(fr, c + 0.45f, WALL_H), pt(fr, c + 0.45f, 0f) };
                return rw;
            };
            Row prev = rowOf(frames[0]); Row firstRow = prev;
            var fencePrev = new Vector3[2][]; var fenceFirst = new Vector3[2][];
            for (int j = 0; j < M; j++)
            {
                var fr = frames[j];
                Row cur = j + 1 == M ? firstRow : rowOf(frames[j + 1]);
                string style = track.StyleAt(fr.s);
                RoadStyle sdAll = null; if (style != "default") R.styles.TryGetValue(style, out sdAll);
                RoadStyle sd = sdAll != null && sdAll.deck ? sdAll : null;                  // deck-type style (planks + rails + piles)
                RoadDef Rr = R;
                if (sdAll != null && !sdAll.deck) { if (!palCache.TryGetValue(style, out Rr)) palCache[style] = Rr = R.With(sdAll); }   // palette-override style (ice sheet, shallows...)
                Row a = prev, b = cur;
                bool gapNow = track.IsGap(fr.s), gapNext = track.IsGap(frames[j + 1].s);
                if (gapNow && gapNext) { prev = cur; continue; }                            // no road across a gap
                if (gapNext) GapFace(walls, b, fr.f, Rr);                                   // broken road edge facing the gap
                if (gapNow) GapFace(walls, a, -fr.f, Rr);
                if (sd != null)
                {
                    int plank = (j & 1) != 0 ? sd.deckA : sd.deckB;
                    int[] cols = { sd.edge, plank, sd.edge, plank, plank, plank, sd.edge, plank, sd.edge };
                    // sd.glowEdge: [a, b] (or one colour) = emissive light strips along both road edges of a deck style (separate unlit mesh)
                    int ge = -1;
                    if (sd.glowEdge != null && sd.glowEdge.Length > 0) ge = sd.glowEdge.Length == 1 ? sd.glowEdge[0] : sd.glowEdge[((j / 3) & 1)];
                    if (ge >= 0) { cols[0] = ge; cols[8] = ge; }
                    for (int k = 0; k < 9; k++) ((ge >= 0 && (k == 0 || k == 8)) ? glow : road).Quad(a.road[k], a.road[k + 1], b.road[k], b.road[k + 1], cols[k], up);
                    road.Quad(a.shL[0], a.shL[1], b.shL[0], b.shL[1], sd.edge, up);
                    road.Quad(a.shR[0], a.shR[1], b.shR[0], b.shR[1], sd.edge, up);
                }
                else
                {
                    int g = (j >> 2) & 1;
                    int asph = g != 0 ? Rr.asphalt[1] : Rr.asphalt[0];
                    int[] glowK = Rr.glowKerb;                                             // emissive kerbs (separate unlit mesh): [a, b]
                    int kerb = ((j / 3) & 1) != 0 ? (glowK != null ? glowK[0] : Rr.kerb[0]) : (glowK != null ? glowK[1] : Rr.kerb[1]);
                    int dash = g != 0 ? asph : Rr.center;
                    int[] cols = { kerb, asph, Rr.line, asph, dash, asph, Rr.line, asph, kerb };
                    for (int k = 0; k < 9; k++) ((glowK != null && (k == 0 || k == 8)) ? glow : road).Quad(a.road[k], a.road[k + 1], b.road[k], b.road[k + 1], cols[k], up);
                    int sc = Rr.shoulder[(j >> 1) & 1];
                    road.Quad(a.shL[0], a.shL[1], b.shL[0], b.shL[1], sc, up);
                    road.Quad(a.shR[0], a.shR[1], b.shR[0], b.shR[1], sc, up);
                }
                // walls (inner face, top, outer face); the segment colours repeat every wall.Length * 4.5 m (two colours alternate for most themes)
                int wc = Rr.wall[(1 + j / 6) % Rr.wall.Length];
                int wtop = Rr.wallTop ?? wc;
                int wcol = sd != null ? sd.rail : wc;
                float drop = sd != null ? sd.drop : 0f;                                   // fascia depth under the deck edge
                Vector3 fakeNL = fr.r, fakeNR = -fr.r;
                int lastW = a.wl.Length - 1;
                if (R.jersey)
                {
                    // profile quads: JP[0..2] face the road, JP[3] is the top, JP[4] faces away
                    for (int k = 0; k < lastW; k++)
                    {
                        int col = k == 3 ? (sd != null ? sd.railTop : wtop) : wcol; Vector3 nl = k < 3 ? fr.r : k == 3 ? up : fakeNR;
                        walls.Quad(a.wl[k], a.wl[k + 1], b.wl[k], b.wl[k + 1], col, nl);
                        walls.Quad(a.wr[k], a.wr[k + 1], b.wr[k], b.wr[k + 1], col, k == 3 ? up : -nl);
                    }
                }
                else
                {
                // left wall: road is on its right side -> inner face normal = +r ; right wall inner normal = -r
                walls.Quad(a.wl[0], a.wl[1], b.wl[0], b.wl[1], wcol, fr.r);
                walls.Quad(a.wl[1], a.wl[2], b.wl[1], b.wl[2], sd != null ? sd.railTop : wtop, up);
                walls.Quad(a.wl[2], a.wl[3], b.wl[2], b.wl[3], wcol, fakeNR);
                walls.Quad(a.wr[0], a.wr[1], b.wr[0], b.wr[1], wcol, fakeNR);
                walls.Quad(a.wr[1], a.wr[2], b.wr[1], b.wr[2], sd != null ? sd.railTop : wtop, up);
                walls.Quad(a.wr[2], a.wr[3], b.wr[2], b.wr[3], wcol, fr.r);
                }
                if (drop > 0f)
                {
                    Vector3 dl0 = a.wl[lastW], dl1 = b.wl[lastW];
                    walls.Quad(dl0, dl0 + Vector3.down * drop, dl1, dl1 + Vector3.down * drop, sd.fascia, fakeNR);
                    Vector3 dr0 = a.wr[lastW], dr1 = b.wr[lastW];
                    walls.Quad(dr0, dr0 + Vector3.down * drop, dr1, dr1 + Vector3.down * drop, sd.fascia, fr.r);
                }
                // catch fence: a post every R.fence.spacing metres on each wall top, cables strung post to post (none across gaps or where a style switches it off)
                FenceDef fence = (sdAll != null && sdAll.noFence) || gapNow ? null : Rr.fence;
                if (fence == null) { fencePrev[0] = fencePrev[1] = null; }
                else if (j % Mathf.Max(1, Mathf.RoundToInt(fence.spacing / step)) == 0)
                    for (int side = 0; side < 2; side++)
                    {
                        float sg = side == 0 ? -1f : 1f, lat = sg * (fr.corridor + (R.jersey ? 0.37f : 0.22f));
                        var basePt = pt(fr, lat, WALL_H - 0.05f); var inward = -fr.r * sg;
                        var post = FencePost(walls, fence, basePt, inward, WALL_H);
                        if (fencePrev[side] != null) FenceCables(walls, fence, fencePrev[side], post, WALL_H);
                        else if (j == 0) fenceFirst[side] = post;
                        fencePrev[side] = post;
                        if (j + Mathf.Max(1, Mathf.RoundToInt(fence.spacing / step)) >= M && fenceFirst[side] != null) FenceCables(walls, fence, post, fenceFirst[side], WALL_H);   // close the loop
                    }
                // embankment skirts outside the wall (skipped over water / cliffs)
                if (sd == null)
                {
                    var sk = new SkirtPt[4];
                    for (int q = 0; q < 4; q++)
                    {
                        Row row = (q == 0 || q == 2) ? a : b; float sgn = q < 2 ? -1f : 1f;
                        Vector3 inner = sgn < 0 ? row.wl[row.wl.Length - 1] : row.wr[row.wr.Length - 1];
                        var fr2 = row == a ? fr : frames[j + 1];
                        float ox = inner.x + fr2.r.x * sgn * 7f, oz = inner.z + fr2.r.z * sgn * 7f;
                        float H = groundH(ox, oz);
                        sk[q] = new SkirtPt { inner = inner, outer = new Vector3(ox, Mathf.Max(H - 0.4f, inner.y - 3.5f), oz), valid = H >= inner.y - 3.8f };
                    }
                    int skc = Rr.skirt >= 0 ? Rr.skirt : Rr.shoulder[0];
                    if (sk[0].valid && sk[1].valid) skirt.Quad(sk[0].inner, sk[0].outer, sk[1].inner, sk[1].outer, skc, up - fr.r);
                    if (sk[2].valid && sk[3].valid) skirt.Quad(sk[2].inner, sk[2].outer, sk[3].inner, sk[3].outer, skc, up + fr.r);
                }
                prev = cur;
            }
            var visual = new TrackVisual { group = group };
            var litRecv = DWMaterials.Lit(false, true);
            MeshChunker.Make("road", group.transform, road.Build("road"), litRecv, false, true);
            MeshChunker.Make("walls", group.transform, walls.Build("walls"), litRecv, true, true);
            MeshChunker.Make("skirt", group.transform, skirt.Build("skirt"), litRecv, false, true);
            if (glow.Triangles > 0) MeshChunker.Make("glowKerb", group.transform, glow.Build("glowKerb"), DWMaterials.Unlit(), false, false);

            StartLine(track, group.transform);
            Gantry(track, group.transform);
            Pads(track, group.transform, visual);
            Ramps(track, theme, group.transform);
            Piles(track, theme, frames, group.transform);
            return visual;
        }

        sealed class Row { public Vector3[] road, shL, shR, wl, wr; }

        /// <summary>Jersey barrier profile: (metres beyond the corridor edge, fraction of the wall height). Faces: foot, slope, upper face (road side), top, outer face.</summary>
        static readonly Vector2[] JP = { new Vector2(0f, 0f), new Vector2(0.03f, 0.07f), new Vector2(0.2f, 0.3f), new Vector2(0.27f, 1f), new Vector2(0.45f, 1f), new Vector2(0.75f, 0f) };

        /// <summary>One fence post (a thin box up to fence.height - lean, then a canted arm over the road); returns the cable anchor points, bottom to top.</summary>
        static Vector3[] FencePost(Mesher m, FenceDef f, Vector3 basePt, Vector3 inward, float wallH)
        {
            float topY = basePt.y - wallH + f.height; var knee = new Vector3(basePt.x, topY - f.lean, basePt.z); var tip = knee + inward * f.lean * 0.8f + Vector3.up * f.lean * 0.6f;
            float yaw = Mathf.Atan2(inward.x, inward.z);
            m.Box(0.09f, knee.y - basePt.y, 0.09f, f.post, new Xf { x = basePt.x, y = (basePt.y + knee.y) * 0.5f, z = basePt.z, ry = yaw });
            m.Tube(knee, tip, 0.045f, 0.045f, 4, f.post);
            var pts = new Vector3[f.cables + 1];
            for (int k = 0; k < f.cables; k++) { float y = basePt.y + 0.35f + (knee.y - basePt.y - 0.45f) * k / Mathf.Max(1, f.cables - 1); pts[k] = new Vector3(basePt.x, y, basePt.z); }
            pts[f.cables] = tip;
            return pts;
        }

        /// <summary>Thin cables from post a to post b (two quads each so they show from both sides).</summary>
        static void FenceCables(Mesher m, FenceDef f, Vector3[] a, Vector3[] b, float wallH)
        {
            for (int k = 0; k < a.Length && k < b.Length; k++)
            {
                Vector3 p = a[k], q = b[k], d = Vector3.up * 0.035f, n = Vector3.Cross(q - p, Vector3.up);
                m.Quad(p - d, q - d, p + d, q + d, f.cable, n); m.Quad(p - d, q - d, p + d, q + d, f.cable, -n);
            }
        }
        struct SkirtPt { public Vector3 inner, outer; public bool valid; }

        /// <summary>Vertical broken-edge face of the road where a gap begins / ends. `n` = outward normal.</summary>
        static void GapFace(Mesher mesh, Row row, Vector3 n, RoadDef Rr)
        {
            Vector3 p0 = row.road[0], p1 = row.road[9]; const float d = 3.2f;
            int col = Rr.gapEdge ?? Rr.wall[1];
            mesh.Quad(p0, p1, new Vector3(p0.x, p0.y - d, p0.z), new Vector3(p1.x, p1.y - d, p1.z), col, n);
        }

        static void StartLine(Track track, Transform parent)
        {
            var m = new Mesher();
            float hw = track.FrameAt(0f).hw; int ncol = Mathf.Max(4, Mathf.FloorToInt(hw * 2f));
            const int rows = 4; const float rowLen = 0.6f; float w = (hw * 2f) / ncol;
            var frs = new Frame[rows + 1]; for (int k = 0; k <= rows; k++) frs[k] = track.FrameAt(-rowLen * rows / 2f + k * rowLen);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < ncol; c++)
                {
                    float l0 = -hw + c * w, l1 = l0 + w; int col = ((r + c) & 1) != 0 ? 0x1a1a22 : 0xffffff;
                    m.Quad(track.PointAt(frs[r], l0, 0.02f), track.PointAt(frs[r], l1, 0.02f), track.PointAt(frs[r + 1], l0, 0.02f), track.PointAt(frs[r + 1], l1, 0.02f), col, up);
                }
            MeshUtil.MakeOwned("startline", parent, m.Build("startline"), DWMaterials.Lit(false, true, -2f, -2f), false, true);
        }

        static void Gantry(Track track, Transform parent)
        {
            var fr = track.FrameAt(0f);
            var g = new GameObject("gantry"); g.transform.SetParent(parent, false);
            float yaw = Mathf.Atan2(fr.f.x, fr.f.z);
            float half = fr.corridor + 0.9f;
            var m = new Mesher();
            foreach (int sgn in new[] { -1, 1 })
            {
                m.Box(0.9f, 8.2f, 0.9f, 0xf4f1e6, new Xf { x = sgn * half, y = 4.1f });
                m.Box(1.1f, 0.5f, 1.1f, 0xe63946, new Xf { x = sgn * half, y = 0.25f });
                m.Box(1.1f, 0.5f, 1.1f, 0xe63946, new Xf { x = sgn * half, y = 7.9f });
            }
            m.Box(half * 2f + 1.1f, 1.4f, 0.9f, 0x23304a, new Xf { y = 7.6f });
            MeshUtil.MakeOwned("gantryFrame", g.transform, m.Build("gantry"), DWMaterials.Lit(false, true), true, true);
            var tex = ProcTextures.Banner();
            var mat = DWMaterials.Unlit(tex, true, false, 0f, 0f, "banner");
            float bw = half * 2f - 0.2f, bh = 1.25f;
            foreach (int dirn in new[] { -1, 1 })
            {
                // quad facing -Z (default Unity quad: readable from the side the karts approach from); the +Z one is turned around
                var q = new Mesh { name = "banner" };
                q.SetVertices(new[] { new Vector3(-bw / 2, -bh / 2, 0), new Vector3(bw / 2, -bh / 2, 0), new Vector3(-bw / 2, bh / 2, 0), new Vector3(bw / 2, bh / 2, 0) });
                q.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                q.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
                q.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0); q.RecalculateNormals(); q.RecalculateBounds();
                var go = MeshUtil.MakeOwned("banner", g.transform, q, mat, false, false);
                go.transform.localPosition = new Vector3(0f, 7.6f, dirn * 0.47f);
                if (dirn > 0) go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            g.transform.position = fr.pos; g.transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
        }

        static void Pads(Track track, Transform parent, TrackVisual visual)
        {
            if (track.pads.Count == 0) return;
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            foreach (var p in track.pads)
            {
                int K = Mathf.Max(2, Mathf.RoundToInt(p.len / 0.75f));
                int bse = pos.Count;
                for (int k = 0; k <= K; k++)
                {
                    var fr = track.FrameAt(p.s0 + p.len * k / K);
                    for (int side = 0; side < 2; side++)
                    {
                        float l = side == 0 ? p.l0 : p.l1;
                        pos.Add(track.PointAt(fr, l, 0.04f)); uv.Add(new Vector2(side, (p.len * k / K) / 4f));
                    }
                    if (k < K)
                    {
                        int a = bse + k * 2;
                        // Unity front face: (left-back, left-forward, right-back) seen from above is clockwise
                        idx.Add(a); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 3);
                    }
                }
            }
            var mesh = new Mesh { name = "pads", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0);
            var cols = new Color[pos.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; mesh.SetColors(cols);
            var nrm = new Vector3[pos.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up; mesh.SetNormals(nrm); mesh.RecalculateBounds();
            var mat = new Material(DWMaterials.Find(DWMaterials.UnlitShader)) { name = "padMat", hideFlags = HideFlags.HideAndDontSave };
            mat.SetTexture("_MainTex", ProcTextures.Pad()); mat.SetFloat("_OffsetFactor", -3f); mat.SetFloat("_OffsetUnits", -3f);
            visual.padMat = mat;
            MeshUtil.MakeOwned("pads", parent, mesh, mat, false, false);
        }

        static void Ramps(Track track, Theme theme, Transform parent)
        {
            if (track.ramps.Count == 0) return;
            var m = new Mesher();
            int cA = theme.road.rampA, cB = theme.road.rampB, cSide = theme.road.rampSide;
            foreach (var r in track.ramps)
            {
                int K = Mathf.Max(2, Mathf.RoundToInt(r.len / 0.75f));
                var fr = new Frame[K + 1];
                for (int k = 0; k <= K; k++) fr[k] = track.FrameAt(r.s0 + r.len * k / K);
                Func<int, float, Vector3> top = (k, l) => track.PointAt(fr[k], l, r.height * ((float)k / K) + 0.02f);
                Func<int, float, Vector3> bot = (k, l) => track.PointAt(fr[k], l, 0.02f);
                for (int k = 0; k < K; k++)
                {
                    m.Quad(top(k, r.l0), top(k, r.l1), top(k + 1, r.l0), top(k + 1, r.l1), (k & 1) != 0 ? cA : cB, up);
                    m.Quad(bot(k, r.l0), top(k, r.l0), bot(k + 1, r.l0), top(k + 1, r.l0), cSide, -fr[k].r);
                    m.Quad(bot(k, r.l1), top(k, r.l1), bot(k + 1, r.l1), top(k + 1, r.l1), cSide, fr[k].r);
                }
                m.Quad(bot(K, r.l0), bot(K, r.l1), top(K, r.l0), top(K, r.l1), 0x4a3320, fr[K].f);
            }
            MeshUtil.MakeOwned("ramps", parent, m.Build("ramps"), DWMaterials.Lit(false, true), true, true);
        }

        static void Piles(Track track, Theme theme, Frame[] frames, Transform parent)
        {
            var m = new Mesher(); bool any = false;
            int wood = 0x5a3d26, woodB = 0x7a5233;
            for (int j = 0; j < frames.Length - 1; j += 8)
            {
                var fr = frames[j];
                RoadStyle pst; theme.road.styles.TryGetValue(track.StyleAt(fr.s), out pst);
                if (pst == null || !pst.deck || !pst.piles) continue;           // piles = false: deck without wooden piles / lamps (stone bridge, steel deck...)
                any = true;
                float yaw = Mathf.Atan2(fr.f.x, fr.f.z);
                foreach (int sgn in new[] { -1, 1 })
                {
                    float x = fr.pos.x + fr.r.x * sgn * (fr.corridor - 0.5f), z = fr.pos.z + fr.r.z * sgn * (fr.corridor - 0.5f);
                    float deck = track.HeightAt(fr, sgn * (fr.corridor - 0.5f));
                    m.Tube(new Vector3(x, -6f, z), new Vector3(x, deck - 0.2f, z), 0.42f, 0.36f, 8, wood);
                    m.Box(0.9f, 0.18f, 0.9f, woodB, new Xf { x = x, y = deck - 0.55f, z = z, ry = yaw });
                }
                m.Box(fr.corridor * 2f, 0.3f, 0.5f, woodB, new Xf { x = fr.pos.x, y = fr.pos.y - 0.45f + fr.tilt * 0f, z = fr.pos.z, ry = yaw });
                if (((j / 8) % 3) == 0)
                {
                    foreach (int sgn in new[] { -1, 1 })
                    {
                        float x = fr.pos.x + fr.r.x * sgn * (fr.corridor + 0.3f), z = fr.pos.z + fr.r.z * sgn * (fr.corridor + 0.3f);
                        float y = track.HeightAt(fr, sgn * fr.corridor);
                        m.Tube(new Vector3(x, y, z), new Vector3(x, y + 3.4f, z), 0.09f, 0.09f, 6, 0x3a3a44);
                        m.Sphere(0.3f, 0xfff2a8, new Xf { x = x, y = y + 3.6f, z = z });
                    }
                }
            }
            if (!any) return;
            MeshChunker.Make("piles", parent, m.Build("piles"), DWMaterials.Lit(false, false), true, false);
        }
    }
}
