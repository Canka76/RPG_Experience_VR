using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – Pure channel-packing math for URP/Lit (no AssetDatabase, unit-testable):
    /// metallic → RGB and smoothness (1 − roughness) → A of the "_MetallicSmoothness" map, and base colour RGB +
    /// opacity → A for transparent materials. Inputs are linear 0..1 values (HDR inputs are clamped).
    /// </summary>
    public static class PbrChannelPacker
    {
        /// <summary>Used when a set has a roughness map but no metallic map (wood, paper, stone).</summary>
        public const float DefaultMetallic = 0f;

        /// <summary>Used when a set has a metallic map but no roughness map.</summary>
        public const float DefaultRoughness = 0.5f;

        const float k_ByteMax = 255f;

        /// <summary>URP Lit smoothness is the inverse of the roughness that Poly Haven / ambientCG ship.</summary>
        public static float SmoothnessFromRoughness(float roughness) => 1f - Mathf.Clamp01(roughness);

        /// <summary>One packed texel: metallic in R (copied to G/B for a readable preview), smoothness in A.</summary>
        public static Color32 PackMetallicSmoothness(float metallic, float roughness)
        {
            var metal = ToByte(metallic);
            return new Color32(metal, metal, metal, ToByte(SmoothnessFromRoughness(roughness)));
        }

        /// <summary>
        /// Packs whole maps. Either array may be null (→ <see cref="DefaultMetallic"/> / <see cref="DefaultRoughness"/>);
        /// non-null arrays must have <paramref name="pixelCount"/> entries.
        /// </summary>
        public static Color32[] PackMetallicSmoothness(float[] metallic, float[] roughness, int pixelCount)
        {
            var packed = new Color32[pixelCount];
            for (var i = 0; i < pixelCount; i++)
            {
                var metal = metallic != null ? metallic[i] : DefaultMetallic;
                var rough = roughness != null ? roughness[i] : DefaultRoughness;
                packed[i] = PackMetallicSmoothness(metal, rough);
            }

            return packed;
        }

        /// <summary>Copies <paramref name="baseColor"/> and writes <paramref name="opacity"/> (same length) into alpha.</summary>
        public static Color32[] PackBaseColorAlpha(Color32[] baseColor, float[] opacity)
        {
            var packed = new Color32[baseColor.Length];
            for (var i = 0; i < baseColor.Length; i++)
            {
                var color = baseColor[i];
                color.a = ToByte(opacity[i]);
                packed[i] = color;
            }

            return packed;
        }

        /// <summary>Clamps to 0..1 and rounds to the nearest byte.</summary>
        public static byte ToByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * k_ByteMax);
    }
}
