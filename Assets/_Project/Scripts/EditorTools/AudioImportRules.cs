#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// ============================================================================
// LABYRINTHE D'ÉCHO - Réglages d'import des sons (Assets/_Project/ThirdParty/Audio/)
//
// Tout en mono, sans chargement en arrière-plan.
//  - Ambiances (Ambiance/)   : Streaming, Vorbis 55 %, 22 050 Hz sur Android.
//  - Murmure                 : Compressed In Memory, Vorbis 60 %.
//  - Sons courts (pas, portes, cris) : Decompress On Load, ADPCM, préchargés.
// ============================================================================
public class AudioImportRules : AssetPostprocessor
{
    private const string AUDIO_ROOT = "Assets/_Project/ThirdParty/Audio/";

    private void OnPreprocessAudio()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.StartsWith(AUDIO_ROOT)) return;
        AudioImporter ai = (AudioImporter)assetImporter;
        ai.forceToMono = true;
        ai.loadInBackground = false;

        bool ambiance = path.Contains("/Ambiance/");
        bool whisper = Path.GetFileNameWithoutExtension(path) == "murmure";
        AudioImporterSampleSettings s = ai.defaultSampleSettings;
        s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        if (ambiance)
        {
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.55f;
            s.preloadAudioData = false;
        }
        else if (whisper)
        {
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            s.preloadAudioData = false;
        }
        else
        {
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.ADPCM;
            s.preloadAudioData = true;
        }
        ai.defaultSampleSettings = s;

        if (ambiance)
        {
            AudioImporterSampleSettings android = s;
            android.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            android.sampleRateOverride = 22050;
            ai.SetOverrideSampleSettings("Android", android);
        }
        else
        {
            ai.ClearSampleSettingOverride("Android");
        }
    }
}
#endif
