// Ref-counted cache for shared meshes (port of acquire/release in util.js). A kart acquires its meshes on build and
// releases them on Dispose, so nothing another kart still uses is ever destroyed. Eight karts with the same body and
// palette share one body mesh set; drivers and wheels are cached by their own keys.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.KartModels
{
    internal interface IDestroyable { void DestroyAll(); }

    /// <summary>Diagnostic access to the shared caches (used by the tests).</summary>
    public static class KartModelCache
    {
        /// <summary>Number of cached entries still alive.</summary>
        public static int LiveEntries => ModelCache.Count;
        /// <summary>Sum of all reference counts.</summary>
        public static int TotalRefs => ModelCache.TotalRefs;
        /// <summary>Destroy every cached entry regardless of references (only for tests / domain teardown).</summary>
        public static void ForceClear() => ModelCache.Clear();
    }

    internal static class ModelCache
    {
        sealed class Entry { public object value; public int refs; }
        static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();

        public static int Count => cache.Count;
        public static int TotalRefs { get { int n = 0; foreach (var e in cache.Values) n += e.refs; return n; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();

        public static T Acquire<T>(string key, Func<T> factory) where T : class
        {
            if (!cache.TryGetValue(key, out var e)) { e = new Entry { value = factory(), refs = 0 }; cache[key] = e; }
            e.refs++;
            return (T)e.value;
        }

        public static void Release(string key)
        {
            if (!cache.TryGetValue(key, out var e)) return;
            if (--e.refs <= 0) { DestroyValue(e.value); cache.Remove(key); }
        }

        public static void Clear()
        {
            foreach (var e in cache.Values) DestroyValue(e.value);
            cache.Clear();
        }

        static void DestroyValue(object v)
        {
            if (v is Mesh m) DestroyMesh(m);
            else if (v is IDestroyable d) d.DestroyAll();
        }

        public static void DestroyMesh(Mesh m)
        {
            if (m == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(m); else UnityEngine.Object.DestroyImmediate(m);
        }

        public static void DestroyObject(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
