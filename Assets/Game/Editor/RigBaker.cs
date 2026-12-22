using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Cuts a rigged model (FBX with a skeleton) into one rigid mesh per bone, so the horde renderer
    /// can move legs, eyes, jaws and claws while still drawing hundreds of creatures instanced.
    /// Output: "&lt;name&gt;_Rig.asset" next to the source, with the meshes inside it. Uses the same
    /// materials and model space as ModelBaker, so the family's model scale and offset still apply.
    /// Every vertex must follow a single bone (true for these rigid cartoon rigs).
    /// </summary>
    public static class RigBaker
    {
        const string EnemiesFolder = "Assets/Game/Art/LivingArsenal/Enemies";

        [MenuItem("Assets/Roguelike/Bake Enemy Rigs")]
        static void BakeAllMenu() => Debug.Log(BakeAllEnemies());

        /// <summary>Bakes every enemy FBX and hooks each rig up to the family that uses that model.</summary>
        public static string BakeAllEnemies()
        {
            var log = new System.Text.StringBuilder();
            var families = new List<EnemyFamilyConfig>();
            foreach (var guid in AssetDatabase.FindAssets("t:EnemyFamilyConfig"))
                families.Add(AssetDatabase.LoadAssetAtPath<EnemyFamilyConfig>(AssetDatabase.GUIDToAssetPath(guid)));

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { EnemiesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                var rig = Bake(path);
                int pieces = 0;
                foreach (var p in rig.parts) if (p.mesh != null) pieces++;
                log.Append($"{name}: {rig.parts.Count} bones, {pieces} pieces");
                foreach (var fam in families)
                {
                    if (fam.model.mesh == null || fam.model.mesh.name != name + "_Baked") continue;
                    fam.rig = rig;
                    EditorUtility.SetDirty(fam);
                    log.Append($" -> {fam.name}");
                }
                log.AppendLine();
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        public static CreatureRig Bake(string modelPath)
        {
            // Makes sure the instancing materials (and the single-mesh fallback) exist.
            ModelBaker.Bake(modelPath);

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            string dir = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(modelPath);

            var instance = (GameObject)Object.Instantiate(source);
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, instance.transform.rotation);
                foreach (var a in instance.GetComponentsInChildren<Animator>()) a.enabled = false;

                Transform root = null;
                foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Root") { root = t; break; }
                if (root == null) throw new System.InvalidOperationException($"{modelPath} has no bone called Root.");

                // Bones in depth-first order, so parents come first.
                var bones = new List<Transform>();
                var index = new Dictionary<Transform, int>();
                void Walk(Transform t)
                {
                    index[t] = bones.Count;
                    bones.Add(t);
                    foreach (Transform c in t) Walk(c);
                }
                Walk(root);

                // Faces modelled into the body (no bone of their own) become pieces of their own, so
                // they can move too: a mouth (by material) and, when there are no eye bones, the eyes.
                bool hasEyeBones = bones.Exists(b => b.name.StartsWith("Eye"));
                var virtualNames = new List<string>();
                var virtualParent = new List<int>();
                int Redirect(int bone, Material mat)
                {
                    if (bones[bone].name != "Body") return bone;
                    string m = mat.name.ToLowerInvariant();
                    string piece = m.Contains("mouth") || m.Contains("gum") ? "Mouth" : !hasEyeBones && m.Contains("amber") ? "Eye" : null;
                    if (piece == null) return bone;
                    int v = virtualNames.IndexOf(piece);
                    if (v < 0) { virtualNames.Add(piece); virtualParent.Add(bone); v = virtualNames.Count - 1; }
                    return bones.Count + v;
                }

                // Triangles sorted into buckets by bone, then by material.
                var buckets = new Dictionary<int, Dictionary<Material, Bucket>>();
                var tmpV = new List<Vector3>();
                var tmpN = new List<Vector3>();
                foreach (var smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (smr.sharedMesh == null) continue;
                    var weights = smr.sharedMesh.boneWeights;
                    var smrBones = smr.bones;
                    var shared = smr.sharedMaterials;
                    var posed = new Mesh();
                    smr.BakeMesh(posed, false);   // see ModelBaker: world size, renderer's rotation
                    var toModel = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    var nm = toModel.inverse.transpose;
                    bool flip = toModel.determinant < 0f;
                    posed.GetVertices(tmpV);
                    posed.GetNormals(tmpN);
                    for (int s = 0; s < posed.subMeshCount; s++)
                    {
                        var mat = s < shared.Length ? shared[s] : null;
                        if (mat == null) continue;
                        var tris = posed.GetTriangles(s);
                        for (int t = 0; t < tris.Length; t += 3)
                        {
                            int bone = 0;
                            if (weights.Length == tmpV.Count)
                            {
                                var b = smrBones[weights[tris[t]].boneIndex0];
                                if (b != null && index.TryGetValue(b, out int bi)) bone = bi;
                            }
                            bone = Redirect(bone, mat);
                            if (!buckets.TryGetValue(bone, out var byMat)) buckets[bone] = byMat = new Dictionary<Material, Bucket>();
                            if (!byMat.TryGetValue(mat, out var bucket)) byMat[mat] = bucket = new Bucket();
                            bucket.Add(smr, tris[t], toModel, nm, tmpV, tmpN);
                            bucket.Add(smr, flip ? tris[t + 2] : tris[t + 1], toModel, nm, tmpV, tmpN);
                            bucket.Add(smr, flip ? tris[t + 1] : tris[t + 2], toModel, nm, tmpV, tmpN);
                        }
                    }
                    Object.DestroyImmediate(posed);
                }

                string rigPath = $"{dir}/{name}_Rig.asset";
                var rig = AssetDatabase.LoadAssetAtPath<CreatureRig>(rigPath);
                if (rig == null)
                {
                    rig = ScriptableObject.CreateInstance<CreatureRig>();
                    AssetDatabase.CreateAsset(rig, rigPath);
                }
                foreach (var old in AssetDatabase.LoadAllAssetRepresentationsAtPath(rigPath))
                    if (old is Mesh) { AssetDatabase.RemoveObjectFromAsset(old); Object.DestroyImmediate(old, true); }

                rig.parts.Clear();
                for (int b = 0; b < bones.Count + virtualNames.Count; b++)
                {
                    bool real = b < bones.Count;
                    var t = real ? bones[b] : null;
                    var part = new CreatureRig.Part
                    {
                        bone = real ? t.name : virtualNames[b - bones.Count],
                        parent = real ? (t.parent != null && index.TryGetValue(t.parent, out int pi) ? pi : -1) : virtualParent[b - bones.Count],
                        pivot = real ? t.position : Vector3.zero,
                        materials = new Material[0],
                    };
                    if (buckets.TryGetValue(b, out var byMat))
                    {
                        var mesh = new Mesh { name = $"{name}_{part.bone}" };
                        var verts = new List<Vector3>();
                        var normals = new List<Vector3>();
                        var subs = new List<List<int>>();
                        var mats = new List<Material>();
                        foreach (var kv in byMat)
                        {
                            int baseIndex = verts.Count;
                            verts.AddRange(kv.Value.verts);
                            normals.AddRange(kv.Value.normals);
                            var tri = new List<int>(kv.Value.tris.Count);
                            foreach (int i in kv.Value.tris) tri.Add(i + baseIndex);
                            subs.Add(tri);
                            mats.Add(BakedMaterial(dir, name, kv.Key));
                        }
                        mesh.indexFormat = verts.Count < 65535 ? IndexFormat.UInt16 : IndexFormat.UInt32;
                        mesh.SetVertices(verts);
                        mesh.SetNormals(normals);
                        mesh.subMeshCount = subs.Count;
                        for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i, false);
                        mesh.RecalculateBounds();
                        AssetDatabase.AddObjectToAsset(mesh, rig);
                        part.mesh = mesh;
                        part.materials = mats.ToArray();
                        if (!real) part.pivot = mesh.bounds.center;   // a modelled-in face piece turns about its middle
                        part.reach = mesh.bounds.center - part.pivot;
                    }
                    rig.parts.Add(part);
                }
                EditorUtility.SetDirty(rig);
                AssetDatabase.SaveAssets();
                return rig;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // The instancing copy ModelBaker made of a source material.
        static Material BakedMaterial(string dir, string model, Material src)
        {
            string path = $"{dir}/{model}_Mat_{ModelBaker.Sanitize(src.name)}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) throw new System.InvalidOperationException($"Missing baked material {path}");
            return mat;
        }

        sealed class Bucket
        {
            public readonly List<Vector3> verts = new();
            public readonly List<Vector3> normals = new();
            public readonly List<int> tris = new();
            readonly Dictionary<(Object, int), int> remap = new();

            public void Add(Object owner, int v, Matrix4x4 toModel, Matrix4x4 nm, List<Vector3> srcV, List<Vector3> srcN)
            {
                if (!remap.TryGetValue((owner, v), out int r))
                {
                    r = verts.Count;
                    verts.Add(toModel.MultiplyPoint3x4(srcV[v]));
                    normals.Add(srcN.Count == srcV.Count ? nm.MultiplyVector(srcN[v]).normalized : Vector3.up);
                    remap[(owner, v)] = r;
                }
                tris.Add(r);
            }
        }
    }
}
