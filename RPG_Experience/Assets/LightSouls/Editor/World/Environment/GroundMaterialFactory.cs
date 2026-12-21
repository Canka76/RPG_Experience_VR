using System.IO;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Graphics overhaul – Builds "LightSouls/Ground Blend" materials from Poly Haven texture sets.
    /// Poly Haven ships separate roughness / AO maps, while Ground Blend reads one packed mask per layer
    /// (G = AO, B = height, A = smoothness), so this packs "&lt;set&gt;_GroundMask.png" next to the set (AO doubles as the
    /// height used for height blending: crevices are dark, stone tops are bright). Also writes the shared tileable noise
    /// mask. Re-running updates the existing assets in place (stable GUIDs).
    /// </summary>
    public static class GroundMaterialFactory
    {
        public const string MaterialFolder = "Assets/LightSouls/Rendering/Ground";

        const string k_ShaderName = "LightSouls/Ground Blend";
        const string k_NoiseMaskPath = MaterialFolder + "/GroundNoiseMask.png";
        const int k_MaskSize = 1024;
        const int k_NoiseSize = 256;
        const int k_NoiseCells = 4;
        const int k_NoiseOctaves = 3;
        const int k_NoiseSeedLayer2 = 1301;
        const int k_NoiseSeedLayer3 = 7717;

        /// <summary>One Poly Haven texture set used as a ground layer.</summary>
        public readonly struct Layer
        {
            public readonly string Folder;      // e.g. "Assets/ThirdParty/PolyHaven/ForestGround04"
            public readonly string SetName;     // e.g. "forest_ground_04"
            public readonly float TileSize;     // metres per texture repeat
            public readonly float Coverage;     // 0..1, ignored for layer 1

            public Layer(string folder, string setName, float tileSize, float coverage = 0.5f)
            {
                Folder = folder;
                SetName = setName;
                TileSize = tileSize;
                Coverage = coverage;
            }

            public string Texture(string slot) => $"{Folder}/{SetName}_{slot}_2k.jpg";
        }

        /// <summary>Settings of one blend material.</summary>
        public readonly struct Recipe
        {
            public readonly string Name;
            public readonly Layer Layer1;
            public readonly Layer Layer2;
            public readonly float NoiseScale;       // 1 / metres of one noise repeat
            public readonly float NoiseContrast;
            public readonly float MacroVariation;

            public Recipe(string name, Layer layer1, Layer layer2, float noiseScale, float noiseContrast, float macroVariation)
            {
                Name = name;
                Layer1 = layer1;
                Layer2 = layer2;
                NoiseScale = noiseScale;
                NoiseContrast = noiseContrast;
                MacroVariation = macroVariation;
            }
        }

        /// <summary>
        /// Creates or updates "<see cref="MaterialFolder"/>/&lt;name&gt;.mat". Two layers on purpose: a third layer costs
        /// three more texture fetches on a full-screen surface, which Quest cannot afford; detail comes from props instead.
        /// </summary>
        public static Material GetOrCreate(Recipe recipe)
        {
            var shader = Shader.Find(k_ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[GroundMaterialFactory] Shader '{k_ShaderName}' not found.");
                return null;
            }

            EditorAssetUtility.EnsureFolder(MaterialFolder);
            var path = $"{MaterialFolder}/{recipe.Name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            ApplyLayer(material, 1, recipe.Layer1);
            ApplyLayer(material, 2, recipe.Layer2);
            material.SetFloat("_Layer2_Coverage", recipe.Layer2.Coverage);

            SetKeyword(material, "_THREE_LAYERS", "_ThreeLayers", false);
            SetKeyword(material, "_USE_MESH_UV", "_UseMeshUV", false);
            SetKeyword(material, "_VERTEXCOLOR_BLEND", "_VertexColorBlend", false);
            SetKeyword(material, "_NOISEMASK", "_UseNoiseMask", true);
            SetKeyword(material, "_MACRO_VARIATION", "_UseMacroVariation", recipe.MacroVariation > 0f);

            material.SetTexture("_NoiseMask", GetOrCreateNoiseMask());
            material.SetFloat("_NoiseScale", recipe.NoiseScale);
            material.SetFloat("_NoiseContrast", recipe.NoiseContrast);
            material.SetFloat("_MacroVariation", recipe.MacroVariation);
            material.SetFloat("_BlendSharpness", 0.8f);

            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        /// <summary>
        /// Turns on and fills layer 3 of a material made by <see cref="GetOrCreate"/> (three more texture fetches: keep
        /// it to hero surfaces, and give Quest a two-layer copy, see MobileMaterialSwap).
        /// </summary>
        public static void SetThirdLayer(Material material, Layer layer)
        {
            ApplyLayer(material, 3, layer);
            material.SetFloat("_Layer3_Coverage", layer.Coverage);
            SetKeyword(material, "_THREE_LAYERS", "_ThreeLayers", true);
            EditorUtility.SetDirty(material);
        }

        static void ApplyLayer(Material material, int index, Layer layer)
        {
            var prefix = $"_Layer{index}_";
            material.SetTexture(prefix + "BaseMap", LoadTexture(layer.Texture("diff")));
            material.SetTexture(prefix + "NormalMap", LoadTexture(layer.Texture("nor_gl")));
            material.SetTexture(prefix + "MaskMap", GetOrCreateMask(layer));
            material.SetFloat(prefix + "Tiling", layer.TileSize);
            material.SetFloat(prefix + "Smoothness", 1f);
            material.SetFloat(prefix + "NormalScale", 1f);
        }

        static Texture2D GetOrCreateMask(Layer layer)
        {
            var path = $"{layer.Folder}/{layer.SetName}_GroundMask.png";

            // Reading a map reimports it twice (readable on/off), so an existing mask is reused; delete it to rebuild.
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null)
                return existing;

            var ao = PbrTextureReader.ReadLinearChannel(layer.Texture("ao"), 0, k_MaskSize, k_MaskSize);
            var roughness = PbrTextureReader.ReadLinearChannel(layer.Texture("rough"), 0, k_MaskSize, k_MaskSize);

            var pixels = new Color32[k_MaskSize * k_MaskSize];
            for (var i = 0; i < pixels.Length; i++)
            {
                var occlusion = ToByte(ao[i]);
                pixels[i] = new Color32(0, occlusion, occlusion, ToByte(PbrChannelPacker.SmoothnessFromRoughness(roughness[i])));
            }

            return WriteLinearPng(path, pixels, k_MaskSize);
        }

        static Texture2D GetOrCreateNoiseMask()
        {
            var layer2 = ScatterMath.TileableNoise(k_NoiseSeedLayer2, k_NoiseSize, k_NoiseCells, k_NoiseOctaves);
            var layer3 = ScatterMath.TileableNoise(k_NoiseSeedLayer3, k_NoiseSize, k_NoiseCells, k_NoiseOctaves);

            var pixels = new Color32[k_NoiseSize * k_NoiseSize];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(ToByte(layer2[i]), ToByte(layer3[i]), 0, 255);

            return WriteLinearPng(k_NoiseMaskPath, pixels, k_NoiseSize);
        }

        // Writes only when the bytes differ (keeps re-runs quiet in git), then imports as a linear, mipmapped mask.
        static Texture2D WriteLinearPng(string assetPath, Color32[] pixels, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            texture.Apply();
            var bytes = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            var fullPath = Path.GetFullPath(assetPath);
            if (!File.Exists(fullPath) || !BytesEqual(File.ReadAllBytes(fullPath), bytes))
            {
                File.WriteAllBytes(fullPath, bytes);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer &&
                (importer.sRGBTexture || !importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Repeat))
            {
                importer.sRGBTexture = false;
                importer.mipmapEnabled = true;
                importer.streamingMipmaps = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static Texture2D LoadTexture(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                Debug.LogWarning($"[GroundMaterialFactory] Missing texture '{path}'.");
            return texture;
        }

        // The [Toggle(KEYWORD)] drawers only run in the Inspector, so a scripted material sets both the float and the keyword.
        static void SetKeyword(Material material, string keyword, string property, bool enabled)
        {
            material.SetFloat(property, enabled ? 1f : 0f);
            if (enabled)
                material.EnableKeyword(keyword);
            else
                material.DisableKeyword(keyword);
        }

        static byte ToByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;

            for (var i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;

            return true;
        }
    }
}
