// Driftwood GP audio - sfx cache: every one-shot is synthesised once (offline, on a background thread at Init) and turned into a
// mono AudioClip on the main thread, a few per frame. If a sound is requested before its clip exists it is rendered on demand.
using System;
using System.Threading;
using UnityEngine;

namespace DriftwoodGP.Audio
{
    internal sealed class SfxBank
    {
        readonly string[] names;
        readonly float[][] data;
        readonly AudioClip[] clips;
        readonly object[] locks;
        readonly int sampleRate;
        Thread worker;
        volatile bool cancel;
        public int Ready { get; private set; }

        public SfxBank(string[] sfxNames, int sampleRate)
        {
            names = sfxNames; this.sampleRate = sampleRate;
            data = new float[names.Length][]; clips = new AudioClip[names.Length]; locks = new object[names.Length];
            for (int i = 0; i < locks.Length; i++) locks[i] = new object();
        }

        public int IndexOf(string name) { return Array.IndexOf(names, name); }

        public void StartBackgroundRender()
        {
            if (worker != null) return;
            worker = new Thread(() =>
            {
                for (int i = 0; i < names.Length && !cancel; i++)
                {
                    try { Render(i); } catch (Exception) { /* a failed recipe must not kill the others; GetClip retries on demand */ }
                }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "DriftwoodGP sfx synth" };
            worker.Start();
        }

        public void Cancel() { cancel = true; }

        void Render(int i)
        {
            lock (locks[i])
            {
                if (data[i] == null && clips[i] == null) data[i] = OfflineRender.SfxClipData(names[i], sampleRate);
            }
        }

        AudioClip MakeClip(int i)
        {
            float[] d = data[i];
            if (d == null || d.Length == 0) return null;
            var clip = AudioClip.Create("sfx_" + names[i], d.Length, 1, sampleRate, false);
            clip.SetData(d, 0);
            clips[i] = clip; data[i] = null; Ready++;
            return clip;
        }

        /// <summary>main thread: returns the clip, rendering it right now if the worker has not reached it yet</summary>
        public AudioClip GetClip(int i)
        {
            if ((uint)i >= (uint)names.Length) return null;
            if (clips[i] != null) return clips[i];
            lock (locks[i])
            {
                if (clips[i] != null) return clips[i];
                if (data[i] == null) data[i] = OfflineRender.SfxClipData(names[i], sampleRate);
                return MakeClip(i);
            }
        }

        /// <summary>main thread, every frame: convert finished renders into clips (at most `max` per call)</summary>
        public void Pump(int max)
        {
            for (int i = 0; i < names.Length && max > 0; i++)
            {
                if (clips[i] != null || data[i] == null) continue;
                lock (locks[i]) { if (clips[i] == null && data[i] != null) { MakeClip(i); max--; } }
            }
        }

        public void Destroy()
        {
            cancel = true;
            for (int i = 0; i < clips.Length; i++) if (clips[i] != null) { UnityEngine.Object.Destroy(clips[i]); clips[i] = null; }
        }
    }
}
