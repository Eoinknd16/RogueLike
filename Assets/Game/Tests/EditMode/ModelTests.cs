using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Roguelike.Tests
{
    /// <summary>The models built by code: faces the right way out, and normals that are normals.</summary>
    public class ModelTests
    {
        // Linings and thin sheets, meant to be seen from inside or both sides.
        static readonly HashSet<string> Known = new() { "Pip_Body", "Pip_Lid", "Worm_Jaws", "Crown_Raft", "People_Scarf", "People_Flag" };

        static IEnumerable<(string name, Mesh mesh)> Built()
        {
            foreach (var id in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Game/Art/LivingArsenal" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (path.EndsWith("_Mesh.asset")) yield return (Path.GetFileNameWithoutExtension(path).Replace("_Mesh", ""), AssetDatabase.LoadAssetAtPath<Mesh>(path));
            }
        }

        [Test]
        public void EveryNormalIsOne()
        {
            foreach (var (name, mesh) in Built())
                foreach (var n in mesh.normals)
                    if (!(Mathf.Abs(n.magnitude - 1f) < 0.02f)) { Assert.Fail($"{name} has a normal of {n}"); }
        }

        [Test]
        public void NothingSolidIsInsideOut()
        {
            var wrong = new List<string>();
            foreach (var (name, mesh) in Built())
                if (!Known.Contains(name) && InsideOut(mesh) is var n and > 0) wrong.Add($"{name}: {n}");
            Assert.IsEmpty(wrong, string.Join(", ", wrong));
        }

        // Counts closed pieces whose faces point inwards: the volume they wind round comes out negative.
        static int InsideOut(Mesh mesh)
        {
            var v = mesh.vertices;
            var t = mesh.triangles;
            var weld = new Dictionary<Vector3Int, int>();
            var parent = new List<int>();
            var at = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 4000f);
                if (!weld.TryGetValue(key, out int k)) { weld[key] = k = parent.Count; parent.Add(k); }
                at[i] = k;
            }
            int Find(int x)
            {
                while (parent[x] != x) x = parent[x] = parent[parent[x]];
                return x;
            }
            for (int i = 0; i < t.Length; i += 3)
            {
                parent[Find(at[t[i]])] = Find(at[t[i + 1]]);
                parent[Find(at[t[i + 1]])] = Find(at[t[i + 2]]);
            }
            var volume = new Dictionary<int, double>();
            var edges = new Dictionary<(int, int), int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = at[t[i]], b = at[t[i + 1]], c = at[t[i + 2]];
                if (a == b || b == c || a == c) continue;
                int piece = Find(a);
                volume.TryGetValue(piece, out double so);
                volume[piece] = so + Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]])) / 6.0;
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                {
                    var key = p < q ? (p, q) : (q, p);
                    edges.TryGetValue(key, out int n);
                    edges[key] = n + (p < q ? 1 : -1);
                }
            }
            var open = new HashSet<int>();
            foreach (var e in edges) if (e.Value != 0) open.Add(Find(e.Key.Item1));
            int wrong = 0;
            foreach (var p in volume) if (p.Value < -1e-5 && !open.Contains(p.Key)) wrong++;
            return wrong;
        }
    }
}
