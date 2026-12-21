using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Imports every clip under Assets/LightSouls/Audio/Sfx/ the Quest way: short one-shots, so mono, decompressed on
    /// load (no decode cost when played) and Vorbis at quality 70 to keep the build small.
    /// </summary>
    public sealed class SfxImportSettings : AssetPostprocessor
    {
        public const string SfxFolder = "Assets/LightSouls/Audio/Sfx/";
        const float k_VorbisQuality = 0.7f;

        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(SfxFolder))
                return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = false;
            importer.ambisonic = false;

            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = k_VorbisQuality;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }
    }
}
