using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.Quest
{
    /// <summary>
    /// The village's weather follows the story: overcast and misty while the Shadow Heart (deep in the old mine) swallows
    /// the light, through the wolves and the goblins both, and the sun the scene was lit with once the heart is broken.
    /// The scene's own (sunny) settings are the "after" look; this darkens them on load. The first time a scene opens
    /// after the heart is broken, it starts overcast and clears up over a few seconds, so the player sees the light return.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestWeather : MonoBehaviour
    {
        [SerializeField, Tooltip("Overcast sky used until the quest is turned in. Empty: keep the scene's sky.")]
        Material m_GloomySky;
        [SerializeField] Color m_GloomyFogColor = new Color(0.52f, 0.56f, 0.6f);
        [SerializeField, Min(0f)] float m_GloomyFogDensity = 0.012f;
        [SerializeField] Color m_GloomySunColor = new Color(0.78f, 0.83f, 0.92f);
        [SerializeField, Range(0f, 1f)] float m_SunScale = 0.25f;
        [SerializeField, Range(0f, 1f)] float m_AmbientScale = 0.75f;
        [SerializeField, Min(0.1f)] float m_ClearSeconds = 6f;

        struct Look
        {
            public Material Sky;
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogDensity;
            public Color SunColor;
            public float SunIntensity;
            public float Ambient;
            public float Reflection;
        }

        Look m_Sunny;
        Look m_Gloomy;
        Light m_Sun;
        bool m_IsGloomy;

        bool m_Ready;

        // Scenes that have already shown the clear-up (the moment plays once per scene, then the sun just stays).
        static readonly System.Collections.Generic.HashSet<string> s_ClearedScenes = new System.Collections.Generic.HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_ClearedScenes.Clear();

        /// <summary>Forgets which scenes have shown the sky clearing up (a new run from the main menu).</summary>
        public static void ResetRun() => ResetStatics();

        // Start, not Awake: RenderSettings belong to the active scene, which is this one only once loading has finished.
        void Start()
        {
            m_Ready = true;
            m_Sun = RenderSettings.sun;
            if (m_Sun == null)
            {
                foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional)
                    {
                        m_Sun = light;
                        break;
                    }
                }
            }

            m_Sunny = new Look
            {
                Sky = RenderSettings.skybox,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogDensity = RenderSettings.fogDensity,
                SunColor = m_Sun != null ? m_Sun.color : Color.white,
                SunIntensity = m_Sun != null ? m_Sun.intensity : 1f,
                Ambient = RenderSettings.ambientIntensity,
                Reflection = RenderSettings.reflectionIntensity
            };
            m_Gloomy = m_Sunny;
            m_Gloomy.Sky = m_GloomySky != null ? m_GloomySky : m_Sunny.Sky;
            m_Gloomy.Fog = true;
            m_Gloomy.FogMode = FogMode.Exponential;
            m_Gloomy.FogColor = m_GloomyFogColor;
            m_Gloomy.FogDensity = Mathf.Max(m_GloomyFogDensity, m_Sunny.Fog ? m_Sunny.FogDensity : 0f);
            m_Gloomy.SunColor = m_GloomySunColor;
            m_Gloomy.SunIntensity = m_Sunny.SunIntensity * m_SunScale;
            m_Gloomy.Ambient = m_Sunny.Ambient * m_AmbientScale;
            m_Gloomy.Reflection = m_Sunny.Reflection * m_AmbientScale;

            var sceneName = gameObject.scene.name;
            var restored = DungeonQuestRun.LightRestored;
            m_IsGloomy = !restored || !s_ClearedScenes.Contains(sceneName);
            Apply(m_IsGloomy ? m_Gloomy : m_Sunny);
        }

        void Update()
        {
            if (m_Ready && m_IsGloomy && DungeonQuestRun.LightRestored)
            {
                m_IsGloomy = false;
                s_ClearedScenes.Add(gameObject.scene.name);
                StartCoroutine(ClearUp());
            }
        }

        IEnumerator ClearUp()
        {
            // Let the arrival fade finish first, so the player sees the sky open up.
            while (LightSouls.World.SceneTransitioner.IsRunning)
                yield return null;
            yield return new WaitForSecondsRealtime(1.5f);

            var skySwapped = false;
            for (var t = 0f; t < 1f; t += Time.unscaledDeltaTime / m_ClearSeconds)
            {
                var k = Mathf.SmoothStep(0f, 1f, t);
                Blend(m_Gloomy, m_Sunny, k);
                if (!skySwapped && k >= 0.5f)
                {
                    skySwapped = true;
                    RenderSettings.skybox = m_Sunny.Sky;
                    DynamicGI.UpdateEnvironment();
                }
                yield return null;
            }
            Apply(m_Sunny);
        }

        void Apply(Look look)
        {
            RenderSettings.skybox = look.Sky;
            RenderSettings.fog = look.Fog;
            RenderSettings.fogMode = look.FogMode;
            Blend(look, look, 1f);
            DynamicGI.UpdateEnvironment();
        }

        void Blend(Look from, Look to, float k)
        {
            RenderSettings.fogColor = Color.Lerp(from.FogColor, to.FogColor, k);
            RenderSettings.fogDensity = Mathf.Lerp(from.FogDensity, to.FogDensity, k);
            RenderSettings.ambientIntensity = Mathf.Lerp(from.Ambient, to.Ambient, k);
            RenderSettings.reflectionIntensity = Mathf.Lerp(from.Reflection, to.Reflection, k);
            if (m_Sun != null)
            {
                m_Sun.color = Color.Lerp(from.SunColor, to.SunColor, k);
                m_Sun.intensity = Mathf.Lerp(from.SunIntensity, to.SunIntensity, k);
            }
            if (k >= 1f)
            {
                RenderSettings.fog = to.Fog;
                RenderSettings.fogMode = to.FogMode;
            }
        }
    }
}
