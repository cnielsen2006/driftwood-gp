// MenuBackdrop: live 3D backdrop for the menus (port of src/ui/menus/backdrop.js): a little beach island diorama with the selected kart on a plank turntable
// (palms, umbrella, crab, gulls, drifting clouds, boat) and the podium ceremony with confetti. Drawn by the game camera whenever no race is running.
//
//   backdrop.Show("diorama" | "podium")      backdrop.SetHero(bool)         backdrop.SetKart(kartId, driverId)  (pop animation)
//   backdrop.SetPodium(entries)              backdrop.SetView(x, y, zoom, focus)   where the hero sits on screen (0..1 fractions), zoom, "kart" | "driver"
//   backdrop.slot = element                  the layout decides where the 3D goes: the hero is fitted into that element every frame
//   backdrop.Update(dt)  backdrop.Dispose()  (Game calls both)
// Kart models come from KartModelSource.Factory (placeholder today, the real models once wired). Static scenery is built with Mesher.Web() from the web numbers
// verbatim (x mirrored by the mesher); moving pieces are placed with mirrored x / negated yaw. The light is private to the backdrop (_DW_* globals + a sun Light).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using DriftwoodGP.Data;
using DriftwoodGP.Menus;

namespace DriftwoodGP.Menus
{
    public sealed class PodiumEntry { public string kartId, driverId; public int place; public bool isPlayer; }
}

namespace DriftwoodGP.UI
{
    public sealed class MenuBackdrop : IDisposable
    {
        public VisualElement slot, panelRoot;
        readonly Camera cam; readonly GameObject root; readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        readonly Light sun; readonly CameraClearFlags prevClear; readonly Color prevBg; readonly float prevFov, prevShadowDist; readonly bool prevHadSky;
        Transform turn, heroT, crab, ball, boat, podiumRoot; Transform[] cloudT; float[] cloudV; Transform[] gullT; Transform[] gullWL, gullWR;
        Renderer[] rippleR; Material[] rippleM; readonly List<GameObject> hide = new List<GameObject>();
        KartModel heroModel; string kartKey = ""; float pop = 1f, t;
        string mode = "diorama"; bool heroOn = true;
        // view
        float vx = 0.5f, vy = 0.5f, vzoom = 1f; string vfocus = "kart"; float cx = 0.5f, cy = 0.5f, czoom = 1f, cty = 1f, czf = 1f;
        // podium
        sealed class Slot { public float x, h; public int place; public KartModel model; public float pop; }
        readonly Slot[] slots = new Slot[3];
        Mesh confMesh; Vector3[] confV; Color[] confC; int[] confI; float[][] confD; const int ConfN = 160;
        bool shadowsOn = true;

        public MenuBackdrop(Camera cam, string trackId = null)
        {
            this.cam = cam; prevClear = cam.clearFlags; prevBg = cam.backgroundColor; prevFov = cam.fieldOfView;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; prevShadowDist = urp != null ? urp.shadowDistance : 0f;
            root = new GameObject("MenuBackdrop");
            var q = Quality.Resolve(Save.Instance.settings, Application.isMobilePlatform); shadowsOn = q.shadows;
            // light globals (the shaders evaluate lighting themselves)
            const float invPi = 1f / Mathf.PI;
            var sd = new Vector3(7f, 11f, 8f).normalized;           // web (-7, 11, 8): x mirrored
            Shader.SetGlobalVector("_DW_SunDir", new Vector4(sd.x, sd.y, sd.z, 0f));
            var sc = Hex.Linear(0xfff0d0) * (2.4f * invPi); Shader.SetGlobalVector("_DW_SunColor", new Vector4(sc.r, sc.g, sc.b, 1f));
            var hs = Hex.Linear(0xdff3ff) * (1.25f * invPi); Shader.SetGlobalVector("_DW_HemiSky", new Vector4(hs.r, hs.g, hs.b, 1f));
            var hg = Hex.Linear(0xf3d9a2) * (1.25f * invPi); Shader.SetGlobalVector("_DW_HemiGround", new Vector4(hg.r, hg.g, hg.b, 1f));
            var fc = Hex.Linear(0xc9f1fb); Shader.SetGlobalVector("_DW_FogColor", new Vector4(fc.r, fc.g, fc.b, 1f)); Shader.SetGlobalVector("_DW_FogParams", new Vector4(38f, 120f, 0f, 0f));
            var go = new GameObject("sun"); go.transform.SetParent(root.transform, false);
            sun = go.AddComponent<Light>(); sun.type = LightType.Directional; sun.color = Hex.Srgb(0xfff0d0); sun.intensity = 1f; sun.shadows = shadowsOn ? LightShadows.Soft : LightShadows.None;
            go.transform.rotation = Quaternion.LookRotation(-sd, Vector3.up);
            if (urp != null) urp.shadowDistance = 45f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex.Srgb(0xc9f1fb); cam.fieldOfView = 34f;
            BuildWorld();
            BuildPodium();
            heroT = new GameObject("hero").transform; heroT.SetParent(turn, false); heroT.localPosition = new Vector3(0f, 0.76f, 0f);
            Show("diorama");
            PlaceCamera(0.016f, true);
        }

