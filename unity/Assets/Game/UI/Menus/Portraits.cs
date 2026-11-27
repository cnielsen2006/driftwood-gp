// Portraits: little 3D portraits of karts / drivers for the cards, rendered once into RenderTextures with a hidden camera and cached
// (port of src/ui/menus/portraits.js). The kart models come from KartModelSource.Factory, so the real models appear as soon as another branch wires them in
// (call Portraits.Clear() after swapping the factory).
//   Portraits.Kart(kartId, driverId) / Portraits.Driver(driverId, kartId) -> Texture (RenderTexture 288x216, transparent background)
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public static class Portraits
    {
        const int W = 288, H = 216;
        static readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();
        static Camera cam; static GameObject rig; static bool failed;
        static readonly Vector3 Stage = new Vector3(0f, 0f, 30000f);

        public static void Clear()
        {
            foreach (var rt in cache.Values) if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            cache.Clear();
        }

        static void Ensure()
        {
            if (cam != null) return;
            rig = new GameObject("PortraitRig") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(rig);
            cam = rig.AddComponent<Camera>();
            cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.fieldOfView = 26f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f; cam.allowHDR = false; cam.allowMSAA = true; cam.aspect = (float)W / H;
            var data = rig.AddComponent<UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = false;
        }

        public static Texture Kart(string kartId, string driverId = "pepper")
        {
            return Get("k:" + kartId + ":" + driverId, rt => Shoot(rt, kartId, driverId, new Vector3(0f, 3.3f, 7.4f), new Vector3(0f, 0.62f, 0f), 0.62f));
        }

        public static Texture Driver(string driverId, string kartId = "dune_hopper")
        {
            return Get("d:" + driverId + ":" + kartId, rt => Shoot(rt, kartId, driverId, new Vector3(0.9f, 1.62f, 2.05f), new Vector3(0f, 1f, 0f), 0.42f));
        }

        // The editor compiles shader variants asynchronously: the first kart ever drawn by the portrait camera can come out empty. It is simply
        // rendered once more a little later (players compile synchronously and never need this).
        static Func<RenderTexture, RenderTexture> redoMake; static RenderTexture redoRt; static float redoAt = -1f;

        static Texture Get(string key, Func<RenderTexture, RenderTexture> make)
        {
            RenderTexture rt; if (cache.TryGetValue(key, out rt) && rt != null && rt.IsCreated()) return rt;
            if (failed) return null;
            try
            {
                rt = make(null); cache[key] = rt;
                if (cache.Count == 1) { make(rt); redoMake = make; redoRt = rt; redoAt = Time.unscaledTime + 0.8f; }       // the very first draw of the shaders can come out empty: draw again at once (and once more shortly after)
                return rt;
            }
            catch (Exception e) { failed = true; Debug.LogWarning("portrait rendering failed: " + e.Message); return null; }
        }

        public static void Tick()
        {
            if (redoMake == null || Time.unscaledTime < redoAt) return;
            var m = redoMake; var rt = redoRt; redoMake = null; redoRt = null;
            try { if (rt != null && rt.IsCreated()) m(rt); } catch (Exception) { /* ignore */ }
        }

        // web camera numbers (three.js, x = driver's left) -> Unity: mirror x; web rotation.y -> -rotation.y
        static RenderTexture Shoot(RenderTexture reuse, string kartId, string driverId, Vector3 webCamPos, Vector3 webLook, float webYaw)
        {
            Ensure();
            var model = KartModelSource.Build(Karts.ById(kartId), Drivers.ById(driverId));
            var g = model.group; g.SetParent(rig.transform, false);
            g.position = Stage; g.rotation = Quaternion.Euler(0f, -webYaw * Mathf.Rad2Deg, 0f);
            var rt = reuse;
            if (rt == null) { rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "portrait-" + kartId + "-" + driverId, useMipMap = false, filterMode = FilterMode.Bilinear }; rt.Create(); }
            Vector3 pos = Stage + new Vector3(-webCamPos.x, webCamPos.y, webCamPos.z), look = Stage + new Vector3(-webLook.x, webLook.y, webLook.z);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
            cam.targetTexture = rt;
            // lighting: the shaders read global vectors; set the portrait light, render, restore (hemisphere 1.5, sun 2.6 from (-5, 8, 7) web = (5, 8, 7) Unity)
            var prev = Save4();
            const float invPi = 1f / Mathf.PI;
            var sd = new Vector3(5f, 8f, 7f).normalized; Shader.SetGlobalVector("_DW_SunDir", new Vector4(sd.x, sd.y, sd.z, 0f));
            var sc = Hex.Linear(0xfff0d0) * (2.6f * invPi); Shader.SetGlobalVector("_DW_SunColor", new Vector4(sc.r, sc.g, sc.b, 1f));
            var hs = Hex.Linear(0xdff3ff) * (1.5f * invPi); Shader.SetGlobalVector("_DW_HemiSky", new Vector4(hs.r, hs.g, hs.b, 1f));
            var hg = Hex.Linear(0xf3d9a2) * (1.5f * invPi); Shader.SetGlobalVector("_DW_HemiGround", new Vector4(hg.r, hg.g, hg.b, 1f));
            Shader.SetGlobalVector("_DW_FogParams", new Vector4(1e6f, 2e6f, 0f, 0f));
            try { cam.Render(); } finally { Restore(prev); cam.targetTexture = null; }
            if (model.dispose != null) model.dispose();
            g.gameObject.SetActive(false); UnityEngine.Object.Destroy(g.gameObject);      // inactive NOW: Destroy only takes effect at the end of the frame and the next portrait shares the stage
            return rt;
        }

        static readonly string[] Globals = { "_DW_SunDir", "_DW_SunColor", "_DW_HemiSky", "_DW_HemiGround", "_DW_FogColor", "_DW_FogParams" };
        static Vector4[] Save4() { var v = new Vector4[Globals.Length]; for (int i = 0; i < v.Length; i++) v[i] = Shader.GetGlobalVector(Globals[i]); return v; }
        static void Restore(Vector4[] v) { for (int i = 0; i < v.Length; i++) Shader.SetGlobalVector(Globals[i], v[i]); }
    }
}
