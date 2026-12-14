using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.5 – Builds static TextMeshPro SDF font assets with full ASCII, Turkish letters and quest-scroll
    /// punctuation, saving atlas textures and materials as sub-assets inside <see cref="OutputFolder"/>.
    /// </summary>
    public static class TmpFontAssetBuilder
    {
        public const string OutputFolder = "Assets/LightSouls/Data/Fonts";
        public const string CinzelSourcePath = "Assets/ThirdParty/Fonts/CinzelDecorative/CinzelDecorative-Bold.ttf";
        public const string SpectralRegularSourcePath = "Assets/ThirdParty/Fonts/Spectral/Spectral-Regular.ttf";
        public const string SpectralSemiBoldSourcePath = "Assets/ThirdParty/Fonts/Spectral/Spectral-SemiBold.ttf";

        public const string TitleFontAssetPath = OutputFolder + "/CinzelDecorative-Bold SDF.asset";
        public const string BodyFontAssetPath = OutputFolder + "/Spectral-Regular SDF.asset";
        public const string BodyBoldFontAssetPath = OutputFolder + "/Spectral-SemiBold SDF.asset";

        public const string TurkishCharacters = "İıŞşĞğÇçÖöÜü";
        public const string ExtraPunctuation = "•–—’“”…";

        const int k_SamplingPointSize = 90;
        const int k_AtlasPadding = 9;
        const int k_AtlasSize = 1024;
        const int k_BoldWeightIndex = 7; // TextMeshPro weight table slot 7 = Bold (700)

        /// <summary>Printable ASCII (0x20–0x7E) plus Turkish letters and typographic punctuation.</summary>
        public static string BuildCharacterSet()
        {
            var builder = new StringBuilder(0x7E - 0x20 + 1 + TurkishCharacters.Length + ExtraPunctuation.Length);
            for (var code = 0x20; code <= 0x7E; code++)
                builder.Append((char)code);

            builder.Append(TurkishCharacters);
            builder.Append(ExtraPunctuation);
            return builder.ToString();
        }

        /// <summary>
        /// Builds (or updates in place, keeping GUIDs) a static 1024×1024 SDFAA font asset from <paramref name="sourceFontPath"/>.
        /// </summary>
        public static TMP_FontAsset BuildStaticSdf(string sourceFontPath, string outputAssetPath, out string missingCharacters)
        {
            missingCharacters = string.Empty;
            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(sourceFontPath);
            if (sourceFont == null)
            {
                Debug.LogError($"[Art] Source font not found at '{sourceFontPath}'.");
                return null;
            }

            EditorAssetUtility.EnsureFolder(OutputFolder);

            var built = TMP_FontAsset.CreateFontAsset(
                sourceFont, k_SamplingPointSize, k_AtlasPadding,
                GlyphRenderMode.SDFAA, k_AtlasSize, k_AtlasSize,
                AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: false);

            if (built == null)
            {
                Debug.LogError($"[Art] Could not create TMP FontAsset from '{sourceFontPath}'.");
                return null;
            }

            built.TryAddCharacters(BuildCharacterSet(), out missingCharacters, includeFontFeatures: true);
            built.atlasPopulationMode = AtlasPopulationMode.Static;

            var baseName = System.IO.Path.GetFileNameWithoutExtension(outputAssetPath);
            built.name = baseName;

            if (built.atlasTextures != null)
            {
                for (var i = 0; i < built.atlasTextures.Length; i++)
                {
                    var atlas = built.atlasTextures[i];
                    if (atlas == null)
                        continue;

                    atlas.name = i == 0 ? $"{baseName} Atlas" : $"{baseName} Atlas {i}";
                    if (atlas.isReadable)
                        atlas.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                }
            }

            if (built.material != null)
                built.material.name = $"{baseName} Material";

            return SaveOrUpdateAsset(built, outputAssetPath);
        }

        /// <summary>Assigns <paramref name="boldFont"/> as the Bold (700) typeface of <paramref name="regularFont"/>.</summary>
        public static void AssignBoldWeight(TMP_FontAsset regularFont, TMP_FontAsset boldFont)
        {
            if (regularFont == null || boldFont == null)
                return;

            var weights = regularFont.fontWeightTable;
            if (weights == null || weights.Length <= k_BoldWeightIndex)
                return;

            weights[k_BoldWeightIndex].regularTypeface = boldFont;
            EditorUtility.SetDirty(regularFont);
        }

        static TMP_FontAsset SaveOrUpdateAsset(TMP_FontAsset built, string outputAssetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outputAssetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(built, outputAssetPath);
                AttachSubAssets(built, built);
                EditorUtility.SetDirty(built);
                return built;
            }

            RemoveExistingSubAssets(existing, outputAssetPath);

            EditorUtility.CopySerialized(built, existing);
            existing.atlasPopulationMode = AtlasPopulationMode.Static;
            AttachSubAssets(built, existing);
            existing.ReadFontAssetDefinition();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(built);
            return existing;
        }

        static void AttachSubAssets(TMP_FontAsset source, TMP_FontAsset targetAsset)
        {
            if (source.atlasTextures != null)
            {
                foreach (var atlas in source.atlasTextures)
                {
                    if (atlas != null)
                        AssetDatabase.AddObjectToAsset(atlas, targetAsset);
                }
            }

            if (source.material != null)
                AssetDatabase.AddObjectToAsset(source.material, targetAsset);
        }

        static void RemoveExistingSubAssets(TMP_FontAsset existing, string assetPath)
        {
            foreach (var subAsset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (subAsset == null || subAsset == existing)
                    continue;

                if (subAsset is Texture2D || subAsset is Material)
                {
                    AssetDatabase.RemoveObjectFromAsset(subAsset);
                    Object.DestroyImmediate(subAsset, allowDestroyingAssets: true);
                }
            }
        }
    }
}
