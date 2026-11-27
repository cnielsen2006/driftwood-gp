// Editor-only preview / verification harness for the kart models.
//
//   bash tools/unity.sh run DriftwoodGP.KartModels.Editor.ModelPreview.Render [-shots quarter,front,side,top,rear,rearq,drivers,heads,headsback,closeups,steer]
// Output files get a "-linear" suffix when the project colour space is Linear (the lighting looks the same in both spaces).
//
// Builds a temporary scene (ground + grid, sun, the six karts in a row with different drivers, variants), renders it with a
// Camera into a RenderTexture and writes PNGs to unity/Shots/models-*.png, logging triangle / renderer counts per kart.
// Camera placement mirrors tools/modelviewer.html so the images can be compared with the web reference renders
// (tools/out/ref-models-*.png). If the project has no render pipeline assigned, a minimal URP asset + renderer are created
// under Assets/KartModels/Editor/Preview/ and assigned for the duration of the run only (restored afterwards, ProjectSettings not saved).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DriftwoodGP.KartModels.Editor
{
    public static class ModelPreview
    {
        const int W = 1280, H = 720;
        const string PipelinePath = "Assets/KartModels/Editor/Preview/KartPreviewURP.asset";
        const string RendererPath = "Assets/KartModels/Editor/Preview/KartPreviewURP_Renderer.asset";
        static readonly string[] AllShots = { "quarter", "front", "side", "top", "rear", "rearq", "drivers", "heads", "headsback", "closeups", "steer" };

        // web viewer's order of drivers for the six-kart row
        static readonly string[] RowDrivers = { "bibi", "zuzu", "rook", "fathom", "pepper", "koa" };

        class Entry { public KartStyle kart; public DriverLook look; public string label; }

        public static void Render()
        {
            int code = 0;
            RenderPipelineAsset assigned = null, previous = null;
            bool changedPipeline = false;
            var scene = default(UnityEngine.SceneManagement.Scene);
            KartMaterials mats = null;
            var live = new List<KartModel>();
            try
            {
                string[] want = ParseShots();
                previous = GraphicsSettings.defaultRenderPipeline;
                if (previous == null && QualitySettings.renderPipeline == null)
                {
                    assigned = EnsurePipelineAsset();
                    GraphicsSettings.defaultRenderPipeline = assigned;
                    changedPipeline = true;
                    Debug.Log("[ModelPreview] no render pipeline assigned: using " + PipelinePath + " for this run");
                }

                scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
                Directory.CreateDirectory(ShotsDir());
                mats = KartPreview.Materials();
                var ground = BuildGround();
                var sun = BuildSun();

                foreach (string shot in want)
                {
                    switch (shot)
                    {
                        case "quarter": case "front": case "side": case "top": case "rear": case "rearq":
                            Row(shot, RowEntries(), 3.0f, mats, live, "models-" + shot);
                            break;
                        case "drivers":
                            Row("quarter", DriverEntries(), 2.3f, mats, live, "models-drivers");
                            break;
                        case "steer":
                        {   // steering left / straight / right (driver-relative): front wheels, head and steering wheel should all follow
                            var es = new List<Entry>();
                            foreach (float st in new[] { -1f, 0f, 1f }) es.Add(new Entry { kart = KartSamples.Karts[0], look = KartSamples.Drivers[1], label = "steer" + st });
                            Row("top", es, 3.0f, mats, live, "models-steer", setup: (i, m) =>
                            {
                                float st = i - 1;
                                m.SetFrontSteer(st * 0.4f);
                                for (int f = 0; f < 120; f++) m.Animate(0.02f, st, 10f);
                            });
                            break;
                        }
                        case "heads": Heads(false, mats, live, "models-heads"); break;
                        case "headsback": Heads(true, mats, live, "models-heads-back"); break;
                        case "closeups":
                            foreach (var k in KartSamples.Karts)
                                Row("quarter", new List<Entry> { new Entry { kart = k, look = KartSamples.Drivers[0], label = k.body } }, 0f, mats, live, "models-closeup-" + k.body, single: true);
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            finally
            {
                foreach (var m in live) m.Dispose();
                if (mats != null) KartPreview.Destroy(mats);
                if (changedPipeline) GraphicsSettings.defaultRenderPipeline = previous;
                Debug.Log($"[ModelPreview] cache after dispose: entries={KartModelCache.LiveEntries} refs={KartModelCache.TotalRefs}");
            }
            if (code != 0) EditorApplication.Exit(code);
        }

        // ---------------------------------------------------------------------------------------------
        static string[] ParseShots()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-shots") return args[i + 1].Split(',');
            return AllShots;
        }

        static string ShotsDir() => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Shots"));

        static RenderPipelineAsset EnsurePipelineAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (existing != null) return existing;
            var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rd, RendererPath);
            var asset = UniversalRenderPipelineAsset.Create(rd);
            asset.msaaSampleCount = 4;
            asset.shadowDistance = 40f;
            asset.shadowCascadeCount = 2;
            asset.supportsHDR = false;
            AssetDatabase.CreateAsset(asset, PipelinePath);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static List<Entry> RowEntries()
        {
            var l = new List<Entry>();
            for (int i = 0; i < KartSamples.Karts.Length; i++)
            {
                int d = KartSamples.DriverIndex(RowDrivers[i]);
                l.Add(new Entry { kart = KartSamples.Karts[i], look = KartSamples.Drivers[d], label = KartSamples.Karts[i].body + "/" + RowDrivers[i] });
            }
            return l;
        }

        static List<Entry> DriverEntries()
        {
            var l = new List<Entry>();
            for (int i = 0; i < KartSamples.Drivers.Length; i++)
                l.Add(new Entry { kart = KartSamples.Karts[0], look = KartSamples.Drivers[i], label = "buggy/" + KartSamples.DriverIds[i] });
            return l;
        }

        // ---- scene ----------------------------------------------------------------------------------
        static Color VertexColor(uint hex)
        {
            var c = KartStyle.Hex(hex);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
        }

        static GameObject BuildGround()
        {
            var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
            void Quad(float x0, float z0, float x1, float z1, float y, Color c)
            {
                int b = verts.Count;
                verts.Add(new Vector3(x0, y, z0)); verts.Add(new Vector3(x0, y, z1)); verts.Add(new Vector3(x1, y, z1)); verts.Add(new Vector3(x1, y, z0));
                for (int i = 0; i < 4; i++) cols.Add(c);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });   // clockwise seen from above = front face up in Unity
            }
            Quad(-60, -30, 60, 30, 0f, VertexColor(0xe8d6a0));
            Color line = VertexColor(0xd9c48c), center = VertexColor(0xc9b27a);
            for (int i = -30; i <= 30; i++)
            {
                float w = i == 0 ? 0.008f : 0.006f; Color c = i == 0 ? center : line;
                Quad(i - w, -30, i + w, 30, 0.004f, c);
                Quad(-30, i - w, 30, i + w, 0.004f, c);
            }
            var mesh = new Mesh { name = "PreviewGround", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count]; for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            var go = new GameObject("Ground");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Hidden/DriftwoodGP/KartPreview"));
            mat.SetFloat("_SpecStrength", 0f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static Light BuildSun()
        {
            var go = new GameObject("Sun");
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.945f, 0.84f);
            l.intensity = 1f;
            l.shadows = LightShadows.Soft;
            l.shadowBias = 0.02f; l.shadowNormalBias = 0.3f;
            // web sun position (-6, 12, 8) -> Unity (6, 12, 8) (x mirrored); light travels from there towards the origin
            go.transform.rotation = Quaternion.LookRotation(-new Vector3(6f, 12f, 8f));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;
            return l;
        }

        // ---- rendering ------------------------------------------------------------------------------
        static Camera NewCamera(float fov, int w, int h)
        {
            var go = new GameObject("PreviewCamera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = KartStyle.Hex(0x8ecbff);   // URP treats the clear colour as sRGB in either colour space
            cam.allowMSAA = true;
            cam.aspect = (float)w / h;
            return cam;
        }

        static Texture2D Capture(Camera cam, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        static void Save(Texture2D tex, string name)
        {
            string path = Path.Combine(ShotsDir(), name + (QualitySettings.activeColorSpace == ColorSpace.Linear ? "-linear" : "") + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("[ModelPreview] wrote " + path);
        }

        // web (right-handed) -> Unity: mirror x for positions, negate yaw
        static Vector3 U(float x, float y, float z) => new Vector3(-x, y, z);

        static void Row(string view, List<Entry> entries, float spacing, KartMaterials mats, List<KartModel> live, string file, bool single = false, Action<int, KartModel> setup = null)
        {
            var models = new List<KartModel>();
            float yaw = view switch { "front" => 0f, "side" => Mathf.PI / 2, "top" => 0f, "quarter" => 0.6f, "rear" => Mathf.PI, "rearq" => Mathf.PI - 0.6f, _ => 0.6f };
            var log = new System.Text.StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var m = KartModelBuilder.Build(e.kart, e.look, mats);
                float x = (i - (entries.Count - 1) / 2f) * spacing;
                m.root.transform.position = U(x, 0, 0);
                m.root.transform.rotation = Quaternion.Euler(0, -yaw * Mathf.Rad2Deg, 0);
                m.root.name += "_" + e.label;
                setup?.Invoke(i, m);
                models.Add(m); live.Add(m);
                log.AppendLine($"  {e.label,-18} {m.info.triangles,5} tris  {m.info.renderers,2} renderers");
            }
            Debug.Log($"[ModelPreview] {file}\n{log}");

            float fov = single ? 30f : 24f;
            float aspect = (float)W / H;
            float rowW = single ? 3.2f : (entries.Count - 1) * spacing + 3.0f;
            float hf = Mathf.Atan(Mathf.Tan(fov * Mathf.Deg2Rad / 2) * aspect);
            float dist = Mathf.Max(5.5f, (rowW / 2) / Mathf.Tan(hf)) * 1.04f;
            float cy = 0.42f;
            Vector3 pos; Vector3 up = Vector3.up;
            if (view == "top") { up = new Vector3(0, 0, -1); pos = new Vector3(0, dist * 1.05f, 0.001f); }
            else if (view == "side") pos = new Vector3(0, 0.9f + dist * 0.06f, dist);
            else if (view == "front" || view == "rear") pos = new Vector3(0, 1.0f + dist * 0.09f, dist);
            else pos = new Vector3(0, 1.2f + dist * 0.2f, dist * 0.97f);
            var cam = NewCamera(fov, W, H);
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, cy, 0) - pos, up);
            var tex = Capture(cam, W, H);
            Save(tex, file);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            foreach (var m in models) { m.Dispose(); live.Remove(m); }
        }

        static void Heads(bool fromBehind, KartMaterials mats, List<KartModel> live, string file)
        {
            const int cols = 4, rows = 2;
            int cw = W / cols, ch = H / rows;
            var sheet = new Texture2D(W, H, TextureFormat.RGBA32, false, true);
            var models = new List<KartModel>();
            var cam = NewCamera(22f, cw, ch);
            for (int i = 0; i < KartSamples.Drivers.Length; i++)
            {
                var m = KartModelBuilder.Build(KartSamples.Karts[0], KartSamples.Drivers[i], mats);
                float px = (i - (KartSamples.Drivers.Length - 1) / 2f) * 12f;
                m.root.transform.position = U(px, 0, 0);
                models.Add(m); live.Add(m);
            }
            for (int i = 0; i < models.Count; i++)
            {
                float px = (i - (models.Count - 1) / 2f) * 12f;
                Vector3 camPos = U(px + (fromBehind ? 1.4f : 0.8f), 1.45f, fromBehind ? -2.6f : 2.8f);
                Vector3 target = U(px, 1.12f, 0f);
                cam.transform.position = camPos;
                cam.transform.rotation = Quaternion.LookRotation(target - camPos, Vector3.up);
                var cell = Capture(cam, cw, ch);
                int cx = (i % cols) * cw, cyy = H - (i / cols + 1) * ch;
                sheet.SetPixels32(cx, cyy, cw, ch, cell.GetPixels32());
                UnityEngine.Object.DestroyImmediate(cell);
            }
            sheet.Apply();
            Save(sheet, file);
            UnityEngine.Object.DestroyImmediate(sheet);
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            foreach (var m in models) { m.Dispose(); live.Remove(m); }
        }
    }
}
