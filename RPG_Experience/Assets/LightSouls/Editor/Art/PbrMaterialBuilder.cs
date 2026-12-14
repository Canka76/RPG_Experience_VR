using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – Builds (or updates in place, keeping GUIDs) the URP/Lit material of one <see cref="PbrTextureSet"/>:
    /// base map, normal map (importer set to Normal Map), generated "_MetallicSmoothness" map (metallic R, smoothness A)
    /// and occlusion map, with the matching URP keywords. Sets with an opacity map also get a "_Transparent" variant
    /// whose base map carries the opacity in alpha.
    /// </summary>
    public static class PbrMaterialBuilder
    {
        const string k_LitShaderName = "Universal Render Pipeline/Lit";

        // URP/Lit property names and keywords.
        const string k_BaseMap = "_BaseMap";
        const string k_BaseColor = "_BaseColor";
        const string k_BumpMap = "_BumpMap";
        const string k_BumpScale = "_BumpScale";
        const string k_MetallicGlossMap = "_MetallicGlossMap";
        const string k_Metallic = "_Metallic";
        const string k_Smoothness = "_Smoothness";
        const string k_SmoothnessChannel = "_SmoothnessTextureChannel";
        const string k_OcclusionMap = "_OcclusionMap";
        const string k_OcclusionStrength = "_OcclusionStrength";
        const string k_Surface = "_Surface";
        const string k_Blend = "_Blend";
        const string k_SrcBlend = "_SrcBlend";
        const string k_DstBlend = "_DstBlend";
        const string k_SrcBlendAlpha = "_SrcBlendAlpha";
        const string k_DstBlendAlpha = "_DstBlendAlpha";
        const string k_ZWrite = "_ZWrite";
        const string k_NormalMapKeyword = "_NORMALMAP";
        const string k_MetallicMapKeyword = "_METALLICSPECGLOSSMAP";
        const string k_OcclusionKeyword = "_OCCLUSIONMAP";
        const string k_TransparentKeyword = "_SURFACE_TYPE_TRANSPARENT";
        const string k_RenderTypeTag = "RenderType";
        const string k_DepthOnlyPass = "DepthOnly";

        const float k_SurfaceOpaque = 0f;
        const float k_SurfaceTransparent = 1f;
        const float k_BlendAlpha = 0f;
        const float k_SmoothnessFromMetallicAlpha = 0f;
        // URP multiplies the packed alpha by _Smoothness, so 1 keeps the map's values. Without a map it is the plain value.
        const float k_SmoothnessWithMap = 1f;
        const float k_SmoothnessWithoutMap = 0.3f;

        /// <summary>Builds the set's material(s). Returns false (and logs) when the set has no base colour map.</summary>
        public static bool Build(PbrTextureSet set)
        {
            var baseColorPath = set.Get(PbrTextureSlot.BaseColor);
            if (baseColorPath == null)
            {
                Debug.LogWarning($"[Art] '{set.SetName}' in {set.OutputFolder} has no base colour map – skipped.");
                return false;
            }

            var normal = PrepareNormalMap(set.Get(PbrTextureSlot.Normal));
            var occlusion = PrepareLinearMap(set.Get(PbrTextureSlot.AmbientOcclusion));
            var metallicSmoothness = CreateMetallicSmoothnessMap(set);
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(baseColorPath);

            var opaquePath = PbrMaterialPaths.MaterialPath(set.OutputFolder, set.SetName, transparent: false);
            ConfigureLit(GetOrCreateMaterial(opaquePath), baseMap, normal, metallicSmoothness, occlusion, transparent: false);

            if (set.Has(PbrTextureSlot.Opacity))
            {
                var transparentPath = PbrMaterialPaths.MaterialPath(set.OutputFolder, set.SetName, transparent: true);
                ConfigureLit(GetOrCreateMaterial(transparentPath), CreateBaseColorAlphaMap(set), normal, metallicSmoothness,
                    occlusion, transparent: true);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Art] URP material(s) for '{set.SetName}' written to {set.OutputFolder}.");
            return true;
        }

        static Material GetOrCreateMaterial(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            material = new Material(Shader.Find(k_LitShaderName));
            AssetDatabase.CreateAsset(material, path);
            return material; // configured after CreateAsset so URP's material validation does not undo the settings
        }

        static void ConfigureLit(Material material, Texture2D baseMap, Texture2D normal, Texture2D metallicSmoothness,
            Texture2D occlusion, bool transparent)
        {
            material.shader = Shader.Find(k_LitShaderName);
            material.SetTexture(k_BaseMap, baseMap);
            material.SetColor(k_BaseColor, Color.white);

            SetMap(material, k_BumpMap, normal, k_NormalMapKeyword);
            material.SetFloat(k_BumpScale, 1f);

            SetMap(material, k_MetallicGlossMap, metallicSmoothness, k_MetallicMapKeyword);
            material.SetFloat(k_Metallic, PbrChannelPacker.DefaultMetallic); // ignored while the map is set
            material.SetFloat(k_Smoothness, metallicSmoothness != null ? k_SmoothnessWithMap : k_SmoothnessWithoutMap);
            material.SetFloat(k_SmoothnessChannel, k_SmoothnessFromMetallicAlpha);

            SetMap(material, k_OcclusionMap, occlusion, k_OcclusionKeyword);
            material.SetFloat(k_OcclusionStrength, 1f);

            SetSurface(material, transparent);
            EditorUtility.SetDirty(material);
        }

        static void SetMap(Material material, string property, Texture texture, string keyword)
        {
            material.SetTexture(property, texture);
            if (texture != null)
                material.EnableKeyword(keyword);
            else
                material.DisableKeyword(keyword);
        }

        static void SetSurface(Material material, bool transparent)
        {
            material.SetFloat(k_Surface, transparent ? k_SurfaceTransparent : k_SurfaceOpaque);
            material.SetFloat(k_Blend, k_BlendAlpha);
            material.SetFloat(k_SrcBlend, (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            material.SetFloat(k_DstBlend, (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            material.SetFloat(k_SrcBlendAlpha, (float)BlendMode.One);
            material.SetFloat(k_DstBlendAlpha, (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            material.SetFloat(k_ZWrite, transparent ? 0f : 1f);
            material.SetOverrideTag(k_RenderTypeTag, transparent ? "Transparent" : "Opaque");
            material.SetShaderPassEnabled(k_DepthOnlyPass, !transparent);
            material.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;

            if (transparent)
                material.EnableKeyword(k_TransparentKeyword);
            else
                material.DisableKeyword(k_TransparentKeyword);
        }

        static Texture2D PrepareNormalMap(string path)
        {
            if (path == null)
                return null;

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D PrepareLinearMap(string path)
        {
            if (path == null)
                return null;

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Packs metallic + roughness into "&lt;set&gt;_MetallicSmoothness.png". Null when the set has neither.</summary>
        static Texture2D CreateMetallicSmoothnessMap(PbrTextureSet set)
        {
            var roughnessPath = set.Get(PbrTextureSlot.Roughness);
            var metallicPath = set.Get(PbrTextureSlot.Metallic);
            if (roughnessPath == null && metallicPath == null)
                return null;

            var size = PbrTextureReader.GetImportedSize(roughnessPath ?? metallicPath);
            var roughness = roughnessPath != null ? PbrTextureReader.ReadLinearChannel(roughnessPath, 0, size.x, size.y) : null;
            var metallic = metallicPath != null ? PbrTextureReader.ReadLinearChannel(metallicPath, 0, size.x, size.y) : null;

            var pixels = PbrChannelPacker.PackMetallicSmoothness(metallic, roughness, size.x * size.y);
            var path = PbrMaterialPaths.MetallicSmoothnessPath(set.OutputFolder, set.SetName);
            return WritePng(path, pixels, size, sRGB: false);
        }

        /// <summary>Packs base colour + opacity into "&lt;set&gt;_BaseColorAlpha.png".</summary>
        static Texture2D CreateBaseColorAlphaMap(PbrTextureSet set)
        {
            var baseColorPath = set.Get(PbrTextureSlot.BaseColor);
            var size = PbrTextureReader.GetImportedSize(baseColorPath);
            var colors = PbrTextureReader.ReadColors(baseColorPath, size.x, size.y);
            var opacity = PbrTextureReader.ReadLinearChannel(set.Get(PbrTextureSlot.Opacity), 0, size.x, size.y);

            var pixels = PbrChannelPacker.PackBaseColorAlpha(colors, opacity);
            var path = PbrMaterialPaths.BaseColorAlphaPath(set.OutputFolder, set.SetName);
            return WritePng(path, pixels, size, sRGB: true);
        }

        static Texture2D WritePng(string assetPath, Color32[] pixels, Vector2Int size, bool sRGB)
        {
            var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, mipChain: false, linear: !sRGB);
            try
            {
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(Path.GetFullPath(assetPath), texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.sRGBTexture = sRGB;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = sRGB; // only the base colour + opacity map is a real transparency map
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }
}
