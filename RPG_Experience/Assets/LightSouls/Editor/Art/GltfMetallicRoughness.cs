using System;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G3 – Pure splitter for glTF 2.0 packed metallic-roughness maps (verified on Medieval Pack / Agac:
    /// R unused = 0, G = roughness, B = metallic). Feeds <see cref="PbrChannelPacker.PackMetallicSmoothness"/>.
    /// </summary>
    public static class GltfMetallicRoughness
    {
        const float k_ByteMax = 255f;

        /// <summary>Splits glTF packed pixels into linear 0..1 metallic (from B) and roughness (from G) arrays.</summary>
        public static (float[] metallic, float[] roughness) Split(Color32[] pixels)
        {
            if (pixels == null)
                throw new ArgumentNullException(nameof(pixels));

            var metallic = new float[pixels.Length];
            var roughness = new float[pixels.Length];
            for (var i = 0; i < pixels.Length; i++)
            {
                roughness[i] = pixels[i].g / k_ByteMax;
                metallic[i] = pixels[i].b / k_ByteMax;
            }

            return (metallic, roughness);
        }
    }
}
