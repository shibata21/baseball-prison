using UnityEditor;
using UnityEngine;

// Import settings for the game's sounds (Assets/Resources/Audio): mono, Vorbis, modest quality,
// to keep the Web build small. The long ambience loop stays compressed in memory.
public class AudioImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
        var imp = (AudioImporter)assetImporter;
        imp.forceToMono = true;
        imp.loadInBackground = false;
        bool loop = assetPath.Contains("ambience");
        var s = imp.defaultSampleSettings;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = loop ? 0.35f : 0.5f;
        s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.preloadAudioData = true;
        imp.defaultSampleSettings = s;
    }
}
