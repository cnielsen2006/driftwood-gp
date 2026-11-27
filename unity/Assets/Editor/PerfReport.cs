// Static scene cost per track (no rendering): builds every track's environment and logs the triangle count per renderer group, biggest first.
//   bash tools/unity.sh run DriftwoodGP.Editor.PerfReport.Run [-mobileTier]        (log lines start with [PERF])
// Triangles of the whole scene are what the camera pays for only when everything is visible: the in-game numbers come from tools/shots.sh (UnityStats).
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Editor
{
    public static class PerfReport
    {
        public static void Run()
        {
            bool mobile = Array.IndexOf(Environment.GetCommandLineArgs(), "-mobileTier") >= 0;
            var q = Quality.Resolve(new SaveSettings(), mobile, 2400);
            foreach (var id in new[] { "coconut_cove", "mossy_ruins", "lantern_pier", "cinder_peak", "glacier_bay", "wreckers_reef" })
            {
                var track = new Track(TrackRegistry.Get(id)); var root = new GameObject("perf");
                var env = SceneEnvironment.Build(track, Themes.Get(track.themeId), root.transform, new EnvOptions { shadows = q.shadows, shadowSize = q.shadowSize, propDensity = q.propDensity });
                var byName = new Dictionary<string, long>(); var count = new Dictionary<string, int>(); long total = 0; int meshes = 0, casters = 0; long casterTris = 0;
                foreach (var mf in env.root.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    long t = 0; for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) t += mf.sharedMesh.GetIndexCount(s) / 3;
                    string n = mf.gameObject.name; int c; count.TryGetValue(n, out c); count[n] = c + 1; long b; byName.TryGetValue(n, out b); byName[n] = b + t; total += t; meshes++;
                    var r = mf.GetComponent<MeshRenderer>(); if (r != null && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) { casters++; casterTris += t; }
                }
                var list = new List<KeyValuePair<string, long>>(byName); list.Sort((a, b) => b.Value.CompareTo(a.Value));
                var sb = new StringBuilder("[PERF] " + id + (mobile ? " (mobile)" : "") + " meshes=" + meshes + " tris=" + total + " shadowCasterMeshes=" + casters + " casterTris=" + casterTris + " | ");
                for (int i = 0; i < Math.Min(9, list.Count); i++) sb.Append(list[i].Key + "x" + count[list[i].Key] + "=" + list[i].Value / 1000 + "k  ");
                Debug.Log(sb.ToString());
                env.Dispose(); UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
