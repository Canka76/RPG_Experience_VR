using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – Pure parser for PBR texture file names (no Unity dependency, unit-testable). Splits a name such as
    /// <c>large_castle_door_nor_gl_2k</c> (Poly Haven) or <c>Paper006_2K-JPG_Color</c> (ambientCG) into the texture-set
    /// name (<c>large_castle_door</c>, <c>Paper006</c>) and its <see cref="PbrTextureSlot"/>.
    /// </summary>
    public static class PbrTextureName
    {
        const char k_Separator = '_';
        const string k_NormalPrefixToken = "nor";
        const string k_OpenGLToken = "gl";
        const string k_DirectXToken = "dx";

        // Resolution / format tokens that are not part of the set name: "2k", "4K", "2K-JPG", "1K-PNG".
        static readonly Regex s_ResolutionToken = new Regex(@"^\d+k(-[a-z]+)?$", RegexOptions.IgnoreCase);

        static readonly Dictionary<string, PbrTextureSlot> s_SlotTokens =
            new Dictionary<string, PbrTextureSlot>(StringComparer.OrdinalIgnoreCase)
            {
                { "diff", PbrTextureSlot.BaseColor },
                { "diffuse", PbrTextureSlot.BaseColor },
                { "color", PbrTextureSlot.BaseColor },
                { "col", PbrTextureSlot.BaseColor },
                { "basecolor", PbrTextureSlot.BaseColor },
                { "albedo", PbrTextureSlot.BaseColor },
                { "normal", PbrTextureSlot.Normal },
                { "normalgl", PbrTextureSlot.Normal },
                { "normaldx", PbrTextureSlot.NormalDirectX },
                { "rough", PbrTextureSlot.Roughness },
                { "roughness", PbrTextureSlot.Roughness },
                { "metal", PbrTextureSlot.Metallic },
                { "metallic", PbrTextureSlot.Metallic },
                { "metalness", PbrTextureSlot.Metallic },
                { "metallicroughness", PbrTextureSlot.MetallicRoughness },
                { "ao", PbrTextureSlot.AmbientOcclusion },
                { "ambientocclusion", PbrTextureSlot.AmbientOcclusion },
                { "occlusion", PbrTextureSlot.AmbientOcclusion },
                { "specular", PbrTextureSlot.Specular },
                { "alpha", PbrTextureSlot.Opacity },
                { "opacity", PbrTextureSlot.Opacity },
            };

        /// <summary>
        /// Parses a file name without extension. The slot token is searched from the end, so set names that contain a
        /// slot word (e.g. "metal_jug_diff_2k") still work. Returns false for names without a known slot token
        /// (displacement, sss, arm, previews, generated maps).
        /// </summary>
        public static bool TryParse(string fileNameWithoutExtension, out string setName, out PbrTextureSlot slot)
        {
            setName = null;
            slot = default;
            if (string.IsNullOrEmpty(fileNameWithoutExtension))
                return false;

            var tokens = fileNameWithoutExtension.Split(k_Separator);
            for (var i = tokens.Length - 1; i >= 0; i--)
            {
                int stemLength;
                if (TryGetSplitNormalSlot(tokens, i, out slot))
                    stemLength = i - 1; // "nor" + "gl"/"dx" are two tokens
                else if (s_SlotTokens.TryGetValue(tokens[i], out slot))
                    stemLength = i;
                else
                    continue;

                setName = JoinStem(tokens, stemLength);
                return setName.Length > 0;
            }

            return false;
        }

        static bool TryGetSplitNormalSlot(string[] tokens, int index, out PbrTextureSlot slot)
        {
            slot = default;
            if (index == 0 || !tokens[index - 1].Equals(k_NormalPrefixToken, StringComparison.OrdinalIgnoreCase))
                return false;

            if (tokens[index].Equals(k_OpenGLToken, StringComparison.OrdinalIgnoreCase))
            {
                slot = PbrTextureSlot.Normal;
                return true;
            }

            if (tokens[index].Equals(k_DirectXToken, StringComparison.OrdinalIgnoreCase))
            {
                slot = PbrTextureSlot.NormalDirectX;
                return true;
            }

            return false;
        }

        static string JoinStem(string[] tokens, int length)
        {
            while (length > 0 && s_ResolutionToken.IsMatch(tokens[length - 1]))
                length--;

            return string.Join(k_Separator.ToString(), tokens, 0, length);
        }
    }
}
