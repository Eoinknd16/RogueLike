using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Copies of low-poly meshes that carry a second, rounded normal next to their flat one, so a look can shade a
    /// faceted hood as one smooth shape. Corners sharper than the limit stay sharp. It rides in the tangent, which
    /// follows bones and which the toon shader has no other use for; w = 2 marks it.
    /// </summary>
    public static class SmoothMeshes
    {
        const float SharpestRounded = 66f;   // degrees between faces: bevels round off, box edges don't

        static readonly Dictionary<Mesh, Mesh> made = new();
        static readonly HashSet<Mesh> copies = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { made.Clear(); copies.Clear(); }

        /// <summary>The mesh with rounded normals added, or the same one if it can't be read.</summary>
        public static Mesh Of(Mesh source)
        {
            if (source == null || !source.isReadable || copies.Contains(source)) return source;
            if (made.TryGetValue(source, out var copy) && copy != null) return copy;
            copy = Object.Instantiate(source);
            copy.name = source.name;
            copy.SetTangents(Rounded(source));
            made[source] = copy;
            copies.Add(copy);
            return copy;
        }

        /// <summary>Everything under a model.</summary>
        public static void Swap(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.sharedMesh = Of(r.sharedMesh);
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) f.sharedMesh = Of(f.sharedMesh);
        }

        static List<Vector4> Rounded(Mesh mesh)
        {
            var verts = mesh.vertices;
            var normals = mesh.normals;
            // To a size of one first: some models are built a hundred times too small, and Unity calls their faces zero.
            float size = Mathf.Max(1e-9f, mesh.bounds.size.magnitude);
            for (int i = 0; i < verts.Length; i++) verts[i] /= size;
            const float grain = 1e-5f;   // nearer than this is the same point
            (int, int, int) Key(Vector3 v) => (Mathf.RoundToInt(v.x / grain), Mathf.RoundToInt(v.y / grain), Mathf.RoundToInt(v.z / grain));

            // Every face round each point in space, weighted by the angle it makes there.
            var faces = new Dictionary<(int, int, int), List<Vector3>>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                var tris = mesh.GetTriangles(s);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]], n = Vector3.Cross(b - a, c - a);
                    float area = Mathf.Sqrt((float)((double)n.x * n.x + (double)n.y * n.y + (double)n.z * n.z));
                    if (area < 1e-14f) continue;
                    n /= area;
                    void Add(Vector3 at, Vector3 p, Vector3 q)
                    {
                        var key = Key(at);
                        if (!faces.TryGetValue(key, out var list)) faces[key] = list = new List<Vector3>(6);
                        list.Add(n * Vector3.Angle((p - at) * 1000f, (q - at) * 1000f));
                    }
                    Add(a, b, c); Add(b, c, a); Add(c, a, b);
                }
            }

            float sharp = Mathf.Cos(SharpestRounded * Mathf.Deg2Rad);
            var result = new List<Vector4>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 own = i < normals.Length ? normals[i].normalized : Vector3.up, sum = Vector3.zero;
                if (faces.TryGetValue(Key(verts[i]), out var round))
                    foreach (var f in round) if (Vector3.Dot(f.normalized, own) >= sharp) sum += f;
                sum = sum.sqrMagnitude > 1e-12f ? sum.normalized : own;
                result.Add(new Vector4(sum.x, sum.y, sum.z, 2f));
            }
            return result;
        }
    }
}
