using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// A build only carries the kinds of shader it can see being used, and this game makes its materials, its fog and its
    /// post-processing as it runs. So they'd be there in the editor and gone in a build. This says to keep them.
    /// </summary>
    public static class BuildReady
    {
        const string Folder = "Assets/Game/Data/KeepForBuilds";
        static readonly string[] Looks = { "Assets/Game/Data/VisualConfig.asset", "Assets/Game/Data/SunfallLook.asset" };

        [MenuItem("Roguelike/Get Ready For A Build")]
        static void FromMenu() => Debug.Log(Fix());

        /// <summary>Puts right whatever Wrong would say. Gives what it did.</summary>
        public static string Fix()
        {
            // Fog's switched on by the game, never in the scene, so left to itself Unity leaves it out.
            var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            graphics.FindProperty("m_FogStripping").intValue = 1;   // what's ticked, not what's in the scenes
            foreach (var p in new[] { "m_FogKeepLinear", "m_FogKeepExp", "m_FogKeepExp2" }) graphics.FindProperty(p).boolValue = true;
            graphics.FindProperty("m_InstancingStripping").intValue = 2;   // keep them all: every creature's drawn that way
            graphics.ApplyModifiedPropertiesWithoutUndo();

            // The look's volume is made by the game too.
            var urp = GraphicsSettings.GetRenderPipelineSettings<URPShaderStrippingSetting>();
            if (urp != null) urp.stripUnusedPostProcessingVariants = false;
            foreach (var o in Resources.FindObjectsOfTypeAll<RenderPipelineGlobalSettings>()) EditorUtility.SetDirty(o);

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\', '/'), Path.GetFileName(Folder));
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var path in Looks)
            {
                var look = AssetDatabase.LoadAssetAtPath<VisualConfig>(path);
                if (look == null) continue;
                var keep = new List<Material> { Keep("See Through", lit, clear: true), Keep("Glowing", lit, glow: true), Keep("Plain", lit) };
                foreach (var (name, shader, clear) in new[] { ("Toon", look.toonShader, false), ("Puff", look.puffShader, false), ("Motes", look.motesShader, true), ("Water", look.waterShader, false), ("Sky", look.skyShader, false) })
                    if (shader != null) keep.Add(Keep(name, shader, clear));
                look.keepForBuilds = keep;
                EditorUtility.SetDirty(look);
            }
            AssetDatabase.SaveAssets();
            string left = Wrong();
            return left == null ? "Ready for a build." : "Still not right: " + left;
        }

        static Material Keep(string name, Shader shader, bool clear = false, bool glow = false)
        {
            string path = $"{Folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) AssetDatabase.CreateAsset(mat = new Material(shader), path);
            mat.shader = shader;
            mat.enableInstancing = true;
            if (clear)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            if (glow)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.white);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // or Unity turns it off again
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>What would be missing from a build. Null: nothing.</summary>
        public static string Wrong()
        {
            var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            if (graphics.FindProperty("m_FogStripping").intValue != 1 || !graphics.FindProperty("m_FogKeepExp2").boolValue) return "fog";
            if (graphics.FindProperty("m_InstancingStripping").intValue != 2) return "anything drawn in crowds";
            var urp = GraphicsSettings.GetRenderPipelineSettings<URPShaderStrippingSetting>();
            if (urp == null || urp.stripUnusedPostProcessingVariants) return "bloom and the rest of the look";
            foreach (var path in Looks)
            {
                var look = AssetDatabase.LoadAssetAtPath<VisualConfig>(path);
                if (look == null) continue;
                bool Has(Shader shader, string keyword) => look.keepForBuilds.Exists(m => m != null && m.shader == shader && m.enableInstancing && (keyword == null || m.IsKeywordEnabled(keyword)));
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                if (!Has(lit, "_SURFACE_TYPE_TRANSPARENT")) return "anything see-through";
                if (!Has(lit, "_EMISSION")) return "anything that glows, without the toon look";
                if (look.toonShader != null && !Has(look.toonShader, null)) return "the toon look";
                if (look.motesShader != null && !Has(look.motesShader, "_SURFACE_TYPE_TRANSPARENT")) return "the dust in the air";
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Game/Art" }))
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is ModelImporter { isReadable: false } model) return "the shape of " + model.assetPath + ", which the game has to be able to read";
            return null;
        }
    }
}