        // ------------------------------------------------------------------ world
        Mesh Build(Mesher m, string name) { var mesh = m.Build(name); if (mesh != null) owned.Add(mesh); return mesh; }
        GameObject Obj(string name, Mesh mesh, Material mat, Transform parent, bool cast, bool receive)
        {
            var o = MeshUtil.Make(name, parent != null ? parent : root.transform, mesh, mat, cast, receive); return o;
        }
        static int Lerp(int a, int b, float t) { return Hex.Lerp(a, b, Mathf.Clamp01(t)); }
        static float Hash(ref uint s) { s = (uint)((s * 16807UL) % 2147483647UL); return s / 2147483647f; }

        void BuildWorld()
        {
            uint rs = 11; Func<float> R = () => Hash(ref rs);
            // sky dome (vertex colours by height) - follows nothing: the camera stays within 20 m of the origin
            var sky = new Mesher(); var tris = Prim.Sphere(300f, 24, 16);
            int[] stopsC = { 0x2fa3c4, 0x7ad6ea, 0xe9fbff, 0xb4e7fa, 0x6cc0ee, 0x3f93e0 }; float[] stopsY = { -1f, -0.05f, 0f, 0.18f, 0.55f, 1f };
            sky.Add(tris, default(Xf), (x, y, z) =>
            {
                float yy = y / 300f; int a = 0; for (int k = 0; k < stopsY.Length - 1; k++) if (yy >= stopsY[k] && yy <= stopsY[k + 1]) { a = k; break; }
                return Lerp(stopsC[a], stopsC[a + 1], (yy - stopsY[a]) / (stopsY[a + 1] - stopsY[a]));
            });
            var skyMat = DWMaterials.New(DWMaterials.UnlitShader, "menu-sky"); skyMat.SetFloat("_Fog", 0f); skyMat.SetFloat("_Cull", 0f); skyMat.SetFloat("_ZWrite", 0f); skyMat.renderQueue = 1000; owned.Add(skyMat);
            Obj("sky", Build(sky, "sky"), skyMat, null, false, false);

            var ground = Mesher.Web(); var dress = Mesher.Web(); var leaves = Mesher.Web();
            // water: a disc (web y = -0.3)
            for (int j = 0; j < 48; j++)
            {
                float a0 = j / 48f * Mathf.PI * 2f, a1 = (j + 1) / 48f * Mathf.PI * 2f;
                ground.Tri(new Vector3(0, -0.3f, 0), new Vector3(Mathf.Cos(a1) * 220f, -0.3f, Mathf.Sin(a1) * 220f), new Vector3(Mathf.Cos(a0) * 220f, -0.3f, Mathf.Sin(a0) * 220f), 0x19b4d4);
            }
            // island lathe: dry sand -> wet sand at the shore
            float[,] prof = { { 0.001f, 0.55f }, { 4.4f, 0.55f }, { 5.3f, 0.46f }, { 6.1f, 0.18f }, { 6.8f, -0.12f }, { 7.3f, -0.4f } };
            const int seg = 56;
            for (int i = 0; i < prof.GetLength(0) - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    float a0 = j / (float)seg * Mathf.PI * 2f, a1 = (j + 1) / (float)seg * Mathf.PI * 2f; float r0 = prof[i, 0], y0 = prof[i, 1], r1 = prof[i + 1, 0], y1 = prof[i + 1, 1];
                    Vector3 p00 = new Vector3(r0 * Mathf.Cos(a0), y0, r0 * Mathf.Sin(a0)), p01 = new Vector3(r0 * Mathf.Cos(a1), y0, r0 * Mathf.Sin(a1)), p10 = new Vector3(r1 * Mathf.Cos(a0), y1, r1 * Mathf.Sin(a0)), p11 = new Vector3(r1 * Mathf.Cos(a1), y1, r1 * Mathf.Sin(a1));
                    int col = (r0 + r1) * 0.5f > 5.2f ? Lerp(0xf6dc96, 0xd9b46c, ((r0 + r1) * 0.5f - 5.2f) / 1.4f) : 0xf6dc96;
                    Vector3 outward = new Vector3((p00.x + p11.x) * 0.5f, 1.2f, (p00.z + p11.z) * 0.5f);
                    // the web lathe faces inward (its island top is culled from above: the turntable floats on open water with only the rim visible) - kept
                    Oriented(ground, p00, p10, p01, -outward, col); Oriented(ground, p01, p10, p11, -outward, col);
                }
            // turntable: planks on top, side, rim ring (parent object is dynamic)
            // dressing
            MakePalm(dress, leaves, 1.15f, 0.22f, -5.2f, 0.4f, -3.4f, 0.4f);
            MakePalm(dress, leaves, 0.95f, -0.2f, 3.4f, 0.35f, -6.2f, 2.2f);
            MakePalm(dress, leaves, 0.7f, 0.18f, -6.2f, 0.2f, 2.2f, 1.1f);
            // umbrella: pole + striped cone + knob, tilted
            {
                var u = new Xf { x = -5.6f, y = 0.35f, z = -0.4f, rz = 0.12f };
                dress.Cyl(0.06f, 0.06f, 2.6f, 6, 0xf2efe6, Compose(u, 0, 1.3f, 0));
                for (int k = 0; k < 12; k++)
                {
                    float a0 = k / 12f * Mathf.PI * 2f, a1 = (k + 1) / 12f * Mathf.PI * 2f; int col = k % 2 == 0 ? 0xff5a4f : 0xfff7e0;
                    Vector3 apex = new Vector3(0, 0.35f, 0), b0 = new Vector3(Mathf.Cos(a0) * 1.35f, -0.35f, Mathf.Sin(a0) * 1.35f), b1 = new Vector3(Mathf.Cos(a1) * 1.35f, -0.35f, Mathf.Sin(a1) * 1.35f);
                    var mm = Compose(u, 0, 2.55f, 0).Matrix(); AddTriM(leaves, mm, apex, b0, b1, col);
                }
                dress.Sphere(0.09f, 0xffd60a, Compose(u, 0, 2.93f, 0), 8, 6);
            }
            // towel + ball + board + rocks
            for (int k = 0; k < 6; k++) dress.Box(0.25f, 0.04f, 0.8f, k % 2 == 0 ? 0x16b8d9 : 0xffffff, new Xf { x = -2.6f + Mathf.Cos(0.4f) * (k - 2.5f) * 0.25f, y = 0.57f, z = 4.3f + Mathf.Sin(0.4f) * (k - 2.5f) * 0.25f, ry = -0.4f });
            dress.Box(0.34f, 2.2f, 0.08f, 0x16b8d9, new Xf { x = -3.9f, y = 1.5f, z = -3.3f, rx = 0.12f, ry = 0.5f, rz = -0.22f });
            dress.Box(0.1f, 2.0f, 0.09f, 0xffd60a, new Xf { x = -3.9f, y = 1.5f, z = -3.3f, rx = 0.12f, ry = 0.5f, rz = -0.22f });
            for (int i = 0; i < 6; i++)
            {
                float rr = 0.25f + R() * 0.35f; float a = -Mathf.PI / 2f + (R() - 0.5f) * 3.2f; dress.Ico(rr, 0x8d97a3, new Xf { x = Mathf.Cos(a) * 5.9f, y = 0.35f, z = Mathf.Sin(a) * 5.9f, rx = R() * 3f, ry = R() * 3f }, 0);
            }
            // far isles
            float[,] isles = { { -34, -52, 1.6f }, { 30, -64, 2.2f }, { 58, -40, 1.1f } };
            for (int i = 0; i < 3; i++)
            {
                float x = isles[i, 0], z = isles[i, 1], s = isles[i, 2];
                dress.Cone(6f * s, 7f * s, 9, 0x4aa35a, new Xf { x = x, y = 2.5f * s - 0.3f, z = z });
                dress.Cyl(7.5f * s, 8.4f * s, 1.2f, 12, 0xf0d58f, new Xf { x = x, y = 0f, z = z });
            }
            var lit = DWMaterials.Lit(false, true); var litNoRecv = DWMaterials.Lit(false, false); var litLeaf = DWMaterials.Lit(true, false);
            Obj("ground", Build(ground, "ground"), lit, null, false, true);
            Obj("dressing", Build(dress, "dressing"), litNoRecv, null, true, false);
            Obj("leaves", Build(leaves, "leaves"), litLeaf, null, true, false);

            // turntable group (rotates)
            turn = new GameObject("turntable").transform; turn.SetParent(root.transform, false); turn.localPosition = new Vector3(0f, 0.55f, 0f);
            var tt = new Mesher();
            var top = new Mesher();
            for (int k = 0; k < 8; k++)
            {
                float shade = 0.9f + ((k * 37) % 18) / 100f; int col = ((int)(185 * shade) << 16) | ((int)(143 * shade) << 8) | (int)(90 * shade);
                float z0 = -2.05f + k * (4.1f / 8f), z1 = z0 + 4.1f / 8f - 0.07f; float zc = (z0 + z1) / 2f, half = Mathf.Sqrt(Mathf.Max(0.01f, 2.05f * 2.05f - zc * zc));
                top.Box(half * 2f, 0.02f, z1 - z0, col, new Xf { y = 0.225f, z = zc });
            }
            tt.Cyl(2.05f, 2.2f, 0.22f, 40, 0x8a5a2e, new Xf { y = 0.11f });
            // rim: ring of small boxes
            for (int k = 0; k < 40; k++) { float a = k / 40f * Mathf.PI * 2f; tt.Box(0.4f, 0.12f, 0.14f, 0xffd60a, new Xf { x = Mathf.Cos(a) * 2.08f, y = 0.22f, z = Mathf.Sin(a) * 2.08f, ry = -a + Mathf.PI / 2f }); }
            Obj("tt", Build(tt, "tt"), litNoRecv, turn, true, true); Obj("tt-top", Build(top, "tt-top"), lit, turn, false, true);

            // ripples
            var ringMesh = new Mesher(); const int rseg = 56;
            for (int j = 0; j < rseg; j++)
            {
                float a0 = j / (float)rseg * Mathf.PI * 2f, a1 = (j + 1) / (float)rseg * Mathf.PI * 2f; Vector3 i0 = new Vector3(Mathf.Cos(a0) * 6.6f, 0f, Mathf.Sin(a0) * 6.6f), i1 = new Vector3(Mathf.Cos(a1) * 6.6f, 0f, Mathf.Sin(a1) * 6.6f), o0 = new Vector3(Mathf.Cos(a0) * 7.1f, 0f, Mathf.Sin(a0) * 7.1f), o1 = new Vector3(Mathf.Cos(a1) * 7.1f, 0f, Mathf.Sin(a1) * 7.1f);
                ringMesh.Tri(i0, o0, i1, 0xffffff); ringMesh.Tri(i1, o0, o1, 0xffffff);
            }
            var rm = Build(ringMesh, "ripple"); rippleR = new Renderer[4]; rippleM = new Material[4];
            for (int i = 0; i < 4; i++)
            {
                var mat = DWMaterials.New(DWMaterials.UnlitShader, "ripple" + i); mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", 0f); mat.SetFloat("_Fog", 1f); mat.renderQueue = 3000; owned.Add(mat);
                var o = Obj("ripple" + i, rm, mat, null, false, false); o.transform.position = new Vector3(0f, -0.27f, 0f); rippleR[i] = o.GetComponent<Renderer>(); rippleM[i] = mat;
            }

            // crab
            {
                var m = new Mesher(); int red = 0xe63946;
                m.Sphere(0.28f, red, new Xf { x = 0f, y = 0.22f, z = 0f, sx = 1.2f * 0.28f / 0.28f, sy = 0.62f, sz = 0.9f }, 10, 8);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Sphere(0.12f, red, new Xf { x = s * 0.42f, y = 0.34f, z = 0.22f, sx = 1.2f, sy = 0.9f, sz = 1f }, 8, 6);
                    m.Cyl(0.03f, 0.03f, 0.22f, 5, red, new Xf { x = s * 0.33f, y = 0.28f, z = 0.12f, rz = s * 1.0f });
                    m.Sphere(0.055f, 0xffffff, new Xf { x = s * 0.1f, y = 0.45f, z = 0.22f }, 6, 5); m.Cyl(0.02f, 0.02f, 0.14f, 4, red, new Xf { x = s * 0.1f, y = 0.36f, z = 0.22f });
                    m.Sphere(0.03f, 0x10243a, new Xf { x = s * 0.1f, y = 0.46f, z = 0.27f }, 5, 4);
                    for (int k = 0; k < 3; k++) m.Cyl(0.018f, 0.018f, 0.3f, 4, red, new Xf { x = s * 0.34f, y = 0.12f, z = -0.05f - k * 0.1f, rz = s * 0.9f });
                }
                var cm = new Mesher(); // crab built in unity space (symmetric), parent moves in mirrored x
                var go = Obj("crab", Build(m, "crab"), litNoRecv, null, true, false); crab = go.transform; crab.position = new Vector3(0f, 0.55f, 3.9f);
            }
            // boat
            {
                var m = Mesher.Web(); m.Box(2.4f, 0.5f, 0.9f, 0xff5a4f, new Xf { y = 0.2f }); m.Cyl(0.05f, 0.05f, 3.2f, 5, 0xf2efe6, new Xf { y = 1.9f });
                var sm = Mesher.Web(); sm.Tri(new Vector3(-0.35f, 0.6f, 0), new Vector3(-0.35f, 3.3f, 0), new Vector3(1.15f, 0.6f, 0), 0xfff7e0); sm.Tri(new Vector3(-0.35f, 0.6f, 0), new Vector3(1.15f, 0.6f, 0), new Vector3(-0.35f, 3.3f, 0), 0xfff7e0);
                var b = new GameObject("boat").transform; b.SetParent(root.transform, false); boat = b;
                Obj("hull", Build(m, "hull"), litNoRecv, b, true, false); Obj("sail", Build(sm, "sail"), litLeaf, b, true, false);
            }
            // clouds
            cloudT = new Transform[7]; cloudV = new float[7]; var cloudMat = DWMaterials.Unlit(null, false, false, 0f, 0f, "menu-cloud");
            for (int i = 0; i < 7; i++)
            {
                var m = new Mesher(); for (int k = 0; k < 4; k++) { float rr = 3f + R() * 2.4f; m.Ico(rr, 0xffffff, new Xf { x = k * 4.2f - 6f, y = R() * 1.4f, z = R() * 2f, sx = 1f, sy = 0.62f, sz = 1f }, 1); }
                var o = Obj("cloud" + i, Build(m, "cloud" + i), cloudMat, null, false, false); o.transform.position = new Vector3(-(-120f + R() * 240f), 30f + R() * 22f, -90f - R() * 70f); cloudT[i] = o.transform; cloudV[i] = 0.8f + R() * 1.2f;
            }
            // gulls
            gullT = new Transform[4]; gullWL = new Transform[4]; gullWR = new Transform[4]; var gullMat = DWMaterials.Unlit(null, false, true, 0f, 0f, "menu-gull");
            for (int i = 0; i < 4; i++)
            {
                var g = new GameObject("gull" + i).transform; g.SetParent(root.transform, false); g.localScale = Vector3.one * 1.2f; gullT[i] = g;
                var bm = new Mesher(); bm.Sphere(0.16f, 0xffffff, new Xf { sx = 0.7f, sy = 0.6f, sz = 1.4f }, 6, 5); bm.Cone(0.04f, 0.12f, 4, 0xffb703, new Xf { z = 0.26f, rx = Mathf.PI / 2f });
                Obj("body", Build(bm, "gullbody"), gullMat, g, false, false);
                var wm = new Mesher(); wm.Tri(new Vector3(0, 0, -0.14f), new Vector3(0.9f, 0, -0.14f), new Vector3(0, 0, 0.14f), 0xffffff); wm.Tri(new Vector3(0.9f, 0, -0.14f), new Vector3(0.9f, 0, 0.14f), new Vector3(0, 0, 0.14f), 0xffffff);
                var wmesh = Build(wm, "wing");
                var wl = new GameObject("wl").transform; wl.SetParent(g, false); wl.gameObject.AddComponent<MeshFilter>().sharedMesh = wmesh; wl.gameObject.AddComponent<MeshRenderer>().sharedMaterial = gullMat; gullWL[i] = wl;
                var wr = new GameObject("wr").transform; wr.SetParent(g, false); wr.localScale = new Vector3(-1f, 1f, 1f); wr.gameObject.AddComponent<MeshFilter>().sharedMesh = wmesh; wr.gameObject.AddComponent<MeshRenderer>().sharedMaterial = gullMat; gullWR[i] = wr;
            }
        }

