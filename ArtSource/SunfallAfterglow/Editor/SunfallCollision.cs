using System.IO;
using UnityEngine;
using UnityEditor;

namespace SunfallBasin
{
    public static class MapSetup
    {
        [MenuItem("Tools/Sunfall/Create map instance")]
        public static void Build()
        {
            string path = null;
            foreach (var id in AssetDatabase.FindAssets("Sunfall t:Model"))
            {
                string p = AssetDatabase.GUIDToAssetPath(id);
                if (p.EndsWith("/Sunfall.fbx") && File.Exists(Path.Combine(Path.GetDirectoryName(p), "SolidProps.fbx"))) {path = p; break;}
            }
            if (path == null) { Debug.LogError("Place Sunfall.fbx and SolidProps.fbx together under Assets."); return; }
            var root = new GameObject("Sunfall Basin");
            Undo.RegisterCreatedObjectUndo(root, "Build Sunfall Basin");
            int count = 0;
            foreach (string p in new [] {path, path.Replace("/Sunfall.fbx","/SolidProps.fbx")})
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset,root.transform);
                foreach(var filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    string n = filter.name;
                    bool proxy = n.StartsWith("Solid_");
                    if (proxy)
                    {
                        var renderer = filter.GetComponent<Renderer>();
                        if (renderer) { renderer.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); }
                    }
                    if (!(proxy || n.StartsWith("Terrain_") || n.StartsWith("Cliffs_") ||
                          n.StartsWith("Monuments_") || n.StartsWith("Ruins_"))) continue;
                    if (!filter.sharedMesh || filter.GetComponent<Collider>()) continue;
                    var col = Undo.AddComponent<MeshCollider>(filter.gameObject);
                    col.sharedMesh = filter.sharedMesh;
                    count++;
                }
            }
            Selection.activeGameObject = root;
            Debug.Log($"Sunfall added {count} static colliders. Add your controller at Trailhead.");
        }
    }
}
