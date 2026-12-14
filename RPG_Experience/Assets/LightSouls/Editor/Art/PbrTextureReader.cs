using System;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – Reads texture pixels on the CPU for channel packing. Works for every format Unity imports
    /// (JPG, PNG, EXR): the importer is switched to readable + uncompressed for the read and restored afterwards.
    /// Data maps (roughness, metallic, opacity) are left with sRGB off, which is also correct for them in materials.
    /// </summary>
    public static class PbrTextureReader
    {
        /// <summary>Imported size (after the importer's max size) of the texture at <paramref name="assetPath"/>.</summary>
        public static Vector2Int GetImportedSize(string assetPath)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            return texture != null ? new Vector2Int(texture.width, texture.height) : Vector2Int.zero;
        }

        /// <summary>
        /// Reads one channel (0 = R … 3 = A) of a linear data map, resampled to <paramref name="width"/> × <paramref name="height"/>.
        /// </summary>
        public static float[] ReadLinearChannel(string assetPath, int channel, int width, int height) =>
            WithReadableTexture(assetPath, linear: true, texture =>
            {
                var pixels = ReadPixels(texture, width, height);
                var values = new float[pixels.Length];
                for (var i = 0; i < pixels.Length; i++)
                    values[i] = pixels[i][channel];

                return values;
            });

        /// <summary>Reads the stored (sRGB-encoded) colour bytes, resampled to <paramref name="width"/> × <paramref name="height"/>.</summary>
        public static Color32[] ReadColors(string assetPath, int width, int height) =>
            WithReadableTexture(assetPath, linear: false, texture =>
            {
                var pixels = ReadPixels(texture, width, height);
                var colors = new Color32[pixels.Length];
                for (var i = 0; i < pixels.Length; i++)
                    colors[i] = pixels[i];

                return colors;
            });

        static Color[] ReadPixels(Texture2D texture, int width, int height)
        {
            if (texture.width == width && texture.height == height)
                return texture.GetPixels();

            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[y * width + x] = texture.GetPixelBilinear((x + 0.5f) / width, (y + 0.5f) / height);

            return pixels;
        }

        static T WithReadableTexture<T>(string assetPath, bool linear, Func<Texture2D, T> read)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            var wasReadable = importer.isReadable;
            var compression = importer.textureCompression;

            importer.isReadable = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            if (linear)
                importer.sRGBTexture = false;
            importer.SaveAndReimport();

            try
            {
                return read(AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath));
            }
            finally
            {
                importer.isReadable = wasReadable;
                importer.textureCompression = compression;
                importer.SaveAndReimport();
            }
        }
    }
}
