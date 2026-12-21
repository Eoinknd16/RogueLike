using UnityEngine;
using UnityEditor;
namespace SunfallBasin
{
    public static class SunfallDust
    {
        [MenuItem("Tools/Sunfall/Add drifting dust to selected camera")]
        public static void AddDust()
        {
            var parent = Selection.activeTransform;
            if (!parent || !parent.gameObject.scene.IsValid() || !parent.GetComponent<Camera>()) {
                Debug.LogWarning("Select a scene camera first.");
                return;
            }
            if (parent.Find("Sunfall Dust")) return;
            var shader = Shader.Find("Sunfall/Motes");
            if (!shader || !shader.isSupported) { Debug.LogWarning("Sunfall/Motes shader unavailable."); return; }
            var path = System.IO.Path.ChangeExtension(AssetDatabase.GetAssetPath(shader),".mat");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) {
                if (System.IO.File.Exists(path)) return;
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat,path);
            }
            var go = new GameObject("Sunfall Dust");
            Undo.RegisterCreatedObjectUndo(go,"Add desert dust");
            go.transform.SetParent(parent,false);
            go.transform.localPosition = Vector3.forward * 10;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.startSpeed = 0;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2,5);
            main.startSize = new ParticleSystem.MinMaxCurve(.025f,.105f);
            main.startColor = new Color(1,.79f,.43f,.52f);
            main.maxParticles = 360;
            var emission = ps.emission;
            emission.rateOverTime = 62;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(23,9,16);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(.43f,1.22f);
            velocity.y = new ParticleSystem.MinMaxCurve(-.12f,.29f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.24f,.27f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new [] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new [] { new GradientAlphaKey(0,0), new GradientAlphaKey(1,.25f), new GradientAlphaKey(0,1) });
            fade.color = new ParticleSystem.MinMaxGradient(g);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }
    }
}
