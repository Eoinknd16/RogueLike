using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Turns an imported multi-part model (FBX) into one mesh with a submesh per material, plus
    /// instancing-ready materials, so a whole horde can be drawn with a few instanced calls.
    /// Output goes next to the source as "&lt;name&gt;_Baked.asset" and "&lt;name&gt;_Mat_*.mat".
    /// Re-baking overwrites in place, so references stay valid.
    /// </summary>
    public static class ModelBaker
    {
        const string MenuPath = "Assets/Roguelike/Bake Model For Instancing";

        [MenuItem(MenuPath, true)]
        static bool CanBake() => Selection.activeObject is GameObject go && PrefabUtility.IsPartOfModelPrefab(go);

        [MenuItem(MenuPath)]
        static void BakeSelected()
        {
            var path = AssetDatabase.GetAssetPath(Selection.activeObject);
            var (mesh, mats) = Bake(path);
            Debug.Log($"Baked {path}: {mesh.vertexCount} vertices, {mesh.subMeshCount} submeshes, {mats.Length} materials.");
            EditorGUIUtility.PingObject(mesh);
        }

        /// <summary>Bakes the model at modelPath. Returns the mesh asset and its materials (one per submesh).</summary>
        public static (Mesh mesh, Material[] materials) Bake(string modelPath)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (source == null) throw new System.ArgumentException($"No model at {modelPath}");

            string dir = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(modelPath);

            // Instantiate at the origin so the importer's axis fix (rotation, scale) is baked in.
            var instance = (GameObject)Object.Instantiate(source);
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, instance.transform.rotation);

                // Rigged models: show the rest pose, not whatever the animator would sample.
                foreach (var a in instance.GetComponentsInChildren<Animator>()) a.enabled = false;

                // Group every submesh of every renderer by its material. Skinned meshes are baked
                // in their current (rest) pose first.
                var groups = new List<(Material src, List<CombineInstance> parts)>();
                var temp = new List<Mesh>();
                void AddRenderer(Renderer r, Mesh mesh, Matrix4x4 toWorld)
                {
                    var shared = r.sharedMaterials;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var mat = s < shared.Length ? shared[s] : null;
                        int g = groups.FindIndex(x => x.src == mat);
                        if (g < 0) { groups.Add((mat, new List<CombineInstance>())); g = groups.Count - 1; }
                        groups[g].parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = toWorld });
                    }
                }
                foreach (var mr in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) AddRenderer(mr, mf.sharedMesh, mf.transform.localToWorldMatrix);
                }
                foreach (var smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (smr.sharedMesh == null) continue;
                    var posed = new Mesh();
                    // With useScale false the posed vertices come out at world size in the renderer's
                    // rotated frame (checked against renderer bounds), so only position and rotation
                    // remain to apply.
                    smr.BakeMesh(posed, false);
                    temp.Add(posed);
                    var t = smr.transform;
                    AddRenderer(smr, posed, Matrix4x4.TRS(t.position, t.rotation, Vector3.one));
                }
                if (groups.Count == 0) throw new System.InvalidOperationException($"{modelPath} has no mesh renderers.");

                // Merge each group into one submesh: positions and normals go into world space.
                var verts = new List<Vector3>();
                var normals = new List<Vector3>();
                var subTris = new List<int[]>();
                var tmpV = new List<Vector3>();
                var tmpN = new List<Vector3>();
                foreach (var g in groups)
                {
                    var tris = new List<int>();
                    foreach (var ci in g.parts)
                    {
                        ci.mesh.GetVertices(tmpV);
                        ci.mesh.GetNormals(tmpN);
                        var nm = ci.transform.inverse.transpose;
                        // Copy only the vertices this submesh uses, so multi-material parts aren't duplicated whole.
                        var remap = new Dictionary<int, int>();
                        int Map(int v)
                        {
                            if (remap.TryGetValue(v, out int r)) return r;
                            r = verts.Count;
                            verts.Add(ci.transform.MultiplyPoint3x4(tmpV[v]));
                            normals.Add(tmpN.Count == tmpV.Count ? nm.MultiplyVector(tmpN[v]).normalized : Vector3.up);
                            remap[v] = r;
                            return r;
                        }
                        // A mirrored transform flips winding, so swap two indices to keep faces outward.
                        bool flip = ci.transform.determinant < 0f;
                        var src = ci.mesh.GetTriangles(ci.subMeshIndex);
                        for (int t = 0; t < src.Length; t += 3)
                        {
                            tris.Add(Map(src[t]));
                            tris.Add(Map(flip ? src[t + 2] : src[t + 1]));
                            tris.Add(Map(flip ? src[t + 1] : src[t + 2]));
                        }
                    }
                    subTris.Add(tris.ToArray());
                }

                var baked = new Mesh { name = name + "_Baked" };
                baked.indexFormat = verts.Count < 65535 ? IndexFormat.UInt16 : IndexFormat.UInt32;
                baked.SetVertices(verts);
                baked.SetNormals(normals);
                baked.subMeshCount = subTris.Count;
                for (int i = 0; i < subTris.Count; i++) baked.SetTriangles(subTris[i], i, false);
                baked.RecalculateBounds();
                foreach (var m in temp) Object.DestroyImmediate(m);

                var meshAsset = SaveOrReplace(baked, $"{dir}/{name}_Baked.asset");

                // Instancing-ready URP Lit copies of the source materials (flat colours).
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                var mats = new Material[groups.Count];
                for (int i = 0; i < groups.Count; i++)
                {
                    var src = groups[i].src;
                    string matName = src != null ? Sanitize(src.name) : $"Part{i}";
                    string matPath = $"{dir}/{name}_Mat_{matName}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(lit);
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    mat.shader = lit;
                    mat.enableInstancing = true;
                    if (src != null)
                    {
                        if (src.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                        else if (src.HasProperty("_Color")) mat.SetColor("_BaseColor", src.GetColor("_Color"));
                        if (src.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", src.GetFloat("_Smoothness"));
                        if (src.HasProperty("_Metallic")) mat.SetFloat("_Metallic", src.GetFloat("_Metallic"));
                    }
                    EditorUtility.SetDirty(mat);
                    mats[i] = mat;
                }

                AssetDatabase.SaveAssets();
                return (meshAsset, mats);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static Mesh SaveOrReplace(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        internal static string Sanitize(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }
    }
}
