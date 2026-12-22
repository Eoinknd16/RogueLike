using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Where a body graft's pieces sit on a hero. Worked out once for each pair, on a copy of the hero standing
    /// at rest: every piece is pressed against the body until it touches, so one set of numbers fits all six.
    /// </summary>
    public static class HeroFit
    {
        public struct Placed
        {
            public int piece;
            public string bone;
            public bool mirrored;
            /// <summary>The first piece, or close beside it on the same side: what the graft is off the body, and where it goes in.</summary>
            public bool main;
            /// <summary>On its bone.</summary>
            public Vector3 at, scale, rimAt, rimScale;
            public Quaternion turn, rimTurn;
            /// <summary>In the hero's space, standing at rest: facing +Z, feet at zero.</summary>
            public Vector3 restAt, restScale, faces;
            public Quaternion restTurn;
        }

        // Pieces this near the first count as one lump with it, metres.
        const float Together = 0.24f;

        static readonly Dictionary<(GameObject, GraftConfig), List<Placed>> known = new();

        // Play sessions share memory here, and the numbers may have been tuned since the last one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => known.Clear();

        public static List<Placed> Of(in PrefabModel hero, GraftConfig graft)
        {
            var key = (hero.prefab, graft);
            if (known.TryGetValue(key, out var placed)) return placed;
            return known[key] = Measure(hero, graft);
        }

        static List<Placed> Measure(in PrefabModel hero, GraftConfig graft)
        {
            var found = new List<Placed>();
            if (!hero.IsSet || graft.worn.Count == 0) return found;
            var root = new GameObject("Fitting").transform;
            root.position = new Vector3(0f, -3000f, 0f);
            var model = hero.Spawn(root, "Hero");
            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);
            var (verts, tris) = Skin(model);
            var marker = new GameObject("Marker").transform;

            for (int i = 0; i < graft.worn.Count; i++)
            {
                var p = graft.worn[i];
                if (!p.model.IsSet) continue;
                for (int side = 0; side < (p.both ? 2 : 1); side++)
                {
                    bool mirrored = side == 1;
                    string name = mirrored ? Other(p.bone) : p.bone;
                    if (!bones.TryGetValue(name, out var bone)) { Debug.LogWarning($"{graft.displayName}: {hero.prefab.name} has no bone '{name}'."); continue; }
                    Vector3 Side(Vector3 v) => mirrored ? new Vector3(-v.x, v.y, v.z) : v;
                    Vector3 at = bone.position + Side(p.from), press = Side(p.press), faces = Vector3.up;
                    if (press.sqrMagnitude > 1e-6f)
                    {
                        // Comes in from outside, twice as far as it's meant to need.
                        faces = -press.normalized;
                        if (Cast(verts, tris, at - press, press.normalized, press.magnitude * 2f, out float far, out Vector3 normal))
                        {
                            at += press.normalized * (far - press.magnitude);
                            faces = normal;
                        }
                    }
                    var lean = press.sqrMagnitude > 1e-6f ? Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(-press.normalized, faces), p.follow) : Quaternion.identity;
                    var turn = Quaternion.Euler(p.model.rotation);
                    if (mirrored) turn = new Quaternion(turn.x, -turn.y, -turn.z, turn.w);
                    var place = new Placed { piece = i, bone = name, mirrored = mirrored, faces = faces, restTurn = lean * turn, restScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f) * p.model.scale };
                    Vector3 where = at + lean * Side(p.model.offset);
                    place.restAt = where - root.position;
                    place.main = !mirrored && (found.Count == 0 || Vector3.Distance(place.restAt, found[0].restAt) < Together);
                    (place.at, place.turn, place.scale) = On(bone, marker, where, place.restTurn, place.restScale);
                    (place.rimAt, place.rimTurn, place.rimScale) = On(bone, marker, at, Quaternion.FromToRotation(Vector3.up, faces), Vector3.one * p.raw);
                    found.Add(place);
                }
            }
            Object.DestroyImmediate(marker.gameObject);
            Object.DestroyImmediate(root.gameObject);
            return found;
        }

        // The same place, as the bone sees it.
        static (Vector3, Quaternion, Vector3) On(Transform bone, Transform marker, Vector3 at, Quaternion turn, Vector3 scale)
        {
            marker.SetParent(null, false);
            marker.SetPositionAndRotation(at, turn);
            marker.localScale = scale;
            marker.SetParent(bone, true);
            return (marker.localPosition, marker.localRotation, marker.localScale);
        }

        static string Other(string bone) => bone.EndsWith("_L") ? bone[..^2] + "_R" : bone.EndsWith("_R") ? bone[..^2] + "_L" : bone;

        // Everything the hero is made of, in the world, as it stands.
        static (Vector3[], int[]) Skin(GameObject model)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var baked = new Mesh();
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh;
                if (r is SkinnedMeshRenderer skinned) { skinned.BakeMesh(baked, true); mesh = baked; }
                else mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                int first = verts.Count;
                foreach (var v in mesh.vertices) verts.Add(r.transform.TransformPoint(v));
                foreach (int t in mesh.triangles) tris.Add(first + t);
            }
            Object.DestroyImmediate(baked);
            return (verts.ToArray(), tris.ToArray());
        }

        static bool Cast(Vector3[] verts, int[] tris, Vector3 from, Vector3 way, float reach, out float far, out Vector3 normal)
        {
            far = reach;
            normal = -way;
            bool any = false;
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = verts[tris[i]], e1 = verts[tris[i + 1]] - a, e2 = verts[tris[i + 2]] - a, h = Vector3.Cross(way, e2);
                float det = Vector3.Dot(e1, h);
                if (Mathf.Abs(det) < 1e-10f) continue;
                Vector3 s = from - a, q = Vector3.Cross(s, e1);
                float u = Vector3.Dot(s, h) / det, v = Vector3.Dot(way, q) / det, t = Vector3.Dot(e2, q) / det;
                if (u < 0f || v < 0f || u + v > 1f || t <= 0f || t >= far) continue;
                far = t;
                normal = Vector3.Cross(e1, e2).normalized;
                any = true;
            }
            if (Vector3.Dot(normal, way) > 0f) normal = -normal;
            return any;
        }
    }
}
