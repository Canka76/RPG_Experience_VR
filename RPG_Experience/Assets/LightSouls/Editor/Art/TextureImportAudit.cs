using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G2 – Audits and optionally fixes texture import settings across all active game scenes and managed art folders.
    /// Produces a report at <c>Temp/TextureImportAudit.txt</c> and a summary in the Console.
    /// </summary>
    public static class TextureImportAudit
    {
        const string k_DryRunMenu = "LightSouls/Art/Texture Import Audit (Dry Run)";
        const string k_ApplyMenu = "LightSouls/Art/Texture Import Audit (Apply)";
        const string k_ReportRelativePath = "Temp/TextureImportAudit.txt";
        const string k_StandalonePlatform = "Standalone";
        const string k_AndroidPlatform = "Android";

        static readonly string[] s_ScenePaths =
        {
            "Assets/Sahne Dosyaları/AnaScene.unity",
            "Assets/Sahne Dosyaları/Orman.unity",
            "Assets/LightSouls/Scenes/Hub.unity",
            "Assets/LightSouls/Scenes/WolfArena.unity"
        };

        static readonly string[] s_ArtFolders =
        {
            "Assets/Sahne Dosyaları",
            "Assets/ThirdParty/PolyHaven",
            "Assets/ThirdParty/AmbientCG"
        };

        [MenuItem(k_DryRunMenu)]
        public static void RunDryRun() => Run(applyChanges: false);

        [MenuItem(k_ApplyMenu)]
        public static void RunApply() => Run(applyChanges: true);

        static void Run(bool applyChanges)
        {
            var candidates = CollectCandidateTexturePaths();
            var slotCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var changeTypeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var lines = new List<string>(candidates.Count);

            var excludedCount = 0;
            var inScopeCount = 0;
            var modifiedCount = 0;
            var unchangedCount = 0;

            var modeLabel = applyChanges ? "APPLIED" : "DRY RUN";
            var actionWord = applyChanges ? "applied" : "would-change";
            var title = applyChanges ? "Texture Import Audit (Apply)" : "Texture Import Audit (Dry Run)";

            try
            {
                if (applyChanges)
                    AssetDatabase.StartAssetEditing();

                for (var i = 0; i < candidates.Count; i++)
                {
                    var path = candidates[i];
                    if (applyChanges && (i % 5 == 0 || i == candidates.Count - 1))
                        EditorUtility.DisplayProgressBar(title, path, (float)i / Math.Max(1, candidates.Count));

                    if (TextureImportAuditRules.IsExcludedPath(path))
                    {
                        excludedCount++;
                        continue;
                    }

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null)
                        continue;

                    if (IsExcludedImporter(importer, path))
                    {
                        excludedCount++;
                        continue;
                    }

                    inScopeCount++;
                    var changes = AuditOne(importer, path, applyChanges, out var slotLabel);
                    Increment(slotCounts, slotLabel);

                    if (changes.Count == 0)
                    {
                        unchangedCount++;
                        lines.Add($"{path} | slot={slotLabel} | unchanged");
                        continue;
                    }

                    modifiedCount++;
                    foreach (var change in changes)
                        Increment(changeTypeCounts, ExtractChangeKey(change));

                    lines.Add($"{path} | slot={slotLabel} | {actionWord} | {string.Join("; ", changes)}");
                }
            }
            finally
            {
                if (applyChanges)
                {
                    EditorUtility.ClearProgressBar();
                    AssetDatabase.StopAssetEditing();
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh();
                }
            }

            var reportPath = WriteReport(modeLabel, inScopeCount, modifiedCount, unchangedCount, excludedCount,
                slotCounts, changeTypeCounts, lines);

            var consoleSummary = new StringBuilder();
            consoleSummary.AppendLine($"[TextureImportAudit] {modeLabel}: inScope={inScopeCount}, {actionWord}={modifiedCount}, unchanged={unchangedCount}, excluded={excludedCount}");
            consoleSummary.AppendLine($"By slot: {FormatCounts(slotCounts)}");
            consoleSummary.AppendLine($"By change type: {FormatCounts(changeTypeCounts)}");
            consoleSummary.AppendLine($"Report: {reportPath}");
            Debug.Log(consoleSummary.ToString());
        }

        static List<string> CollectCandidateTexturePaths()
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var scenePath in s_ScenePaths)
            {
                if (!File.Exists(Path.GetFullPath(scenePath)))
                    continue;

                var deps = AssetDatabase.GetDependencies(scenePath, recursive: true);
                foreach (var dep in deps)
                {
                    if (TextureImportAuditRules.IsExcludedPath(dep))
                        continue;

                    if (AssetImporter.GetAtPath(dep) is TextureImporter)
                        paths.Add(dep.Replace('\\', '/'));
                }
            }

            var existingFolders = s_ArtFolders.Where(AssetDatabase.IsValidFolder).ToArray();
            if (existingFolders.Length > 0)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture", existingFolders))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                    if (!TextureImportAuditRules.IsExcludedPath(path))
                        paths.Add(path);
                }
            }

            return paths.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static bool IsExcludedImporter(TextureImporter importer, string path)
        {
            if (importer.textureShape == TextureImporterShape.TextureCube)
                return true;

            switch (importer.textureType)
            {
                case TextureImporterType.Sprite:
                case TextureImporterType.GUI:
                case TextureImporterType.Lightmap:
                case TextureImporterType.DirectionalLightmap:
                case TextureImporterType.Shadowmask:
                case TextureImporterType.Cookie:
                case TextureImporterType.Cursor:
                    return true;
            }

            return TextureImportAuditRules.IsExcludedNoMipUtility(path, importer.mipmapEnabled);
        }

        static List<string> AuditOne(TextureImporter importer, string path, bool applyChanges, out string slotLabel)
        {
            var changes = new List<string>();
            var fileName = Path.GetFileNameWithoutExtension(path);
            var isAlreadyNormal = importer.textureType == TextureImporterType.NormalMap;
            TextureImportAuditRules.ClassifyTexture(fileName, isAlreadyNormal, out slotLabel, out var category);

            importer.GetSourceTextureWidthAndHeight(out var srcW, out var srcH);
            var targetDefaultMax = TextureImportAuditRules.GetDefaultMaxSize(srcW, srcH);
            var targetStandaloneMax = TextureImportAuditRules.GetStandaloneMaxSize(srcW, srcH);
            var targetAndroidMax = TextureImportAuditRules.GetAndroidMaxSize(path);
            var targetAniso = TextureImportAuditRules.GetAnisoLevel(path);

            var isNormal = category == TextureImportAuditRules.CategoryNormal;
            var isMask = category == TextureImportAuditRules.CategoryMask;
            var isBaseColor = category == TextureImportAuditRules.CategoryBaseColor;

            // Core texture type / color space rules (applied BEFORE platform overrides).
            if (isNormal)
            {
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    changes.Add($"textureType:{importer.textureType}->NormalMap");
                    if (applyChanges) importer.textureType = TextureImporterType.NormalMap;
                }
            }
            else if (isMask)
            {
                if (importer.textureType != TextureImporterType.Default)
                {
                    changes.Add($"textureType:{importer.textureType}->Default");
                    if (applyChanges) importer.textureType = TextureImporterType.Default;
                }

                if (importer.sRGBTexture)
                {
                    changes.Add("sRGB:True->False");
                    if (applyChanges) importer.sRGBTexture = false;
                }
            }
            else if (isBaseColor)
            {
                if (importer.textureType != TextureImporterType.Default)
                {
                    changes.Add($"textureType:{importer.textureType}->Default");
                    if (applyChanges) importer.textureType = TextureImporterType.Default;
                }

                if (!importer.sRGBTexture)
                {
                    changes.Add("sRGB:False->True");
                    if (applyChanges) importer.sRGBTexture = true;
                }

                if (importer.mipmapFilter != TextureImporterMipFilter.KaiserFilter)
                {
                    changes.Add($"mipmapFilter:{importer.mipmapFilter}->KaiserFilter");
                    if (applyChanges) importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                }
            }

            // Common mip / streaming / anisotropy / default max size rules.
            if (!importer.mipmapEnabled)
            {
                changes.Add("mipmapEnabled:False->True");
                if (applyChanges) importer.mipmapEnabled = true;
            }

            if (!importer.streamingMipmaps)
            {
                changes.Add("streamingMipmaps:False->True");
                if (applyChanges) importer.streamingMipmaps = true;
            }

            if (importer.anisoLevel != targetAniso)
            {
                changes.Add($"anisoLevel:{importer.anisoLevel}->{targetAniso}");
                if (applyChanges) importer.anisoLevel = targetAniso;
            }

            if (importer.maxTextureSize != targetDefaultMax)
            {
                changes.Add($"defaultMaxSize:{importer.maxTextureSize}->{targetDefaultMax}");
                if (applyChanges) importer.maxTextureSize = targetDefaultMax;
            }

            // Platform overrides.
            var standaloneFormat = isNormal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7;
            var androidFormat = isNormal ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;

            CheckOrApplyPlatform(importer, k_StandalonePlatform, targetStandaloneMax, standaloneFormat, applyChanges, changes);
            CheckOrApplyPlatform(importer, k_AndroidPlatform, targetAndroidMax, androidFormat, applyChanges, changes);

            if (applyChanges && changes.Count > 0)
                importer.SaveAndReimport();

            return changes;
        }

        static void CheckOrApplyPlatform(
            TextureImporter importer,
            string platformName,
            int targetMaxSize,
            TextureImporterFormat targetFormat,
            bool applyChanges,
            List<string> changes)
        {
            var settings = importer.GetPlatformTextureSettings(platformName);
            var changed = false;

            if (!settings.overridden)
            {
                changes.Add($"{platformName}.overridden:False->True");
                settings.overridden = true;
                changed = true;
            }

            if (settings.maxTextureSize != targetMaxSize)
            {
                changes.Add($"{platformName}.maxSize:{settings.maxTextureSize}->{targetMaxSize}");
                settings.maxTextureSize = targetMaxSize;
                changed = true;
            }

            if (settings.format != targetFormat)
            {
                changes.Add($"{platformName}.format:{settings.format}->{targetFormat}");
                settings.format = targetFormat;
                changed = true;
            }

            if (settings.crunchedCompression)
            {
                changes.Add($"{platformName}.crunch:True->False");
                settings.crunchedCompression = false;
                changed = true;
            }

            if (applyChanges && changed)
                importer.SetPlatformTextureSettings(settings);
        }

        static string WriteReport(
            string modeLabel,
            int inScopeCount,
            int modifiedCount,
            int unchangedCount,
            int excludedCount,
            Dictionary<string, int> slotCounts,
            Dictionary<string, int> changeTypeCounts,
            List<string> lines)
        {
            var fullPath = Path.GetFullPath(k_ReportRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

            var sb = new StringBuilder();
            sb.AppendLine($"=== Texture Import Audit ({modeLabel}) ===");
            sb.AppendLine($"In scope: {inScopeCount}");
            sb.AppendLine($"{(modeLabel == "APPLIED" ? "Applied" : "Would change")}: {modifiedCount}");
            sb.AppendLine($"Unchanged: {unchangedCount}");
            sb.AppendLine($"Excluded: {excludedCount}");
            sb.AppendLine();
            sb.AppendLine("Summary by slot:");
            foreach (var kv in slotCounts.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine($"  {kv.Key}: {kv.Value}");
            sb.AppendLine();
            sb.AppendLine("Summary by change type:");
            foreach (var kv in changeTypeCounts.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine($"  {kv.Key}: {kv.Value}");
            sb.AppendLine();
            sb.AppendLine("Per-texture entries:");
            foreach (var line in lines)
                sb.AppendLine(line);

            File.WriteAllText(fullPath, sb.ToString(), new UTF8Encoding(false));
            return fullPath;
        }

        static void Increment(Dictionary<string, int> dict, string key)
        {
            dict.TryGetValue(key, out var count);
            dict[key] = count + 1;
        }

        static string ExtractChangeKey(string change)
        {
            var colon = change.IndexOf(':');
            return colon >= 0 ? change.Substring(0, colon) : change;
        }

        static string FormatCounts(Dictionary<string, int> dict)
        {
            if (dict.Count == 0)
                return "(none)";

            return string.Join(", ",
                dict.OrderByDescending(k => k.Value)
                    .ThenBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(kv => $"{kv.Key}={kv.Value}"));
        }
    }
}