        static void Oriented(Mesher m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int hex)
        {
            var cr = Vector3.Cross(b - a, c - a); if (cr.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(cr, outward) < 0f) m.Tri(a, c, b, hex); else m.Tri(a, b, c, hex);
        }

        static void AddTriM(Mesher m, Matrix4x4 mat, Vector3 a, Vector3 b, Vector3 c, int hex)
        {
            Vector3 A = mat.MultiplyPoint3x4(a), B = mat.MultiplyPoint3x4(b), C = mat.MultiplyPoint3x4(c); m.Tri(A, B, C, hex); m.Tri(A, C, B, hex);
        }

        /// <summary>Child offset inside a parent Xf (rotation of the parent applied to the local offset).</summary>
        static Xf Compose(Xf parent, float lx, float ly, float lz)
        {
            var p = parent.Matrix().MultiplyPoint3x4(new Vector3(lx, ly, lz)); return new Xf { x = p.x, y = p.y, z = p.z, rx = parent.rx, ry = parent.ry, rz = parent.rz };
        }

        void MakePalm(Mesher dress, Mesher leaves, float scale, float lean, float px, float py, float pz, float rotY)
        {
            var parent = new Xf { x = px, y = py, z = pz, ry = rotY, s = scale };
            const int segs = 7; const float H = 5.2f; Vector3 prev = Vector3.zero;
            for (int i = 0; i < segs; i++)
            {
                float t = (i + 1) / (float)segs; var next = new Vector3(lean * t * t * H, H * t, 0f); float len = (next - prev).magnitude; float r0 = 0.3f - i * 0.02f, r1 = 0.3f - (i + 1) * 0.02f;
                var mid = (prev + next) * 0.5f; var xf = new Xf { x = mid.x, y = mid.y, z = mid.z, rz = -Mathf.Atan2(next.x - prev.x, next.y - prev.y) };
                var pm = parent.Matrix() * xf.Matrix(); dress.Add(Prim.Cylinder(r1, r0, len, 7), pm, i % 2 == 1 ? 0x8a5a2e : 0xa0703c); prev = next;
            }
            Vector3 top = prev; int[] greens = { 0x3e9c45, 0x2f8a3c, 0x57b24b };
            var leaf = LeafTris(3.4f, 0.9f, 1.3f);
            for (int k = 0; k < 9; k++)
            {
                var xf = new Xf { x = top.x, y = top.y + 0.1f, z = top.z, rx = Mathf.PI / 2f - 0.35f - (k % 2) * 0.25f, ry = k / 9f * Mathf.PI * 2f };
                leaves.Add(leaf, parent.Matrix() * xf.Matrix(), greens[k % 3]);
            }
            for (int k = 0; k < 3; k++) { var xf = new Xf { x = top.x + Mathf.Cos(k * 2.1f) * 0.28f, y = top.y - 0.15f, z = Mathf.Sin(k * 2.1f) * 0.28f }; dress.Add(Prim.Sphere(0.22f, 8, 6), parent.Matrix() * xf.Matrix(), 0x6b4423); }
        }

