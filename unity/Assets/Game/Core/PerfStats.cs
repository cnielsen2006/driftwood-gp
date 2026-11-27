// Frame-time / draw-call / triangle statistics for the screenshot runner and quality tuning.
//   PerfStats.Sample(dt)   every frame (Bootstrap)       PerfStats.Take() -> summary of the frames since the last Take(), then resets
// Counters: in the editor UnityStats (batches, triangles incl. the shadow pass, set-pass calls); in DEVELOPMENT players ProfilerRecorder
// ("Draw Calls Count", "Triangles Count", "SetPass Calls Count"); in release players they are unavailable (-1) and only frame times are reported.
using System;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace DriftwoodGP
{
    public struct PerfSummary
    {
        public int frames; public float avgMs, p95Ms, maxMs, fps; public long batches, triangles, setPass, shadowCasters;
        public override string ToString()
        {
            return "frames=" + frames + " avgMs=" + avgMs.ToString("F2") + " p95Ms=" + p95Ms.ToString("F2") + " maxMs=" + maxMs.ToString("F2") + " fps=" + fps.ToString("F1") +
                   " batches=" + batches + " tris=" + triangles + " setPass=" + setPass + " shadowCasters=" + shadowCasters;
        }
    }

    public static class PerfStats
    {
        static readonly List<float> frames = new List<float>(4096);
#if !UNITY_EDITOR
        static ProfilerRecorder batchesRec, trisRec, setPassRec, shadowRec; static bool recStarted;
#endif

        public static void Sample(float dt) { if (frames.Count < 100000) frames.Add(dt * 1000f); }

        static void StartRecorders()
        {
#if !UNITY_EDITOR
            if (recStarted) return; recStarted = true;
            batchesRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            trisRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            setPassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            shadowRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
#endif
        }

        public static void Init() { StartRecorders(); }

        public static PerfSummary Take()
        {
            var s = new PerfSummary { frames = frames.Count, batches = -1, triangles = -1, setPass = -1, shadowCasters = -1 };
            if (frames.Count > 0)
            {
                var sorted = new List<float>(frames); sorted.Sort();
                float sum = 0f; foreach (var f in frames) sum += f;
                s.avgMs = sum / frames.Count; s.p95Ms = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.95f))]; s.maxMs = sorted[sorted.Count - 1]; s.fps = 1000f / Mathf.Max(0.01f, s.avgMs);
            }
            frames.Clear();
#if UNITY_EDITOR
            s.batches = UnityEditor.UnityStats.drawCalls; s.triangles = UnityEditor.UnityStats.triangles; s.setPass = UnityEditor.UnityStats.setPassCalls; s.shadowCasters = UnityEditor.UnityStats.shadowCasters;
#else
            if (batchesRec.Valid) s.batches = batchesRec.LastValue;
            if (trisRec.Valid) s.triangles = trisRec.LastValue;
            if (setPassRec.Valid) s.setPass = setPassRec.LastValue;
            if (shadowRec.Valid) s.shadowCasters = shadowRec.LastValue;
#endif
            return s;
        }
    }
}
