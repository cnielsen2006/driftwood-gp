// MeshChunker: static scenery arrives as a few huge merged meshes (the whole terrain, the whole road, all the palms ...) and Unity can only frustum-cull a renderer as a
// whole, so every frame paid for the entire track - in the main pass AND in the shadow pass. Splitting those meshes into grid cells (default 128 m, by triangle centroid in the
// XZ plane) makes the camera draw only the cells it can see; the shadow pass only the ones inside the shadow distance. Triangles per frame drop to a third on a mobile tier.
// Same material / shadow settings for every chunk (SRP batcher keeps the draw calls cheap). Chunks own their meshes (ChunkOwner destroys them with the GameObject).
//   var go = MeshChunker.Make("terrain", parent, mesh, material, cast, receive);      // same signature as MeshUtil.Make; returns the group object holding the chunks
//   MeshChunker.Cell                                                                  // metres, set from the quality tier before an environment is built
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DriftwoodGP
{
    /// <summary>Destroys the mesh with its GameObject (Unity never frees meshes created in code on its own).</summary>
    public sealed class ChunkOwner : MonoBehaviour { public Mesh mesh; void OnDestroy() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } } }

    public static class MeshChunker
    {
        public static float Cell = 128f;
        public const int MinTriangles = 1500;

        public static int CellOf(float v, float cell) { return Mathf.FloorToInt(v / cell); }

        /// <summary>Split `src` into grid cells and create one renderer per cell under a new group object `name`. Small meshes (or cell &lt;= 0) get a single renderer. The source mesh is
        /// destroyed (callers must not keep using it); the group object is returned so the caller can still find / toggle it.</summary>
        public static GameObject Make(string name, Transform parent, Mesh src, Material mat, bool cast, bool receive, float cell = -1f)
        {
            if (src == null) return null;
            if (cell < 0f) cell = Cell;
            int tris = 0; for (int s = 0; s < src.subMeshCount; s++) tris += (int)(src.GetIndexCount(s) / 3);
            if (cell <= 0f || tris < MinTriangles || src.subMeshCount != 1)
            {
                var one = MeshUtil.Make(name, parent, src, mat, cast, receive); one.AddComponent<ChunkOwner>().mesh = src; return one;
            }
            var group = new GameObject(name); if (parent != null) group.transform.SetParent(parent, false);
            var verts = new List<Vector3>(); var nrm = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var idx = new List<int>();
            src.GetVertices(verts); src.GetNormals(nrm); src.GetColors(col); src.GetUVs(0, uv); src.GetTriangles(idx, 0);
            bool hasN = nrm.Count == verts.Count, hasC = col.Count == verts.Count, hasUv = uv.Count == verts.Count;
            var chunks = new Dictionary<long, Chunk>();
            for (int t = 0; t < idx.Count; t += 3)
            {
                Vector3 a = verts[idx[t]], b = verts[idx[t + 1]], c = verts[idx[t + 2]];
                int cx = CellOf((a.x + b.x + c.x) / 3f, cell), cz = CellOf((a.z + b.z + c.z) / 3f, cell); long key = (long)cx * 100003L + cz;
                Chunk ch; if (!chunks.TryGetValue(key, out ch)) { ch = new Chunk(); chunks[key] = ch; }
                for (int k = 0; k < 3; k++)
                {
                    int vi = idx[t + k]; int ni;
                    if (!ch.map.TryGetValue(vi, out ni))
                    {
                        ni = ch.v.Count; ch.map[vi] = ni; ch.v.Add(verts[vi]);
                        if (hasN) ch.n.Add(nrm[vi]); if (hasC) ch.c.Add(col[vi]); if (hasUv) ch.u.Add(uv[vi]);
                    }
                    ch.i.Add(ni);
                }
            }
            foreach (var kv in chunks)
            {
                var ch = kv.Value; var m = new Mesh { name = name };
                if (ch.v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(ch.v); if (hasN) m.SetNormals(ch.n); if (hasC) m.SetColors(ch.c); if (hasUv) m.SetUVs(0, ch.u);
                m.SetIndices(ch.i, MeshTopology.Triangles, 0); m.RecalculateBounds();
                var go = MeshUtil.Make(name + "_" + kv.Key, group.transform, m, mat, cast, receive); go.AddComponent<ChunkOwner>().mesh = m;
            }
            if (Application.isPlaying) Object.Destroy(src); else Object.DestroyImmediate(src);
            return group;
        }

        sealed class Chunk { public readonly Dictionary<int, int> map = new Dictionary<int, int>(); public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Color> c = new List<Color>(); public readonly List<Vector2> u = new List<Vector2>(); public readonly List<int> i = new List<int>(); }
    }
}