        static Vector3[] LeafTris(float len, float w, float droop)
        {
            const int nx = 2, ny = 8; var grid = new Vector3[ny + 1, nx + 1];
            for (int iy = 0; iy <= ny; iy++)
                for (int ix = 0; ix <= nx; ix++)
                {
                    float x0 = (ix / (float)nx - 0.5f) * w; float t = iy / (float)ny;
                    float x = x0 * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 0.9f + 0.1f)) * 1.1f;
                    grid[iy, ix] = new Vector3(x, t * len, -t * t * droop - Mathf.Abs(x0) * 0.4f);
                }
            var o = new List<Vector3>();
            for (int iy = 0; iy < ny; iy++) for (int ix = 0; ix < nx; ix++)
                {
                    Vector3 a = grid[iy, ix], b = grid[iy, ix + 1], c = grid[iy + 1, ix], d = grid[iy + 1, ix + 1];
                    o.Add(a); o.Add(b); o.Add(c); o.Add(b); o.Add(d); o.Add(c); o.Add(a); o.Add(c); o.Add(b); o.Add(b); o.Add(c); o.Add(d);
                }
            return o.ToArray();
        }

        // ------------------------------------------------------------------ podium
        void BuildPodium()
        {
            podiumRoot = new GameObject("podium").transform; podiumRoot.SetParent(root.transform, false);
            float[] heights = { 1.7f, 1.15f, 0.7f }; float[] xs = { 0f, -2.5f, 2.5f }; int[] cols = { 0xffd60a, 0xd7e0ea, 0xe0925a };
            var lit = DWMaterials.Lit(false, true);
            for (int i = 0; i < 3; i++)
            {
                var m = Mesher.Web(); float hgt = heights[i];
                m.Box(2.1f, hgt, 2.1f, cols[i], new Xf { x = xs[i], y = hgt / 2f });
                m.Box(2.0f, 0.02f, 2.0f, 0xfff7e0, new Xf { x = xs[i], y = hgt + 0.01f });
                Digit(m, i + 1, xs[i], hgt * 0.5f, 1.06f);
                Obj("step" + (i + 1), Build(m, "step"), lit, podiumRoot, true, true);
                slots[i] = new Slot { x = xs[i], h = hgt, place = i + 1 };
            }
            // confetti: one dynamic mesh of 160 quads
            confMesh = new Mesh { name = "confetti" }; confMesh.MarkDynamic(); owned.Add(confMesh);
            confV = new Vector3[ConfN * 4]; confC = new Color[ConfN * 4]; confI = new int[ConfN * 6]; confD = new float[ConfN][];
            int[] pal = { 0xffd60a, 0xff5a4f, 0x16b8d9, 0x35d07f, 0x9b5de5, 0xf15bb5 };
            uint rs = 99; Func<float> R = () => Hash(ref rs);
            for (int i = 0; i < ConfN; i++)
            {
                var c = Hex.Linear(pal[i % pal.Length]); for (int k = 0; k < 4; k++) confC[i * 4 + k] = c;
                confI[i * 6] = i * 4; confI[i * 6 + 1] = i * 4 + 1; confI[i * 6 + 2] = i * 4 + 2; confI[i * 6 + 3] = i * 4 + 2; confI[i * 6 + 4] = i * 4 + 1; confI[i * 6 + 5] = i * 4 + 3;
                confD[i] = new float[] { (R() - 0.5f) * 12f, R() * 9f, (R() - 0.5f) * 6f + 1f, 1.4f + R() * 1.6f, R() * 6f, R() * 6f, R() * 6f, 1f + R() * 2f };
            }
            confMesh.vertices = confV; confMesh.colors = confC; confMesh.SetIndices(confI, MeshTopology.Triangles, 0); confMesh.bounds = new Bounds(Vector3.up * 4f, new Vector3(40f, 30f, 40f));
            var cm = DWMaterials.Unlit(null, false, true, 0f, 0f, "menu-confetti");
            Obj("confetti", confMesh, cm, podiumRoot, false, false);
            podiumRoot.gameObject.SetActive(false);
        }

        // blocky outlined numeral on the front of a podium step (5x7 pixel font, white with an ink outline)
        static readonly string[] Glyph1 = { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." };
        static readonly string[] Glyph2 = { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" };
        static readonly string[] Glyph3 = { ".###.", "#...#", "....#", "..##.", "....#", "#...#", ".###." };
        static void Digit(Mesher m, int n, float x, float y, float z)
        {
            var g = n == 1 ? Glyph1 : n == 2 ? Glyph2 : Glyph3; const float px = 0.2f;
            for (int pass = 0; pass < 2; pass++)
                for (int r = 0; r < 7; r++) for (int c = 0; c < 5; c++)
                    {
                        if (g[r][c] != '#') continue; float s = pass == 0 ? px * 1.5f : px * 0.98f;
                        m.Box(s, s, 0.02f, pass == 0 ? 0x10243a : 0xffffff, new Xf { x = x - (c - 2f) * px, y = y + (3f - r) * px, z = z + (pass == 0 ? 0f : 0.015f) });
                    }
        }

        // ------------------------------------------------------------------ content
        public void Show(string m)
        {
            mode = m; bool pod = m == "podium";
            podiumRoot.gameObject.SetActive(pod); turn.gameObject.SetActive(heroOn && !pod); crab.gameObject.SetActive(!pod);
        }

        public void SetHero(bool on) { heroOn = on; turn.gameObject.SetActive(on && mode != "podium"); }

        public void SetKart(string kartId, string driverId)
        {
            string key = kartId + "|" + driverId;
            if (key == kartKey && heroModel != null) return;
            bool sameKart = kartKey.Split('|')[0] == kartId; kartKey = key;
            ClearHero();
            heroModel = KartModelSource.Build(Karts.ById(kartId), Drivers.ById(driverId));
            heroModel.group.SetParent(heroT, false); heroModel.group.localPosition = Vector3.zero; heroModel.group.localScale = Vector3.one * 1.15f;
            foreach (var r in heroModel.renderers) if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
            pop = sameKart ? 0.82f : 0.5f;
        }

        void ClearHero()
        {
            if (heroModel == null) return;
            if (heroModel.dispose != null) heroModel.dispose(); UnityEngine.Object.Destroy(heroModel.group.gameObject); heroModel = null;
        }

        public void SetPodium(List<PodiumEntry> list)
        {
            foreach (var s in slots) if (s.model != null) { if (s.model.dispose != null) s.model.dispose(); UnityEngine.Object.Destroy(s.model.group.gameObject); s.model = null; }
            for (int i = 0; i < Mathf.Min(3, list.Count); i++)
            {
                var e = list[i]; var slot = slots[e.place - 1];
                var m = KartModelSource.Build(Karts.ById(e.kartId), Drivers.ById(e.driverId)); m.group.SetParent(podiumRoot, false);
                m.group.position = new Vector3(-slot.x, slot.h, 0.1f); m.group.rotation = Quaternion.Euler(0f, -(slot.place == 2 ? 0.45f : slot.place == 3 ? -0.45f : 0f) * Mathf.Rad2Deg, 0f);
                m.group.localScale = Vector3.one * 1.05f; foreach (var r in m.renderers) if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
                slot.model = m; slot.pop = 0f;
            }
        }

        public void SetView(float? x, float? y, float? zoom, string focus)
        {
            if (x.HasValue) vx = x.Value; if (y.HasValue) vy = y.Value; if (zoom.HasValue) vzoom = zoom.Value; if (focus != null) vfocus = focus;
        }

        public void SetShadows(bool on) { shadowsOn = on; sun.shadows = on ? LightShadows.Soft : LightShadows.None; }

        // ------------------------------------------------------------------ per frame
        public void Update(float dt)
        {
            dt = Mathf.Min(dt, 0.1f); t += dt;
            float k = 1f - Mathf.Exp(-dt * 5.5f);
            if (slot != null && slot.panel != null && panelRoot != null)
            {
                var r = slot.worldBound; float W = panelRoot.resolvedStyle.width, H = panelRoot.resolvedStyle.height;
                if (r.width > 8f && r.height > 8f && W > 1f && H > 1f)
                {
                    float kh = mode == "podium" ? 1.22f : 1.2f, kw = mode == "podium" ? 0.52f : 0.8f;
                    vx = (r.x + r.width / 2f) / W; vy = (r.y + r.height * (mode == "podium" ? 0.5f : 0.47f)) / H;
                    vzoom = Mathf.Max(0.35f, Mathf.Min(3f, Mathf.Min(kh * r.height / H, kw * r.width / H)));
                }
            }
            cx += (vx - cx) * k; cy += (vy - cy) * k; czoom += (vzoom - czoom) * k;
            cty += ((vfocus == "driver" ? 1.95f : 1.32f) - cty) * k; czf += ((vfocus == "driver" ? 1.5f : 1f) - czf) * k;
            // ambient life
            for (int i = 0; i < 4; i++) { float p = (t * 0.14f + i / 4f) % 1f; rippleR[i].transform.localScale = Vector3.one * (1f + p * 5.5f); rippleM[i].SetVector("_Color", new Vector4(1f, 1f, 1f, 0.5f * (1f - p) * Mathf.Min(1f, p * 6f))); }
            for (int i = 0; i < cloudT.Length; i++) { var p = cloudT[i].position; p.x -= cloudV[i] * dt; if (p.x < -150f) p.x = 150f; cloudT[i].position = p; }
            for (int i = 0; i < gullT.Length; i++)
            {
                float sp = 0.18f + i * 0.03f, ph = i * 1.7f, rr = 10f + i * 2.8f, yy = 6.5f + i * 0.9f; float a = t * sp + ph;
                gullT[i].position = new Vector3(-Mathf.Cos(a) * rr, yy + Mathf.Sin(t * 0.9f + ph) * 0.5f, Mathf.Sin(a) * rr - 6f); gullT[i].rotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                float f = Mathf.Sin(t * 7f + ph) * 0.55f * Mathf.Rad2Deg; gullWL[i].localRotation = Quaternion.Euler(0f, 0f, f); gullWR[i].localRotation = Quaternion.Euler(0f, 0f, -f);
            }
            boat.position = new Vector3(-(-22f + Mathf.Sin(t * 0.07f) * 14f), -0.1f + Mathf.Sin(t * 1.3f) * 0.05f, -22f); boat.rotation = Quaternion.Euler(0f, -0.3f * Mathf.Rad2Deg, -Mathf.Sin(t * 1.1f) * 0.04f * Mathf.Rad2Deg);
            crab.position = new Vector3(-Mathf.Sin(t * 0.5f) * 1.8f, 0.55f + Mathf.Abs(Mathf.Sin(t * 9f)) * 0.02f, 3.9f); crab.rotation = Quaternion.Euler(0f, -(Mathf.Cos(t * 0.5f) > 0f ? 0.25f : -0.25f) * Mathf.Rad2Deg, 0f);
            if (mode == "podium") UpdatePodium(dt); else UpdateDiorama(dt);
            PlaceCamera(dt, false);
        }

        void UpdateDiorama(float dt)
        {
            turn.Rotate(0f, -dt * 0.5f * Mathf.Rad2Deg, 0f, Space.Self);
            pop += (1f - pop) * (1f - Mathf.Exp(-dt * 11f)); float p = pop;
            if (heroModel != null)
            {
                float s = 1.15f * (1f + (1f - p) * -0.6f + Mathf.Sin(Mathf.Max(0f, p - 0.5f) * Mathf.PI * 2f) * 0.05f);
                heroModel.group.localScale = Vector3.one * Mathf.Max(0.2f, s);
                if (heroModel.body != null) heroModel.body.localPosition = new Vector3(0f, Mathf.Sin(t * 9f) * 0.008f, 0f);
                if (heroModel.animate != null) heroModel.animate(dt, Mathf.Sin(t * 0.8f) * 0.8f, 0f);
                float st = Mathf.Sin(t * 0.8f) * 0.8f * 0.45f * Mathf.Rad2Deg; if (heroModel.steerFL != null) heroModel.steerFL.localRotation = Quaternion.Euler(0f, st, 0f); if (heroModel.steerFR != null) heroModel.steerFR.localRotation = Quaternion.Euler(0f, st, 0f);
            }
            SetSun(new Vector3(7f, 11f, 8f), new Vector3(0f, 0.8f, 0f));
        }

        void UpdatePodium(float dt)
        {
            foreach (var s in slots)
            {
                if (s.model == null) continue;
                s.pop = Mathf.Min(1f, s.pop + dt * 1.6f); float rise = Mathf.Clamp01(s.pop * 1.4f - (4 - s.place) * 0.12f);
                float hop = s.place == 1 ? Mathf.Abs(Mathf.Sin(t * 3.2f)) * 0.22f : Mathf.Abs(Mathf.Sin(t * 2.6f + s.place)) * 0.07f;
                s.model.group.position = new Vector3(-s.x, s.h + hop, 0.1f); s.model.group.localScale = Vector3.one * 1.05f * (0.4f + 0.6f * rise);
                float yawWeb = Mathf.Sin(t * 0.9f + s.place) * 0.35f + (s.place == 2 ? 0.45f : s.place == 3 ? -0.45f : 0f);
                float cur = s.model.group.eulerAngles.y * Mathf.Deg2Rad; float target = -yawWeb; float d = Mathf.DeltaAngle(cur * Mathf.Rad2Deg, target * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                s.model.group.rotation = Quaternion.Euler(0f, (cur + d * Mathf.Min(1f, dt * 3f)) * Mathf.Rad2Deg, 0f);
                if (s.model.animate != null) s.model.animate(dt, Mathf.Sin(t * 1.7f + s.place) * 0.9f, 0f);
            }
            for (int i = 0; i < ConfN; i++)
            {
                var d = confD[i]; d[1] -= d[3] * dt; if (d[1] < -0.3f) d[1] = 9f + UnityEngine.Random.value * 2f;
                float x = -(d[0] + Mathf.Sin(t * 1.3f + d[4]) * d[7] * 0.6f), y = d[1], z = d[2];
                float ax = d[5] + t * 2.5f * (d[4] % 2f + 1f), az = d[6] + t * 1.7f;
                var q = Quaternion.Euler(ax * Mathf.Rad2Deg, 0f, az * Mathf.Rad2Deg); var c = new Vector3(x, y, z);
                confV[i * 4] = c + q * new Vector3(-0.08f, 0f, -0.13f); confV[i * 4 + 1] = c + q * new Vector3(0.08f, 0f, -0.13f); confV[i * 4 + 2] = c + q * new Vector3(-0.08f, 0f, 0.13f); confV[i * 4 + 3] = c + q * new Vector3(0.08f, 0f, 0.13f);
            }
            confMesh.vertices = confV;
            SetSun(new Vector3(6f, 10f, 9f), new Vector3(0f, 1f, 0f));
        }

        void SetSun(Vector3 from, Vector3 target)
        {
            var sd = from.normalized; Shader.SetGlobalVector("_DW_SunDir", new Vector4(sd.x, sd.y, sd.z, 0f)); sun.transform.SetPositionAndRotation(target + sd * 20f, Quaternion.LookRotation(-sd, Vector3.up));
        }

        void PlaceCamera(float dt, bool first)
        {
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height); bool podium = mode == "podium";
            float fov = 34f, fovR = fov * Mathf.Deg2Rad; float visH = podium ? 4.6f : 4.25f, heroW = podium ? 8.6f : 4.6f;
            float zoom = Mathf.Min(czoom, 0.92f * aspect * visH / heroW) * (podium ? 1f : czf);
            float dist = (visH / (2f * Mathf.Tan(fovR / 2f))) / zoom;
            float az = podium ? Mathf.Sin(t * 0.3f) * 0.12f : 0.55f + Mathf.Sin(t * 0.21f) * 0.22f;
            float ty = podium ? 1.7f : cty; float el = podium ? 0.2f : 0.2f + Mathf.Sin(t * 0.33f) * 0.03f;
            Vector3 pos = new Vector3(-Mathf.Sin(az) * Mathf.Cos(el) * dist, ty + Mathf.Sin(el) * dist, Mathf.Cos(az) * Mathf.Cos(el) * dist);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(0f, ty, 0f) - pos, Vector3.up));
            cam.fieldOfView = fov; cam.aspect = aspect;
            var P = Matrix4x4.Perspective(fov, aspect, cam.nearClipPlane, cam.farClipPlane);
            float dx = (cx - 0.5f) * 2f, dy = (0.5f - cy) * 2f;
            P.m02 = -dx; P.m12 = -dy;
            cam.projectionMatrix = P;
        }

        public void Dispose()
        {
            ClearHero();
            foreach (var s in slots) if (s != null && s.model != null) { if (s.model.dispose != null) s.model.dispose(); }
            cam.ResetProjectionMatrix(); cam.ResetAspect(); cam.clearFlags = prevClear; cam.backgroundColor = prevBg; cam.fieldOfView = prevFov;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (urp != null && prevShadowDist > 0f) urp.shadowDistance = prevShadowDist;
            if (root != null) UnityEngine.Object.Destroy(root);
            foreach (var o in owned) if (o != null) UnityEngine.Object.Destroy(o);
            owned.Clear();
        }
    }
}
