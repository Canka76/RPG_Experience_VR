using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G2 – Pure, unit-testable rules for <see cref="TextureImportAudit"/>: path exclusions, slot/category detection
    /// (reusing <see cref="PbrTextureName"/> plus generated-map suffixes), anisotropy, and platform max texture sizes.
    /// </summary>
    public static class TextureImportAuditRules
    {
        public const string CategoryNormal = "Normal";
        public const string CategoryMask = "Mask";
        public const string CategoryBaseColor = "BaseColor";
        public const string CategoryUnclassified = "Unclassified";

        const int k_MinTextureSize = 32;
        const int k_MaxDefaultTextureSize = 4096;
        const int k_DefaultAniso = 4;
        const int k_GroundAniso = 8;

        const string k_GroundAnisoRoot = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Textures/";

        static readonly string[] s_ExcludedPrefixes =
        {
            "Assets/Samples/",
            "Assets/ThirdParty/PolyHaven/HDRI/"
        };

        static readonly string[] s_ExcludedSubstrings =
        {
            "TextMesh Pro",
            "VRTemplateAssets/Sprites",
            "/Fonts/"
        };

        static readonly string[] s_NoMipExcludedSubstrings =
        {
            "PostProcessing",
            "Bluenoise"
        };

        static readonly string[] s_AndroidHighResRoots =
        {
            "Assets/Sahne Dosyaları/Medieval Pack/",
            "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/",
            "Assets/Sahne Dosyaları/Agac/",
            "Assets/Sahne Dosyaları/Mats/",
            "Assets/ThirdParty/AmbientCG/",
            "Assets/ThirdParty/PolyHaven/LargeCastleDoor/",
            "Assets/ThirdParty/PolyHaven/LargeIronGate/",
            "Assets/ThirdParty/PolyHaven/ForestGround04/",
            "Assets/ThirdParty/PolyHaven/BrownMudLeaves01/",
            "Assets/ThirdParty/PolyHaven/SparseGrass/",
            "Assets/ThirdParty/PolyHaven/MossyRock/",
            "Assets/ThirdParty/PolyHaven/SandstoneCracks/",
            "Assets/ThirdParty/PolyHaven/CobblestoneFloor04/",
            "Assets/ThirdParty/PolyHaven/CastleWallSlates/",
            "Assets/ThirdParty/PolyHaven/RockFace01/",
            "Assets/ThirdParty/PolyHaven/RockFace02/",
            "Assets/ThirdParty/PolyHaven/RockMossSet01/",
            "Assets/ThirdParty/PolyHaven/RockMossSet02/",
            "Assets/ThirdParty/PolyHaven/Rock07/",
            "Assets/ThirdParty/PolyHaven/Rock09/",
            "Assets/ThirdParty/PolyHaven/TreeStump01/",
            "Assets/ThirdParty/PolyHaven/DeadTreeTrunk/"
        };

        static readonly Regex s_ResolutionOrIndexToken = new Regex(@"^(\d+k(-[a-z]+)?|\d+)$", RegexOptions.IgnoreCase);

        static readonly Dictionary<string, (string Label, string Category)> s_SecondarySuffixes =
            new Dictionary<string, (string Label, string Category)>(StringComparer.OrdinalIgnoreCase)
            {
                { "metallicsmoothness", ("MetallicSmoothness", CategoryMask) },
                { "metallic+gloss", ("Metallic+Gloss", CategoryMask) },
                { "arm", ("ARM", CategoryMask) },
                { "displacement", ("Displacement", CategoryMask) },
                { "disp", ("Displacement", CategoryMask) },
                { "height", ("Height", CategoryMask) },
                { "mask", ("Mask", CategoryMask) },
                { "maskmap", ("MaskMap", CategoryMask) },
                { "sss", ("SSS", CategoryMask) },
                { "basecoloralpha", ("BaseColorAlpha", CategoryBaseColor) }
            };

        /// <summary>Returns true when an asset path is outside Assets/ or belongs to an excluded folder.</summary>
        public static bool IsExcludedPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return true;

            var normalized = NormalizePath(assetPath);
            if (!normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (var prefix in s_ExcludedPrefixes)
            {
                if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            foreach (var token in s_ExcludedSubstrings)
            {
                if (normalized.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        /// <summary>Excludes post-processing LUTs / blue noise textures whose mipmaps are already intentionally disabled.</summary>
        public static bool IsExcludedNoMipUtility(string assetPath, bool mipmapEnabled)
        {
            if (mipmapEnabled || string.IsNullOrEmpty(assetPath))
                return false;

            var normalized = NormalizePath(assetPath);
            foreach (var token in s_NoMipExcludedSubstrings)
            {
                if (normalized.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Classifies a texture file name into a detailed <paramref name="slotLabel"/> (for reporting) and an import rule
        /// <paramref name="category"/> (<see cref="CategoryNormal"/>, <see cref="CategoryMask"/>,
        /// <see cref="CategoryBaseColor"/>, or <see cref="CategoryUnclassified"/>).
        /// </summary>
        public static void ClassifyTexture(string fileNameWithoutExtension, bool isAlreadyNormalMap,
            out string slotLabel, out string category)
        {
            if (!string.IsNullOrEmpty(fileNameWithoutExtension) &&
                PbrTextureName.TryParse(fileNameWithoutExtension, out _, out var pbrSlot))
            {
                slotLabel = pbrSlot.ToString();
                category = CategoryForPbrSlot(pbrSlot);
                return;
            }

            if (TryMatchSecondarySuffix(fileNameWithoutExtension, out slotLabel, out category))
                return;

            if (isAlreadyNormalMap)
            {
                slotLabel = "NormalMap";
                category = CategoryNormal;
                return;
            }

            slotLabel = CategoryUnclassified;
            category = CategoryUnclassified;
        }

        /// <summary>Anisotropy level: 8 for village ground textures, 4 for everything else.</summary>
        public static int GetAnisoLevel(string assetPath)
        {
            var normalized = NormalizePath(assetPath);
            return normalized.StartsWith(k_GroundAnisoRoot, StringComparison.OrdinalIgnoreCase)
                ? k_GroundAniso
                : k_DefaultAniso;
        }

        /// <summary>Smallest power-of-two Unity maxTextureSize >= source max dimension, capped at 4096.</summary>
        public static int GetDefaultMaxSize(int sourceWidth, int sourceHeight)
        {
            var maxDim = Math.Max(sourceWidth, sourceHeight);
            if (maxDim <= 0)
                return 2048;

            var size = k_MinTextureSize;
            while (size < maxDim && size < k_MaxDefaultTextureSize)
                size *= 2;

            return Math.Min(size, k_MaxDefaultTextureSize);
        }

        /// <summary>Standalone override cap: 2048 when source <= 2048, otherwise 4096.</summary>
        public static int GetStandaloneMaxSize(int sourceWidth, int sourceHeight)
        {
            var maxDim = Math.Max(sourceWidth, sourceHeight);
            return maxDim <= 2048 ? 2048 : 4096;
        }

        /// <summary>Android override cap: 2048 for ground/building/material sets, 1024 for small props and characters.</summary>
        public static int GetAndroidMaxSize(string assetPath)
        {
            var normalized = NormalizePath(assetPath);
            foreach (var root in s_AndroidHighResRoots)
            {
                if (normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    return 2048;
            }

            return 1024;
        }

        static string CategoryForPbrSlot(PbrTextureSlot slot)
        {
            switch (slot)
            {
                case PbrTextureSlot.Normal:
                case PbrTextureSlot.NormalDirectX:
                    return CategoryNormal;
                case PbrTextureSlot.BaseColor:
                    return CategoryBaseColor;
                case PbrTextureSlot.Roughness:
                case PbrTextureSlot.Metallic:
                case PbrTextureSlot.MetallicRoughness:
                case PbrTextureSlot.AmbientOcclusion:
                case PbrTextureSlot.Specular:
                case PbrTextureSlot.Opacity:
                    return CategoryMask;
                default:
                    return CategoryUnclassified;
            }
        }

        static bool TryMatchSecondarySuffix(string fileNameWithoutExtension, out string slotLabel, out string category)
        {
            slotLabel = null;
            category = null;
            if (string.IsNullOrEmpty(fileNameWithoutExtension))
                return false;

            var tokens = fileNameWithoutExtension.Split('_');
            for (var i = tokens.Length - 1; i >= 0; i--)
            {
                if (s_SecondarySuffixes.TryGetValue(tokens[i], out var match))
                {
                    slotLabel = match.Label;
                    category = match.Category;
                    return true;
                }

                if (!s_ResolutionOrIndexToken.IsMatch(tokens[i]))
                    break;
            }

            return false;
        }

        static string NormalizePath(string path) => path.Replace('\\', '/');
    }
}
