using System;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G3 – Shared material rules for the village FBX (<c>Baslangic_Koyu.fbx</c>), used by both
    /// <c>BaslangicKoyuImporter</c> and <see cref="VillageMaterialRemapper"/> so external URP materials keep
    /// branch alpha-clipping and emissive lamp/ember/crystal/potion glow.
    /// </summary>
    public static class VillageMaterialRules
    {
        const float k_BranchCutoff = 0.45f;
        const int k_CutoutRenderQueue = 2450;
        const float k_EmissionMultiplier = 2.5f;
        const float k_PotionEmissionMultiplier = 0.35f;
        const float k_PotionSmoothness = 0.85f;
        const float k_PotionMetallic = 0f;

        static readonly string[] s_FlickerEmissivePrefixes =
        {
            "M_Lantern",
            "M_Ember",
            "M_Crystal"
        };

        static readonly string[] s_PotionEmissivePrefixes =
        {
            "M_Brew",
            "M_Potion"
        };

        /// <summary>Returns true for pine branch cutout materials.</summary>
        public static bool IsBranchMaterial(string materialName) =>
            !string.IsNullOrEmpty(materialName) &&
            materialName.IndexOf("Branch", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Returns true for flame/crystal emissive village prop materials.</summary>
        public static bool IsFlickerEmissiveMaterial(string materialName) =>
            StartsWithAny(materialName, s_FlickerEmissivePrefixes);

        /// <summary>Returns true for potion/brew glass emissive materials (low emission, glossy dielectric).</summary>
        public static bool IsPotionOrBrewMaterial(string materialName) =>
            StartsWithAny(materialName, s_PotionEmissivePrefixes);

        /// <summary>Returns true for any emissive village prop material (lantern, ember, crystal, brew, potion).</summary>
        public static bool IsEmissiveMaterial(string materialName) =>
            IsFlickerEmissiveMaterial(materialName) || IsPotionOrBrewMaterial(materialName);

        static bool StartsWithAny(string materialName, string[] prefixes)
        {
            if (string.IsNullOrEmpty(materialName))
                return false;

            foreach (var prefix in prefixes)
            {
                if (materialName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>Applies branch cutout, potion glass, and emissive rules to <paramref name="material"/> based on its name.</summary>
        public static void ApplySpecialRules(Material material)
        {
            if (material == null)
                return;

            var isUrp = material.shader != null && material.shader.name.Contains("Universal");
            var name = material.name;

            if (IsBranchMaterial(name))
            {
                material.SetFloat("_Cutoff", k_BranchCutoff);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = k_CutoutRenderQueue;
                if (isUrp)
                {
                    material.SetFloat("_AlphaClip", 1f);
                    material.SetFloat("_Cull", 0f);
                }
                else
                {
                    material.SetFloat("_Mode", 1f);
                }
            }

            if (IsPotionOrBrewMaterial(name))
            {
                var baseColor = material.HasProperty("_BaseColor")
                    ? material.GetColor("_BaseColor")
                    : (material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", baseColor * k_PotionEmissionMultiplier);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (material.HasProperty("_Smoothness"))
                    material.SetFloat("_Smoothness", k_PotionSmoothness);
                if (material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", k_PotionMetallic);
            }
            else if (IsFlickerEmissiveMaterial(name))
            {
                var baseColor = material.HasProperty("_BaseColor")
                    ? material.GetColor("_BaseColor")
                    : (material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", baseColor * k_EmissionMultiplier);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }
    }
}
