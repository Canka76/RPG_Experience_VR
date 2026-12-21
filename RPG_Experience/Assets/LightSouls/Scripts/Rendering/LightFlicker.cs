using UnityEngine;

namespace LightSouls.Rendering
{
    /// <summary>
    /// Gentle fire flicker for a realtime or mixed light: smooth noise on intensity (and a hint of range), never a strobe,
    /// so it stays comfortable in VR. Baked lights cannot change at runtime, so the component disables itself on them.
    /// Each light gets its own noise offset so neighbouring fires do not pulse in sync.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class LightFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 0.5f), Tooltip("Largest intensity change as a fraction of the base intensity.")]
        float m_Amount = 0.18f;
        [SerializeField, Range(0.1f, 6f), Tooltip("How fast the flame wavers (noise cycles per second).")]
        float m_Speed = 1.6f;
        [SerializeField, Range(0f, 0.2f), Tooltip("Fraction of range that breathes with the flame.")]
        float m_RangeAmount = 0.04f;

        Light m_Light;
        float m_BaseIntensity;
        float m_BaseRange;
        float m_Seed;

        void Awake()
        {
            m_Light = GetComponent<Light>();
            if (m_Light.bakingOutput.lightmapBakeType == LightmapBakeType.Baked)
            {
                enabled = false;
                return;
            }
            m_BaseIntensity = m_Light.intensity;
            m_BaseRange = m_Light.range;
            m_Seed = Random.Range(0f, 1000f);
        }

        void Update()
        {
            var t = Time.time * m_Speed + m_Seed;
            // Two octaves: a slow sway plus a faster lick, centred on zero.
            var n = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 1.4f + (Mathf.PerlinNoise(t * 3.1f, 7.1f) - 0.5f) * 0.6f;
            m_Light.intensity = m_BaseIntensity * (1f + n * m_Amount);
            m_Light.range = m_BaseRange * (1f + n * m_RangeAmount);
        }

        void OnDisable()
        {
            if (m_Light != null && m_BaseIntensity > 0f)
            {
                m_Light.intensity = m_BaseIntensity;
                m_Light.range = m_BaseRange;
            }
        }
    }
}
