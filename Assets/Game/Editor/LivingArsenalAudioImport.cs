using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Import rules for the Living Arsenal sound pack: short effects decompress on load (ADPCM, mono) so they
    /// start instantly; ambience beds and gait loops stay compressed (Vorbis) and keep their stereo.
    /// </summary>
    public class LivingArsenalAudioImport : AssetPostprocessor
    {
        const string Folder = "Assets/Game/Art/LivingArsenal/Audio/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (AudioImporter)assetImporter;
            bool bed = assetPath.Contains("/Ambience/") || assetPath.Contains("/Loops/");
            var s = importer.defaultSampleSettings;
            if (bed)
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                importer.forceToMono = false;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                importer.forceToMono = true;
            }
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
        }
    }
}
