using System;
using System.IO;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – Naming conventions for what <see cref="PbrMaterialMenu"/> generates, so other builders can find the
    /// materials deterministically. Everything is written next to the texture set: for Poly Haven's
    /// "&lt;Asset&gt;/textures/" layout into "&lt;Asset&gt;/", for ambientCG into the set folder itself.
    /// Example: <c>Assets/ThirdParty/AmbientCG/Paper006/Paper006_URP.mat</c>.
    /// </summary>
    public static class PbrMaterialPaths
    {
        const string k_TexturesFolderName = "textures";
        const string k_MaterialSuffix = "_URP.mat";
        const string k_TransparentInfix = "_Transparent";
        const string k_MetallicSmoothnessSuffix = "_MetallicSmoothness.png";
        const string k_BaseColorAlphaSuffix = "_BaseColorAlpha.png";

        /// <summary>Folder that receives the generated files for a texture at <paramref name="textureAssetPath"/>.</summary>
        public static string OutputFolderFor(string textureAssetPath)
        {
            var folder = ToAssetPath(Path.GetDirectoryName(textureAssetPath));
            if (Path.GetFileName(folder).Equals(k_TexturesFolderName, StringComparison.OrdinalIgnoreCase))
                folder = ToAssetPath(Path.GetDirectoryName(folder));

            return folder;
        }

        /// <summary>"&lt;folder&gt;/&lt;set&gt;_URP.mat", or "&lt;folder&gt;/&lt;set&gt;_Transparent_URP.mat".</summary>
        public static string MaterialPath(string outputFolder, string setName, bool transparent) =>
            $"{outputFolder}/{setName}{(transparent ? k_TransparentInfix : string.Empty)}{k_MaterialSuffix}";

        /// <summary>Generated URP mask: metallic in R, smoothness in A.</summary>
        public static string MetallicSmoothnessPath(string outputFolder, string setName) =>
            $"{outputFolder}/{setName}{k_MetallicSmoothnessSuffix}";

        /// <summary>Generated base colour with opacity in alpha (only for sets that have an opacity map).</summary>
        public static string BaseColorAlphaPath(string outputFolder, string setName) =>
            $"{outputFolder}/{setName}{k_BaseColorAlphaSuffix}";

        static string ToAssetPath(string path) => path?.Replace('\\', '/') ?? string.Empty;
    }
}
