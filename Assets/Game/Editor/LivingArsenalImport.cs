using UnityEditor;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Import settings for the Living Arsenal pack (Assets/Game/Art/LivingArsenal), following its README:
    /// Generic rigs, Idle and Move clips loop, Attack doesn't. Environment props have no rig.
    /// To re-apply after changing this file, right-click the folder and pick Reimport.
    /// </summary>
    public class LivingArsenalImport : AssetPostprocessor
    {
        const string Root = "Assets/Game/Art/LivingArsenal/";

        bool InPack => assetPath.StartsWith(Root) && assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);
        bool IsStatic => assetPath.StartsWith(Root + "Environment/");

        void OnPreprocessModel()
        {
            if (!InPack) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = IsStatic ? ModelImporterAnimationType.None : ModelImporterAnimationType.Generic;
            importer.importAnimation = !IsStatic;
            importer.isReadable = true;  // The instancing baker reads vertices.
            importer.importCameras = false;
            importer.importLights = false;
        }

        void OnPreprocessAnimation()
        {
            if (!InPack || IsStatic) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (var clip in clips)
            {
                string n = clip.name.ToLowerInvariant();
                clip.loopTime = n.EndsWith("idle") || n.EndsWith("move");
                // Short readable names: "Armature|Idle" -> "Idle".
                int bar = clip.name.LastIndexOf('|');
                if (bar >= 0) clip.name = clip.name.Substring(bar + 1);
            }
            importer.clipAnimations = clips;
        }
    }
}
