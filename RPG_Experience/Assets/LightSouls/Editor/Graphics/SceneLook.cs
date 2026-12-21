using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Art direction for one story scene: sky, sun or moon, ambient, fog, lightmap bake quality, the PC colour grade and
    /// the ambient particles. <see cref="SceneLookDirector"/> applies it idempotently (and the story builders call it at the
    /// end of every rebuild), so tuning happens here, not in the scene. Every value is absolute: applying twice changes
    /// nothing. Platform split: the Quest renderer has no post-processing, so the grade block only affects PC; everything
    /// else (lighting, fog, sky, particles) is shared and has to look right without tonemapping.
    /// </summary>
    [CreateAssetMenu(menuName = "LightSouls/Graphics/Scene Look", fileName = "SceneLook")]
    public sealed class SceneLook : ScriptableObject
    {
        public enum AmbienceKind { None, Dust, Motes, Embers, Fireflies }

        [Header("Sky (LightSouls/Skybox HDRI Fog). No HDRI = no skybox (camera clears to the fog colour).")]
        public Texture2D Hdri;
        [Range(0f, 4f)] public float SkyExposure = 1f;
        [Range(0f, 360f)] public float SkyRotation;
        public Color SkyTint = Color.white;
        [Range(-0.2f, 0.5f)] public float HorizonFogHeight = 0.08f;
        [Range(0.01f, 1f)] public float HorizonFogFalloff = 0.25f;
        public Color SkyGroundColor = new Color(0.08f, 0.08f, 0.09f);

        [Header("Sun / moon (the scene's directional light)")]
        public bool HasSun = true;
        [Tooltip("Aim the light at the brightest point of the HDRI (a visible sun or moon). Off: use Sun Yaw / Pitch.")]
        public bool SunFromHdri;
        [Range(0f, 360f)] public float SunYaw = 210f;
        [Range(2f, 89f)] public float SunPitch = 35f;
        public Color SunColor = Color.white;
        [Min(0f)] public float SunIntensity = 1f;
        [Range(0f, 1f)] public float SunShadowStrength = 0.85f;

        [Header("Ambient")]
        public AmbientMode AmbientMode = AmbientMode.Trilight;
        public Color AmbientSky = new Color(0.35f, 0.4f, 0.5f);
        public Color AmbientEquator = new Color(0.22f, 0.24f, 0.27f);
        public Color AmbientGround = new Color(0.08f, 0.07f, 0.06f);
        [Range(0f, 2f), Tooltip("Only used when Ambient Mode is Skybox.")] public float AmbientIntensity = 1f;
        [Range(0f, 1f)] public float ReflectionIntensity = 0.8f;

        [Header("Fog (exponential: cheap on Quest)")]
        [Tooltip("Fog colour = the HDRI's horizon colour × Fog Color, so distant geometry melts into the sky without a seam.")]
        public bool FogFromHorizon;
        public Color FogColor = new Color(0.4f, 0.45f, 0.5f);
        [Min(0f)] public float FogDensity = 0.012f;

        [Header("Story weather (QuestWeather: the look until the Shadow Heart is broken). No HDRI = this scene's sky, dimmer.")]
        public Texture2D GloomyHdri;
        [Range(0f, 4f)] public float GloomyExposure = 0.7f;
        public Color GloomyTint = new Color(0.82f, 0.86f, 0.94f);
        public Color GloomyFogColor = new Color(0.42f, 0.46f, 0.52f);
        [Min(0f)] public float GloomyFogDensity = 0.015f;
        public Color GloomySunColor = new Color(0.62f, 0.69f, 0.78f);
        [Range(0f, 1f)] public float GloomySunScale = 0.3f;
        [Range(0f, 1f)] public float GloomyAmbientScale = 0.75f;

        [Header("Baked lighting (written to the scene's LightingSettings)")]
        [Range(2f, 40f)] public float LightmapResolution = 8f;
        public int LightmapMaxSize = 2048;
        [Tooltip("Directional lightmaps keep normal-map detail under baked light; 2× lightmap memory.")]
        public bool DirectionalLightmaps;
        [Range(0.1f, 3f)] public float BakedAoDistance = 0.6f;
        [Range(1, 4)] public int Bounces = 2;

        [Header("PC colour grade (local volume over PC_GlobalVolume; Quest ignores it)")]
        [Range(-100f, 100f)] public float Temperature;
        [Range(-100f, 100f)] public float Tint;
        [Range(-2f, 2f)] public float PostExposure;
        [Range(-100f, 100f)] public float Contrast = 8f;
        [Range(-100f, 100f)] public float Saturation = -5f;
        public Color ColorFilter = Color.white;
        [Range(0f, 2f)] public float BloomIntensity = 0.3f;
        [Range(0.5f, 2f)] public float BloomThreshold = 1.1f;
        public Color ShadowsTint = Color.white;
        public Color HighlightsTint = Color.white;

        [Header("Ambient particles (follow the player, world space, additive, no shadows)")]
        public AmbienceKind Ambience = AmbienceKind.None;
        public Color AmbienceColor = new Color(1f, 0.9f, 0.7f, 0.35f);
        [Range(0, 400)] public int AmbienceCount = 60;
        public Vector3 AmbienceBox = new Vector3(12f, 4f, 12f);
    }
}
