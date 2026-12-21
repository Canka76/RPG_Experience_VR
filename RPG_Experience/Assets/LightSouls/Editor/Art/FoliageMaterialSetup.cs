using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Shared helper for configuring <c>LightSouls/Foliage</c> and <c>LightSouls/Emissive Flicker</c> materials
    /// from scripts, explicitly enabling/disabling shader keywords (shader toggle drawers only fire in the Inspector).
    /// </summary>
    public static class FoliageMaterialSetup
    {
        public const string FoliageShaderName = "LightSouls/Foliage";
        public const string EmissiveFlickerShaderName = "LightSouls/Emissive Flicker";

        const float k_NeedleSmoothness = 0.18f;
        const float k_BarkSmoothness = 0.12f;

        /// <summary>Configures a foliage card/needle material (alpha clip, double-sided, alpha-to-coverage, translucency).</summary>
        public static void ConfigureFoliageCards(Material material, float windHeight, float cutoff = 0.45f,
            float flutterScale = 1f, float windScale = 1f, float translucencyStrength = 0.6f)
        {
            var shader = Shader.Find(FoliageShaderName);
            if (shader == null || material == null)
                return;

            var baseMap = GetTex(material, "_BaseMap");
            var baseColor = GetColor(material, "_BaseColor", Color.white);
            var bumpMap = GetTex(material, "_BumpMap");
            var bumpScale = GetFloat(material, "_BumpScale", 1f);

            material.shader = shader;
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", baseColor);

            material.SetFloat("_AlphaClip", 1f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cutoff", cutoff);
            material.SetFloat("_AlphaToMask", 1f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_DoubleSidedNormals", 1f);

            SetOptionalMap(material, "_UseNormalMap", "_BumpMap", "_NORMALMAP", bumpMap);
            material.SetFloat("_BumpScale", bumpScale);

            material.SetFloat("_UseMaskMap", 0f);
            material.DisableKeyword("_MASKMAP");
            // Needles are matte: imported smoothness (often 1 from the Lit conversion) mirrors the sky and turns pines frosty blue.
            material.SetFloat("_Smoothness", k_NeedleSmoothness);

            material.SetColor("_TranslucencyColor", new Color(0.55f, 0.65f, 0.25f, 1f));
            material.SetFloat("_TranslucencyStrength", translucencyStrength);
            material.SetFloat("_TranslucencyPower", 4f);

            material.SetFloat("_WindScale", windScale);
            material.SetFloat("_FlutterScale", flutterScale);
            material.SetFloat("_WindHeight", windHeight);
            material.SetFloat("_UseVertexColorWind", 0f);
            material.DisableKeyword("_WIND_VERTEXCOLOR");

            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = 2450;
            EditorUtility.SetDirty(material);
        }

        /// <summary>Configures a bark/trunk material using <c>LightSouls/Foliage</c> so trunk and branches sway together.</summary>
        public static void ConfigureBark(Material material, float windHeight, float windScale = 1f)
        {
            var shader = Shader.Find(FoliageShaderName);
            if (shader == null || material == null)
                return;

            var baseMap = GetTex(material, "_BaseMap");
            var baseColor = GetColor(material, "_BaseColor", Color.white);
            var bumpMap = GetTex(material, "_BumpMap");
            var bumpScale = GetFloat(material, "_BumpScale", 1f);

            material.shader = shader;
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", baseColor);

            material.SetFloat("_AlphaClip", 0f);
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cutoff", 0f);
            material.SetFloat("_AlphaToMask", 1f);
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.SetFloat("_DoubleSidedNormals", 0f);

            SetOptionalMap(material, "_UseNormalMap", "_BumpMap", "_NORMALMAP", bumpMap);
            material.SetFloat("_BumpScale", bumpScale);

            material.SetFloat("_UseMaskMap", 0f);
            material.DisableKeyword("_MASKMAP");
            material.SetFloat("_Smoothness", k_BarkSmoothness);

            material.SetFloat("_TranslucencyStrength", 0f);
            material.SetFloat("_WindScale", windScale);
            material.SetFloat("_FlutterScale", 0f);
            material.SetFloat("_WindHeight", windHeight);
            material.SetFloat("_UseVertexColorWind", 0f);
            material.DisableKeyword("_WIND_VERTEXCOLOR");

            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(material);
        }

        /// <summary>
        /// Switches an opaque emissive material to <c>LightSouls/Emissive Flicker</c>, preserving its base/emission colors
        /// and maps, setting <see cref="MaterialGlobalIlluminationFlags.BakedEmissive"/>.
        /// </summary>
        public static void ConfigureEmissiveFlicker(Material material, float flickerAmount = 0.35f, float flickerSpeed = 6f)
        {
            var shader = Shader.Find(EmissiveFlickerShaderName);
            if (shader == null || material == null)
                return;

            var baseMap = GetTex(material, "_BaseMap");
            var baseColor = GetColor(material, "_BaseColor", Color.white);
            var bumpMap = GetTex(material, "_BumpMap");
            var bumpScale = GetFloat(material, "_BumpScale", 1f);
            var msMap = GetTex(material, "_MetallicGlossMap");
            var metallic = GetFloat(material, "_Metallic", 0f);
            var smoothness = GetFloat(material, "_Smoothness", 0.5f);
            var aoMap = GetTex(material, "_OcclusionMap");
            var aoStrength = GetFloat(material, "_OcclusionStrength", 1f);
            var emissionMap = GetTex(material, "_EmissionMap");
            var emissionColor = GetColor(material, "_EmissionColor", baseColor * 2f);

            material.shader = shader;
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", baseColor);

            SetOptionalMap(material, "_UseNormalMap", "_BumpMap", "_NORMALMAP", bumpMap);
            material.SetFloat("_BumpScale", bumpScale);

            SetOptionalMap(material, "_UseMetallicGlossMap", "_MetallicGlossMap", "_METALLICSPECGLOSSMAP", msMap);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);

            SetOptionalMap(material, "_UseOcclusionMap", "_OcclusionMap", "_OCCLUSIONMAP", aoMap);
            material.SetFloat("_OcclusionStrength", aoStrength);

            material.SetTexture("_EmissionMap", emissionMap);
            material.SetColor("_EmissionColor", emissionColor);
            material.SetFloat("_FlickerAmount", flickerAmount);
            material.SetFloat("_FlickerSpeed", flickerSpeed);

            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(material);
        }

        /// <summary>Clears <see cref="StaticEditorFlags.BatchingStatic"/> while preserving all other static flags.</summary>
        public static bool DisableStaticBatching(GameObject go)
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(go);
            if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                return false;

            GameObjectUtility.SetStaticEditorFlags(go, flags & ~StaticEditorFlags.BatchingStatic);
            return true;
        }

        static void SetOptionalMap(Material mat, string toggleProp, string texProp, string keyword, Texture tex)
        {
            mat.SetTexture(texProp, tex);
            if (tex != null)
            {
                mat.SetFloat(toggleProp, 1f);
                mat.EnableKeyword(keyword);
            }
            else
            {
                mat.SetFloat(toggleProp, 0f);
                mat.DisableKeyword(keyword);
            }
        }

        static Texture GetTex(Material m, string prop) => m.HasProperty(prop) ? m.GetTexture(prop) : null;
        static Color GetColor(Material m, string prop, Color fallback) => m.HasProperty(prop) ? m.GetColor(prop) : fallback;
        static float GetFloat(Material m, string prop, float fallback) => m.HasProperty(prop) ? m.GetFloat(prop) : fallback;
    }
}
