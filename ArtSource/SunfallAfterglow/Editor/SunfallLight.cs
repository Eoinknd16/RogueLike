using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace SunfallBasin
{
    public static class SunfallLight
    {
        [MenuItem("Tools/Sunfall/Apply late afternoon lighting")]
        public static void Apply()
        {
            var key = RenderSettings.sun;
            if (!key)
                foreach (var l in Object.FindObjectsOfType<Light>())
                    if (l.type == LightType.Directional && l.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()) { key = l; break; }
            if (!key) {
                var sun = new GameObject("Sunfall Sun");
                Undo.RegisterCreatedObjectUndo(sun,"Add Sunfall Sun");
                key = sun.AddComponent<Light>();
            }
            Undo.RecordObject(key,"Set Sunfall lighting");
            Undo.RecordObject(key.transform,"Aim Sunfall Sun");
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.LookRotation(new Vector3(1f,-.56f,.48f));
            key.color = new Color(1f,.88f,.72f);
            key.intensity = 1.45f;
            key.shadows = LightShadows.Soft;
            RenderSettings.sun = key;
            var shader = Shader.Find("Sunfall/Afterglow");
            if (shader && shader.isSupported) {
                string path = System.IO.Path.ChangeExtension(AssetDatabase.GetAssetPath(shader),".mat");
                var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!sky && !System.IO.File.Exists(path)) {
                    sky = new Material(shader);
                    AssetDatabase.CreateAsset(sky,path);
                }
                if (sky && sky.shader == shader) RenderSettings.skybox = sky;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.57f,.65f,.91f);
            RenderSettings.ambientEquatorColor = new Color(.72f,.55f,.61f);
            RenderSettings.ambientGroundColor = new Color(.48f,.29f,.30f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(1f,.71f,.64f);
            RenderSettings.fogDensity = .00245f;
            EditorSceneManager.MarkSceneDirty(key.gameObject.scene);
        }
    }
}
