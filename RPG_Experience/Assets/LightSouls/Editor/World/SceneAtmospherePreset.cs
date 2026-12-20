using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G4 – Reusable atmosphere preset holding HDRI skybox parameters, computed sun alignment, exponential horizon fog,
    /// ambient/reflection settings, and optional baked <see cref="ReflectionProbe"/> layout.
    /// </summary>
    [CreateAssetMenu(menuName = "LightSouls/World/Scene Atmosphere Preset", fileName = "SceneAtmospherePreset")]
    public sealed class SceneAtmospherePreset : ScriptableObject
    {
        [Header("Skybox (HDRI Fog)")]
        [SerializeField] Texture2D m_HdriTexture;
        [SerializeField] Material m_SkyboxMaterial;
        [SerializeField, Range(0f, 8f)] float m_Exposure = 1f;
        [SerializeField, Range(0f, 360f)] float m_Rotation;
        [SerializeField, Range(-0.2f, 0.5f)] float m_HorizonFogHeight = 0.06f;
        [SerializeField, Range(0.01f, 1f)] float m_HorizonFogFalloff = 0.22f;
        [SerializeField, Range(0f, 1f)] float m_FogBlendStrength = 1f;
        [SerializeField] Color m_GroundColor = new Color(0.17f, 0.16f, 0.14f, 1f);
        [SerializeField, Range(0.01f, 0.5f)] float m_GroundFadeRange = 0.08f;

        [Header("Fog")]
        [SerializeField] bool m_EnableFog = true;
        [SerializeField] FogMode m_FogMode = FogMode.Exponential;
        [SerializeField] Color m_FogColor = new Color(0.65f, 0.72f, 0.80f, 1f);
        [SerializeField, Min(0f)] float m_FogDensity = 0.006f;
        [SerializeField, Tooltip("Artistic multiplier on the fog colour derived from the HDRI horizon (white = unchanged). Darken for gloomy scenes.")]
        Color m_FogColorTint = Color.white;

        [Header("Sun & Environment")]
        [SerializeField] Vector3 m_SunDirectionToSky = new Vector3(0.3f, 0.8f, 0.5f);
        [SerializeField] Color m_SunColor = Color.white;
        [SerializeField, Tooltip("Artistic multiplier on the sun colour derived from the HDRI (white = unchanged). Cool it for overcast moods.")]
        Color m_SunColorTint = Color.white;
        [SerializeField, Min(0f)] float m_SunIntensity = 2.2f;
        [SerializeField, Range(0f, 4f)] float m_AmbientIntensity = 1f;
        [SerializeField, Range(0f, 1f)] float m_ReflectionIntensity = 1f;
        [SerializeField] int m_DefaultReflectionResolution = 128;

        [Header("Baked Reflection Probes (max 4)")]
        [SerializeField] List<ReflectionProbeLayout> m_ReflectionProbes = new List<ReflectionProbeLayout>();

        public Texture2D HdriTexture => m_HdriTexture;
        public Material SkyboxMaterial => m_SkyboxMaterial;
        public float Exposure => m_Exposure;
        public float Rotation => m_Rotation;
        public float HorizonFogHeight => m_HorizonFogHeight;
        public float HorizonFogFalloff => m_HorizonFogFalloff;
        public float FogBlendStrength => m_FogBlendStrength;
        public Color GroundColor => m_GroundColor;
        public float GroundFadeRange => m_GroundFadeRange;
        public bool EnableFog => m_EnableFog;
        public FogMode FogMode => m_FogMode;
        public Color FogColor => m_FogColor;
        public float FogDensity => m_FogDensity;
        public Vector3 SunDirectionToSky => m_SunDirectionToSky;
        public Color SunColor => m_SunColor;
        public float SunIntensity => m_SunIntensity;
        public float AmbientIntensity => m_AmbientIntensity;
        public float ReflectionIntensity => m_ReflectionIntensity;
        public int DefaultReflectionResolution => m_DefaultReflectionResolution;
        public IReadOnlyList<ReflectionProbeLayout> ReflectionProbes => m_ReflectionProbes;

        /// <summary>Updates core preset values from <c>SceneAtmosphereBuilder</c>.</summary>
        public void Configure(
            Texture2D hdri,
            Material skyboxMaterial,
            float exposure,
            float rotation,
            float fogDensity,
            float sunIntensity,
            float ambientIntensity,
            float reflectionIntensity)
        {
            m_HdriTexture = hdri;
            m_SkyboxMaterial = skyboxMaterial;
            m_Exposure = exposure;
            m_Rotation = rotation;
            m_FogDensity = fogDensity;
            m_SunIntensity = sunIntensity;
            m_AmbientIntensity = ambientIntensity;
            m_ReflectionIntensity = reflectionIntensity;
        }

        /// <summary>Stores derived HDRI sun alignment and horizon fog color on the preset.</summary>
        public void SetDerivedAtmosphere(Vector3 sunDirectionToSky, Color sunColor, Color fogColor)
        {
            m_SunDirectionToSky = sunDirectionToSky.normalized;
            m_SunColor = sunColor * m_SunColorTint;
            m_FogColor = fogColor * m_FogColorTint;
        }

        /// <summary>Replaces the stored reflection probe layout.</summary>
        public void SetReflectionProbes(IEnumerable<ReflectionProbeLayout> layouts)
        {
            m_ReflectionProbes.Clear();
            if (layouts != null)
                m_ReflectionProbes.AddRange(layouts);
        }
    }
}
