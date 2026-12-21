using UnityEditor;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Import rules for map packs under Assets/Game/Art/Maps/: file units at scale 1, hierarchy kept,
    /// no automatic colliders (the map builder adds them at runtime), no animation, and the 4K
    /// terrain atlas the pack asks for.
    /// </summary>
    public class MapImport : AssetPostprocessor
    {
        const string Root = "Assets/Game/Art/Maps/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var m = (ModelImporter)assetImporter;
            if (!m.importSettingsMissing) return;   // first import only; later edits in the Inspector stick
            m.globalScale = 1f;
            m.useFileScale = true;
            m.addCollider = false;
            m.isReadable = true;                    // ground height and walkability are sampled from the meshes
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = false;
            m.importCameras = false;
            m.importLights = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var t = (TextureImporter)assetImporter;
            if (!t.importSettingsMissing) return;
            t.maxTextureSize = 4096;
            t.mipmapEnabled = true;
            t.anisoLevel = 8;
        }
    }
}
