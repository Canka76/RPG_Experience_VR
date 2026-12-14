using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.5 – Menu "LightSouls/Art/Create TMP Font Assets": builds the static Cinzel Decorative Bold and
    /// Spectral (Regular + SemiBold bold weight) SDF font assets into <see cref="TmpFontAssetBuilder.OutputFolder"/>
    /// and verifies all Turkish glyphs are baked into the character tables.
    /// </summary>
    public static class TmpFontAssetMenu
    {
        const string k_MenuPath = "LightSouls/Art/Create TMP Font Assets";

        [MenuItem(k_MenuPath)]
        static void CreateTmpFontAssets()
        {
            var title = BuildAndLog(TmpFontAssetBuilder.CinzelSourcePath, TmpFontAssetBuilder.TitleFontAssetPath);
            var bodyRegular = BuildAndLog(TmpFontAssetBuilder.SpectralRegularSourcePath, TmpFontAssetBuilder.BodyFontAssetPath);
            var bodySemiBold = BuildAndLog(TmpFontAssetBuilder.SpectralSemiBoldSourcePath, TmpFontAssetBuilder.BodyBoldFontAssetPath);

            TmpFontAssetBuilder.AssignBoldWeight(bodyRegular, bodySemiBold);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Art] TMP SDF font assets saved to '{TmpFontAssetBuilder.OutputFolder}'.");
        }

        static TMP_FontAsset BuildAndLog(string sourcePath, string outputPath)
        {
            var asset = TmpFontAssetBuilder.BuildStaticSdf(sourcePath, outputPath, out var missing);
            if (asset == null)
                return null;

            var missingRequired = FindMissingRequiredChars(asset);
            var missingSummary = string.IsNullOrEmpty(missing) ? "<none>" : missing;
            Debug.Log($"[Art] '{asset.name}' ({asset.atlasPopulationMode}): glyphs={asset.glyphTable.Count}, " +
                      $"chars={asset.characterTable.Count}, missingCharacters='{missingSummary}', " +
                      $"missingRequiredTurkish='{missingRequired}'.", asset);
            return asset;
        }

        static string FindMissingRequiredChars(TMP_FontAsset asset)
        {
            var required = TmpFontAssetBuilder.TurkishCharacters + "•";
            var missing = new StringBuilder();
            foreach (var ch in required)
            {
                if (!asset.HasCharacter(ch, searchFallbacks: false))
                    missing.Append(ch);
            }

            return missing.Length == 0 ? "<none>" : missing.ToString();
        }
    }
}
