// Environment builder: terrain heightfield that hugs the road, water, sky, clouds, lights, merged props (port of buildEnvironment and
// friends in src/track/scenery.js). Driven by a Theme + the track def's `terrain` and `scenery` blocks.
//
//   var env = SceneEnvironment.Build(track, theme, parent, new EnvOptions { shadows = true });
//   env.Update(dt, camera, focusPosition);     // each frame
//   env.Dispose();
//
// Props: the web game draws each prop kind as one InstancedMesh; here all instances of a kind are merged into ONE static mesh (instance
// transform and colour tint baked into the vertices), one draw call per kind (+1 for glow). Scenery set pieces: theme.decorate().
// Designer props (the JSON `props` block, TrackProps / PropGeo) join the same batching under the kinds "prop:<def>" (one built mesh per def shared by all its instances); their
// footprints also keep the theme's scatter rules (palms, rocks, street furniture) from standing inside them, and emissive parts get a halo sprite.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class EnvOptions { public bool shadows = true; public int shadowSize = 2048; public float propDensity = 1f; }

    public sealed class SceneEnvironment : IDisposable
    {
        public GameObject root; public Theme theme; public Track track; public TerrainField field; public Light sun;
        public Func<float, float, float> Height;
        Material skyMat, waterMat; GameObject water, clouds; TrackVisual trackVisual; Texture2D depthTex; Mesh terrainMesh;
        readonly List<EnvUpdater> updaters = new List<EnvUpdater>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        float time; Material prevSky; bool prevFog; float propDensity = 1f;

        public static SceneEnvironment Build(Track track, Theme theme, Transform parent, EnvOptions opts = null)
        {
            var e = new SceneEnvironment(); e.Init(track, theme, parent, opts ?? new EnvOptions()); return e;
        }

        void Init(Track track, Theme theme, Transform parent, EnvOptions opts)
        {
            this.track = track; this.theme = theme; propDensity = opts.propDensity;
            root = new GameObject("environment"); if (parent != null) root.transform.SetParent(parent, false);
            var rng = new Rng((uint)(track.def.scenery.seed * 7919 + 5));
            field = TerrainField.Create(track, theme); Height = field.Height;
            var terrain = field.BuildMesh(theme); terrainMesh = terrain.mesh;
            MeshChunker.Make("terrain", root.transform, terrainMesh, DWMaterials.Lit(false, true), false, true); terrainMesh = null;
            if (theme.water != null) BuildWater(terrain, rng);
            trackVisual = TrackMeshes.Build(track, theme, field.Height, root.transform);
            var props = ScatterProps(rng); if (props != null) props.transform.SetParent(root.transform, false);
            BuildSky();
            BuildClouds(rng);
            // decorate may add updaters (called every frame as fn(dt, time, camera, focus))
            if (theme.decorate != null)
            {
                var ctx = new DecorateContext { group = root.transform, track = track, field = field, theme = theme, rng = rng };
                theme.decorate(ctx); updaters.AddRange(ctx.updaters);
            }
            BuildLights(opts);
            ApplyGlobals();
        }

        // ---------------------------------------------------------------- lights / globals
        void BuildLights(EnvOptions opts)
        {
            var L = theme.light;
            var go = new GameObject("sun"); go.transform.SetParent(root.transform, false);
            sun = go.AddComponent<Light>(); sun.type = LightType.Directional;
            var sd = SunDir();
            go.transform.rotation = Quaternion.LookRotation(-sd, Vector3.up);
            var c = Hex.Srgb(L.sunColor); sun.color = c; sun.intensity = 1f;      // (shaders use the _DW_ globals; the Light drives URP shadows)
            sun.shadows = opts.shadows ? LightShadows.Soft : LightShadows.None; sun.shadowStrength = 1f;
        }

        /// <summary>Unit vector toward the sun in Unity space (theme data is web numbers).</summary>
        public Vector3 SunDir() { var d = theme.sky.sunDir; return new Vector3(-d.x, d.y, d.z).normalized; }

        void ApplyGlobals()
        {
            var L = theme.light; const float invPi = 1f / Mathf.PI;
            var sd = SunDir();
            Shader.SetGlobalVector("_DW_SunDir", new Vector4(sd.x, sd.y, sd.z, 0f));
            var sc = Hex.Linear(L.sunColor) * (L.sunIntensity * invPi); Shader.SetGlobalVector("_DW_SunColor", new Vector4(sc.r, sc.g, sc.b, 1f));
            var hs = Hex.Linear(L.hemiSky) * (L.hemiIntensity * invPi); Shader.SetGlobalVector("_DW_HemiSky", new Vector4(hs.r, hs.g, hs.b, 1f));
            var hg = Hex.Linear(L.hemiGround) * (L.hemiIntensity * invPi); Shader.SetGlobalVector("_DW_HemiGround", new Vector4(hg.r, hg.g, hg.b, 1f));
            var fc = Hex.Linear(theme.fog.color); Shader.SetGlobalVector("_DW_FogColor", new Vector4(fc.r, fc.g, fc.b, 1f));
            Shader.SetGlobalVector("_DW_FogParams", new Vector4(theme.fog.near, theme.fog.far, 0f, 0f));
            Shader.SetGlobalFloat("_DW_Lite", Quality.Mobile ? 1f : 0f);       // cheaper water shading on the mobile tier
            prevSky = RenderSettings.skybox; RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;
        }

        /// <summary>Shadows on/off and map size, live (quality setting).</summary>
        public void SetShadows(bool on, int size)
        {
            if (sun != null) sun.shadows = on ? LightShadows.Soft : LightShadows.None;
            Quality.ApplyShadowResolution(size);
        }

        // ---------------------------------------------------------------- sky + clouds
        void BuildSky()
        {
            var S = theme.sky;
            skyMat = DWMaterials.New(DWMaterials.SkyShader, "sky");
            DWMaterials.SetColor(skyMat, "_Top", S.top); DWMaterials.SetColor(skyMat, "_Mid", S.mid); DWMaterials.SetColor(skyMat, "_Horizon", S.horizon);
            DWMaterials.SetColor(skyMat, "_Bottom", S.bottom >= 0 ? S.bottom : S.horizon); DWMaterials.SetColor(skyMat, "_SunColor", S.sunColor);
            var sd = SunDir(); skyMat.SetVector("_SunDir", new Vector4(sd.x, sd.y, sd.z, 0f)); skyMat.SetFloat("_SunSize", S.sunSize);
            if (S.clouds != null && Gfx.Enhanced)        // a soft high cloud layer behind the 3D puffs, in the theme's cloud colours
            {
                DWMaterials.SetColor(skyMat, "_CloudColor", S.clouds.color); DWMaterials.SetColor(skyMat, "_CloudShade", S.clouds.shade);
                skyMat.SetFloat("_CloudAmount", Mathf.Clamp01(S.clouds.count / 28f));
            }
            owned.Add(skyMat);
        }

        void BuildClouds(Rng rng)
        {
            var C = theme.sky.clouds; if (C == null) return;
            if (Gfx.Enhanced) return;          // the sky shader draws the clouds (soft layers instead of faceted puffs)
            var m = Mesher.Web();
            for (int n = 0; n < C.count; n++)
            {
                double ang = rng.Next() * Math.PI * 2, rad = MathX.Lerp(260.0, 1100.0, Math.Sqrt(rng.Next())), y = MathX.Lerp(C.minY, C.maxY, rng.Next());
                double cx = Math.Cos(ang) * rad, cz = Math.Sin(ang) * rad, big = MathX.Lerp(0.8, 1.7, rng.Next());
                int puffs = 4 + (int)Math.Floor(rng.Next() * 4);
                for (int p = 0; p < puffs; p++)
                {
                    double r = MathX.Lerp(14.0, 30.0, rng.Next()) * big;
                    int col = p % 3 == 0 ? C.shade : C.color;
                    m.Ico(1f, col, new Xf { x = (float)(cx + (p - puffs / 2.0) * 20 * big + (rng.Next() - 0.5) * 12), y = (float)(y + (rng.Next() - 0.3) * 8), z = (float)(cz + (rng.Next() - 0.5) * 22), sx = (float)(r * 1.5), sy = (float)(r * 0.62), sz = (float)r }, 1);
                }
            }
            var mesh = m.Build("clouds");
            clouds = MeshUtil.Make("clouds", root.transform, mesh, DWMaterials.Lit(false, false), false, false);
            owned.Add(mesh);
        }

        // ---------------------------------------------------------------- water
        void BuildWater(TerrainMeshInfo terrain, Rng rng)
        {
            var W = theme.water;
            if (W.build != null) { water = W.build(new WaterBuildContext { theme = theme, field = field, terrain = terrain, track = track, rng = rng, parent = root.transform }); return; }
            var B = field.bounds; float sx = B.maxX - B.minX, sz = B.maxZ - B.minZ;
            const float dMin = -3f, dRange = 15f;
            var data = new byte[terrain.vx * terrain.vz];
            for (int k = 0; k < data.Length; k++) data[k] = (byte)Mathf.RoundToInt(MathX.Clamp((W.level - terrain.hs[k] - dMin) / dRange, 0f, 1f) * 255f);
            depthTex = new Texture2D(terrain.vx, terrain.vz, TextureFormat.R8, false, true) { name = "waterDepth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            depthTex.SetPixelData(data, 0); depthTex.Apply(false, true);
            waterMat = DWMaterials.New(DWMaterials.WaterShader, "water");
            DWMaterials.SetColor(waterMat, "_Shallow", W.shallow); DWMaterials.SetColor(waterMat, "_Deep", W.deep); DWMaterials.SetColor(waterMat, "_Foam", W.foam);
            DWMaterials.SetColor(waterMat, "_Sky", theme.sky.horizon); DWMaterials.SetColor(waterMat, "_SkyTop", theme.sky.mid);
            waterMat.SetTexture("_DepthTex", depthTex); waterMat.SetVector("_Bounds", new Vector4(B.minX, B.minZ, sx, sz));
            waterMat.SetFloat("_DepthMin", dMin); waterMat.SetFloat("_DepthRange", dRange); waterMat.SetFloat("_HasDepth", 1f);
            const float half = 4500f;
            var q = new Mesh { name = "water" };
            q.SetVertices(new[] { new Vector3(-half, 0, -half), new Vector3(half, 0, -half), new Vector3(-half, 0, half), new Vector3(half, 0, half) });
            q.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0); q.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            q.bounds = new Bounds(Vector3.zero, new Vector3(half * 2, 1, half * 2));
            water = MeshUtil.Make("water", root.transform, q, waterMat, false, false);
            owned.Add(waterMat);
            water.transform.position = new Vector3((B.minX + B.maxX) / 2f, W.level, (B.minZ + B.maxZ) / 2f);
            water.GetComponent<MeshRenderer>().sortingOrder = 2;
            owned.Add(q);
        }

        // ---------------------------------------------------------------- props
        sealed class Inst { public float x, y, z, rot, scale, tilt, seed; }

        GameObject ScatterProps(Rng rng)
        {
            var group = new GameObject("props");
            var sc = track.def.scenery; float density = sc.density * propDensity; float L = track.length;
            var lists = new Dictionary<string, List<Inst>>(); var order = new List<string>();
            var propInsts = TrackProps.Instances(track, TrackProps.Of(track.def), PropsDef.MaxInstances); var propCircles = new List<Vector3>(); foreach (var pi in propInsts) foreach (var b in pi.pieces) propCircles.Add(new Vector3(b.c.x, b.c.y, b.Radius));
            Action<string, Inst> push = (kind, o) => { List<Inst> a; if (!lists.TryGetValue(kind, out a)) { lists[kind] = a = new List<Inst>(); order.Add(kind); } a.Add(o); };
            foreach (var rule in theme.props)
            {
                if (!theme.builders.ContainsKey(rule.kind)) continue;
                float mul; if (!sc.kinds.TryGetValue(rule.kind, out mul)) mul = 1f;
                int target = Mathf.RoundToInt(L / 100f * rule.per100 * density * mul);
                float gap = rule.gap; var hash = new HashSet<long>();
                int placed = 0, tries = 0;
                while (placed < target && tries < target * 12)
                {
                    tries++;
                    float s = (float)(rng.Next() * L); var fr = track.FrameAt(s);
                    int side = rule.sides == "left" ? -1 : rule.sides == "right" ? 1 : (rng.Next() < 0.5 ? -1 : 1);
                    float off = (float)MathX.Lerp(rule.offMin, rule.offMax, Math.Pow(rng.Next(), rule.bias));
                    float lat = side * (fr.corridor + off);
                    float x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
                    float h = field.Height(x, z), sd = field.Sdf(x, z);
                    if (rule.minH.HasValue && h < rule.minH.Value) continue;
                    if (rule.maxH.HasValue && h > rule.maxH.Value) continue;
                    if (rule.minSd.HasValue && sd < rule.minSd.Value) continue;
                    if (rule.maxSd.HasValue && sd > rule.maxSd.Value) continue;
                    if (field.NearestClearance(x, z) < rule.clear) continue;
                    bool blocked = false;
                    foreach (var cz in sc.clearZones) { float cx = -cz.x; if ((x - cx) * (x - cx) + (z - cz.z) * (z - cz.z) < (cz.r + rule.clear) * (cz.r + rule.clear)) { blocked = true; break; } }
                    if (!blocked) foreach (var pc in propCircles) if ((x - pc.x) * (x - pc.x) + (z - pc.y) * (z - pc.y) < (pc.z + rule.clear) * (pc.z + rule.clear)) { blocked = true; break; }
                    if (blocked) continue;
                    long key = (long)Math.Floor(x / gap) * 100003L + (long)Math.Floor(z / gap);
                    if (hash.Contains(key)) continue;
                    hash.Add(key);
                    float scale = (float)MathX.Lerp(rule.scaleMin, rule.scaleMax, rng.Next());
                    float rot = (float)(rng.Next() * Math.PI * 2);
                    if (rule.faceTrack) rot = Mathf.Atan2(-fr.r.x * side, -fr.r.z * side) + (float)(rng.Next() - 0.5) * 0.4f;
                    float tilt = (float)(rng.Next() - 0.5) * rule.tilt; float seed = (float)rng.Next();
                    push(rule.kind, new Inst { x = x, y = rule.fixedY ?? (h + rule.sink), z = z, rot = rot, scale = scale, tilt = tilt, seed = seed });
                    placed++;
                }
            }
            // auto corner signs (chevron boards on the outside of tight corners)
            if (theme.builders.ContainsKey("chevron") && sc.signs)
            {
                int step = Mathf.RoundToInt(14f / track.ds);
                for (int i = 0; i < track.N; i += step)
                {
                    float k = track.curv[i]; if (Mathf.Abs(k) < 0.02f) continue;
                    int side = k > 0f ? 1 : -1;       // left turn (k>0) -> outside is right
                    var fr = track.FrameAt(i * track.ds);
                    float lat = side * (fr.corridor + 1.6f);
                    float x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
                    push("chevron", new Inst { x = x, y = field.Height(x, z) - 0.1f, z = z, rot = Mathf.Atan2(-fr.r.x * side, -fr.r.z * side), scale = 1f, tilt = 0f, seed = 0.5f });
                }
            }
            // explicit placements
            foreach (var pl in sc.placements)
            {
                if (!theme.builders.ContainsKey(pl.kind)) continue;
                float x, z;
                if (pl.hasAt) { x = -pl.atX; z = pl.atZ; }
                else { var fr = track.FrameAt(pl.s); float lat = (pl.lat >= 0f ? 1f : -1f) * (fr.corridor + Mathf.Abs(pl.lat)); x = fr.pos.x + fr.r.x * lat; z = fr.pos.z + fr.r.z * lat; }
                push(pl.kind, new Inst { x = x, y = theme.placeY != null ? theme.placeY(track, field, x, z) : field.Height(x, z) - 0.1f, z = z, rot = Coord.Angle(pl.rot), scale = pl.scale, tilt = 0f, seed = 0.5f });
            }

            // designer props: one built mesh per def (shared by all instances), the instances join the same per-cell batching below
            var builtProps = new Dictionary<string, BuiltProp>();
            foreach (var pi in propInsts)
            {
                string key = "prop:" + pi.def.name; BuiltProp bp;
                if (!builtProps.TryGetValue(key, out bp)) { try { bp = PropGeo.Build(pi.def); } catch (Exception) { bp = null; } builtProps[key] = bp; }
                if (bp == null) continue;
                push(key, new Inst { x = pi.x, y = TrackProps.GroundY(track, field, theme, pi), z = pi.z, rot = pi.yaw, scale = pi.scale, tilt = 0f, seed = 0.5f });
            }
            var halos = new List<GlowPt>();

            foreach (var kind in order)
            {
                var list = lists[kind]; BuiltProp bp = null; PropBuilder spec;
                if (builtProps.TryGetValue(kind, out bp)) { var b0 = bp; spec = new PropBuilder { make = () => b0.lit, glow = b0.glow.Triangles > 0 ? (Func<Mesher>)(() => b0.glow) : null }; }
                else spec = theme.builders[kind];
                var src = spec.make();
                Mesher glowSrc = spec.glow != null ? spec.glow() : null;
                // merged per grid cell (MeshChunker): the camera culls whole cells instead of drawing every palm of the track every frame
                var cells = new Dictionary<long, Mesher>(); var glowCells = new Dictionary<long, Mesher>(); var cellOrder = new List<long>();
                float cellSize = MeshChunker.Cell;
                foreach (var o in list)
                {
                    var xf = new Xf { x = o.x, y = o.y, z = o.z, rx = o.tilt, ry = o.rot, rz = o.tilt * 0.7f, s = o.scale };
                    var M = xf.Matrix();
                    float v = 0.86f + o.seed * 0.28f; var tint = new Color(v, v * (0.96f + o.seed * 0.08f), v, 1f);
                    long key = cellSize > 0f ? (long)MeshChunker.CellOf(o.x, cellSize) * 100003L + MeshChunker.CellOf(o.z, cellSize) : 0L;
                    Mesher m1; if (!cells.TryGetValue(key, out m1)) { cells[key] = m1 = new Mesher(); cellOrder.Add(key); if (glowSrc != null) glowCells[key] = new Mesher(); }
                    m1.AppendTransformed(src, M, tint);
                    if (bp != null && halos.Count < 400) foreach (var h in bp.halos) halos.Add(new GlowPt(M.MultiplyPoint3x4(h.pos), h.color, h.size * o.scale));
                    if (glowSrc != null) glowCells[key].AppendTransformed(glowSrc, M, tint);
                }
                Material mat = spec.unlit ? DWMaterials.Unlit(null, true, spec.doubleSided, 0f, 0f, "unlitprop" + (spec.doubleSided ? "D" : "")) : DWMaterials.Lit(spec.doubleSided, Gfx.Enhanced);     // (web props do not receive shadows; the enhanced look grounds them)
                Material gmat = glowSrc != null ? DWMaterials.Unlit(null, true, spec.doubleSided, 0f, 0f, "unlitprop" + (spec.doubleSided ? "D" : "")) : null;
                int ci = 0;
                foreach (var key in cellOrder)
                {
                    var mesh = cells[key].Build("prop_" + kind);
                    if (mesh != null) { var go = MeshUtil.Make("prop_" + kind + (cellOrder.Count > 1 ? "_" + ci : ""), group.transform, mesh, mat, spec.unlit ? false : spec.cast, false); go.AddComponent<ChunkOwner>().mesh = mesh; }
                    if (glowSrc != null)
                    {
                        var gm = glowCells[key].Build("prop_" + kind + "_glow");
                        if (gm != null) { var gg = MeshUtil.Make("prop_" + kind + "_glow" + (cellOrder.Count > 1 ? "_" + ci : ""), group.transform, gm, gmat, false, false); gg.AddComponent<ChunkOwner>().mesh = gm; }
                    }
                    ci++;
                }
            }
            if (halos.Count > 0)
            {
                float lum = Hex.Linear(theme.sky.horizon).grayscale;
                Glow.Points(halos, new GlowOptions { twinkle = 0f, fogNear = 90f, fogFar = 420f, bias = Mathf.Lerp(0.06f, 0.3f, Mathf.Clamp01(lum * 3f)) }, group.transform, "propHalos");
            }
            return group;
        }

        // ---------------------------------------------------------------- per frame
        public void Update(float dt, Camera cam, Vector3 focus, bool hasFocus)
        {
            time += dt;
            Shader.SetGlobalFloat("_DW_WaterTime", time);
            if (trackVisual != null) trackVisual.Update(dt);
            if (clouds != null) clouds.transform.Rotate(0f, -dt * 0.004f * Mathf.Rad2Deg, 0f);
            for (int i = 0; i < updaters.Count; i++) updaters[i](dt, time, cam, focus, hasFocus);
        }

        public void Dispose()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            if (RenderSettings.skybox == skyMat) RenderSettings.skybox = prevSky;
            foreach (var o in owned) if (o != null) UnityEngine.Object.Destroy(o);
            owned.Clear();
            if (terrainMesh != null) UnityEngine.Object.Destroy(terrainMesh);
            if (depthTex != null) UnityEngine.Object.Destroy(depthTex);
            if (trackVisual != null && trackVisual.padMat != null) UnityEngine.Object.Destroy(trackVisual.padMat);
        }
    }
}
