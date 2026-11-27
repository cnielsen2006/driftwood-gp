// Time-trial ghosts (port of the data side of src/race/Ghost.js): record the player's transform at ~15 Hz, store it compactly, search it.
//
//   var rec = new GhostRecorder(race, 15f); race.AddEntity(rec);     ...after the run: GhostData g = rec.Export(time, lapTimes, laps);
//   Save.Instance.SetGhost(trackId, g);
//   var track = new GhostTrack(Save.Instance.Ghost(trackId));        track.TimeAt(dist) / GapAt(dist, time) / PoseAt(t, ...)   (GhostPlayer builds on it)
//
// Stored layout = the web layout, so ghosts are interchangeable with the web game: 5 x uint16 little endian per sample,
// base64 of the whole buffer:  x, y, z = (v + 1600) * 20 (5 cm)   heading = rad / 2pi * 65536 (wrapped)   dist = (d + 100) * 4 (25 cm).
// The Unity world is X-mirrored relative to the web game, so on the way in x_web = -x and heading_web = -heading (forward = (sin h, 0, cos h)
// in both); decoding converts back. In memory everything is in UNITY space.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    /// <summary>One recorded sample in Unity space (x, y, z metres, heading radians, d = race distance in metres).</summary>
    public struct GhostSample { public float x, y, z, h, d; }

    /// <summary>Decoded samples in Unity space as parallel arrays (n entries each; heading in [0, 2pi)).</summary>
    public sealed class GhostSamples { public int n; public float[] x = new float[0], y = new float[0], z = new float[0], h = new float[0], d = new float[0]; }

    public static class GhostCodec
    {
        public const int Stride = 5, BytesPerSample = 10;
        const double TAU = Math.PI * 2.0;
        static readonly byte[] NoBytes = new byte[0];

        static int Q16(double v)
        {
            if (double.IsNaN(v)) return 0;
            double r = Math.Floor(v + 0.5);          // JS Math.round: halves round up
            return r < 0 ? 0 : r > 65535 ? 65535 : (int)r;
        }
        static void Put(byte[] b, int o, int v) { b[o] = (byte)(v & 0xff); b[o + 1] = (byte)((v >> 8) & 0xff); }
        static int Get(byte[] b, int o) { return b[o] | (b[o + 1] << 8); }

        static void WriteSample(byte[] b, int i, float x, float y, float z, float h, float d)
        {
            int o = i * BytesPerSample;
            Put(b, o, Q16((-(double)x + 1600.0) * 20.0));
            Put(b, o + 2, Q16(((double)y + 1600.0) * 20.0));
            Put(b, o + 4, Q16(((double)z + 1600.0) * 20.0));
            double hw = -(double)h;                                            // Unity heading -> web heading
            Put(b, o + 6, Q16((((hw % TAU) + TAU) % TAU) / TAU * 65536.0) & 0xffff);
            Put(b, o + 8, Q16(((double)d + 100.0) * 4.0));
        }

        /// <summary>Encode Unity-space samples to the web base64 layout. count &lt; 0 = all.</summary>
        public static string Encode(IList<GhostSample> samples, int count = -1)
        {
            int n = samples == null ? 0 : (count < 0 ? samples.Count : Math.Min(count, samples.Count));
            var bytes = new byte[n * BytesPerSample];
            for (int i = 0; i < n; i++) { var s = samples[i]; WriteSample(bytes, i, s.x, s.y, s.z, s.h, s.d); }
            return Convert.ToBase64String(bytes);
        }

        public static string Encode(GhostSamples s)
        {
            int n = s == null ? 0 : s.n;
            var bytes = new byte[n * BytesPerSample];
            for (int i = 0; i < n; i++) WriteSample(bytes, i, s.x[i], s.y[i], s.z[i], s.h[i], s.d[i]);
            return Convert.ToBase64String(bytes);
        }

        /// <summary>Decode to Unity-space samples. n &gt; 0 limits the count (the data length limits it too). Bad / empty / short base64 gives 0 samples, never throws.</summary>
        public static GhostSamples Decode(string b64, int n)
        {
            var bytes = ToBytes(b64);
            int count = bytes.Length / BytesPerSample;
            if (n > 0 && n < count) count = n;
            var o = new GhostSamples { n = count, x = new float[count], y = new float[count], z = new float[count], h = new float[count], d = new float[count] };
            for (int i = 0; i < count; i++)
            {
                int p = i * BytesPerSample;
                o.x[i] = (float)(-(Get(bytes, p) / 20.0 - 1600.0));                   // web -> Unity: mirror X
                o.y[i] = (float)(Get(bytes, p + 2) / 20.0 - 1600.0);
                o.z[i] = (float)(Get(bytes, p + 4) / 20.0 - 1600.0);
                double hu = -(Get(bytes, p + 6) / 65536.0 * TAU);
                o.h[i] = (float)(((hu % TAU) + TAU) % TAU);
                o.d[i] = (float)(Get(bytes, p + 8) / 4.0 - 100.0);
            }
            return o;
        }

        static byte[] ToBytes(string b64)
        {
            if (string.IsNullOrEmpty(b64)) return NoBytes;
            try
            {
                string t = b64.Trim();
                int r = t.Length % 4;
                if (r == 2) t += "=="; else if (r == 3) t += "=";      // atob accepts unpadded input
                return Convert.FromBase64String(t);
            }
            catch (FormatException) { return NoBytes; }
        }
    }

    /// <summary>Records the player's kart while a race runs (web GhostRecorder). Add it with race.AddEntity(rec) before GO.</summary>
    public sealed class GhostRecorder : IRaceEntity
    {
        readonly Race race; readonly float hzValue;
        readonly List<GhostSample> samples = new List<GhostSample>();
        double next; bool done; float finishTime = -1f;

        public GhostRecorder(Race race, float hz = 15f)
        {
            this.race = race;
            hzValue = float.IsNaN(hz) ? 15f : Mathf.Clamp(hz, 1f, 60f);
        }

        public float Hz { get { return hzValue; } }
        public int SampleCount { get { return samples.Count; } }
        public IReadOnlyList<GhostSample> Samples { get { return samples; } }
        /// <summary>True once the player finished and the final sample was taken.</summary>
        public bool Done { get { return done; } }
        /// <summary>The player's finish time (race clock), or -1 before the finish.</summary>
        public float FinishTime { get { return finishTime; } }

        void Sample()
        {
            var p = race.player; var k = p.kart;
            samples.Add(new GhostSample { x = k.pos.x, y = k.pos.y, z = k.pos.z, h = k.heading, d = p.dist });
        }

        public void Update(float dt, Race r)
        {
            if (done) return;
            var p = r.player; if (p == null) return;
            if (r.phase == RacePhase.Countdown) return;
            if (p.finished) { Sample(); done = true; finishTime = p.finishTime; return; }
            double step = 1.0 / hzValue;
            while (r.time >= next) { Sample(); next += step; }
        }

        /// <summary>Save-ready ghost (pass to Save.SetGhost). `time` is the player's total race time (when &lt;= 0 the recorded finish time is used).</summary>
        public GhostData Export(float time, IList<float> lapTimes, int laps)
        {
            var p = race.player;
            var g = new GhostData
            {
                v = 1, time = MiniJson.FromFloat(time > 0f ? time : Mathf.Max(0f, finishTime)), laps = laps,
                kart = p.kartDef.id, driver = p.driverDef.id, hz = MiniJson.FromFloat(hzValue), n = samples.Count, data = GhostCodec.Encode(samples),
            };
            if (lapTimes != null) for (int i = 0; i < lapTimes.Count; i++) g.lapTimes.Add(MiniJson.FromFloat(lapTimes[i]));
            return g;
        }
    }

    /// <summary>A decoded ghost you can search by distance or play back by time (web GhostPlayer minus the rendering).</summary>
    public sealed class GhostTrack
    {
        public readonly GhostSamples samples;
        public readonly float hz, duration;
        readonly float[] dmax;      // running max of dist, so it is searchable even if the ghost reversed / respawned

        public GhostTrack(GhostData g) : this(GhostCodec.Decode(g.data, g.n), g.hz > 0 ? (float)g.hz : 15f, (float)g.time) { }

        public GhostTrack(GhostSamples samples, float hz, float duration)
        {
            this.samples = samples; this.hz = hz > 0f ? hz : 15f; this.duration = duration;
            dmax = new float[samples.n]; float m = -1e9f;
            for (int i = 0; i < samples.n; i++) { m = Math.Max(m, samples.d[i]); dmax[i] = m; }
        }

        public int n { get { return samples.n; } }

        /// <summary>Time (seconds into the run) at which the ghost reached total race distance `dist`.</summary>
        public float TimeAt(float dist)
        {
            int count = samples.n; if (count == 0) return 0f;
            if (dist <= dmax[0]) return 0f;
            if (dist >= dmax[count - 1]) return (count - 1) / hz;
            int lo = 0, hi = count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (dmax[mid] <= dist) lo = mid; else hi = mid; }
            double span = dmax[hi] - dmax[lo]; if (span == 0.0) span = 1.0;
            double a = (dist - dmax[lo]) / span;
            return (float)((lo + a) / hz);
        }

        /// <summary>Seconds the player is behind the ghost (+) or ahead of it (-) when at `dist` after `time` seconds.</summary>
        public float GapAt(float dist, float time) { return time - TimeAt(dist); }

        /// <summary>Interpolated position / heading (Unity space) at `t` seconds into the run (clamped to the recording). Heading interpolates the short way round.</summary>
        public void PoseAt(float t, out Vector3 pos, out float heading)
        {
            int count = samples.n;
            if (count == 0) { pos = Vector3.zero; heading = 0f; return; }
            float f = Mathf.Clamp(t * hz, 0f, count - 1);
            int i = (int)Mathf.Floor(f), j = Math.Min(count - 1, i + 1); float a = f - i;
            pos = new Vector3(Lerp(samples.x, i, j, a), Lerp(samples.y, i, j, a), Lerp(samples.z, i, j, a));
            float dh = samples.h[j] - samples.h[i];
            if (dh > Mathf.PI) dh -= 2f * Mathf.PI; else if (dh < -Mathf.PI) dh += 2f * Mathf.PI;
            heading = samples.h[i] + dh * a;
        }
        static float Lerp(float[] arr, int i, int j, float a) { return arr[i] + (arr[j] - arr[i]) * a; }
    }
}
