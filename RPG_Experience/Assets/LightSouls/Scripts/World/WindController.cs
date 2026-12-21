using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// Graphics overhaul – Feeds the global wind used by the "LightSouls/Foliage" shader (LightSoulsWind.hlsl).
    /// Reads an optional <see cref="WindZone"/> (treated as directional) or its own fallback values with
    /// the direction taken from this transform's forward, and pushes them to the shader globals every frame.
    /// One per scene. When disabled the globals are zeroed, so foliage stands still instead of freezing mid-sway.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class WindController : MonoBehaviour
    {
        static readonly int s_WindDirectionId = Shader.PropertyToID("_LS_WindDirection");
        static readonly int s_WindParamsId = Shader.PropertyToID("_LS_WindParams");

        // Below this squared length the flattened forward is treated as vertical (no horizontal wind).
        const float k_MinHorizontalSqrMagnitude = 1e-6f;

        [SerializeField, Tooltip("Optional. When set, direction (its forward), Main, Turbulence, Pulse Magnitude and Pulse Frequency (Hz) come from this WindZone and the values below are ignored.")]
        WindZone m_WindZone;

        [SerializeField, Range(0f, 2f), Tooltip("Steady wind strength. 1 = a ~8 m pine leans about 0.35 m at the tip.")]
        float m_Strength = 0.6f;

        [SerializeField, Range(0f, 2f), Tooltip("Extra bend added at the peak of a gust, on top of Strength.")]
        float m_GustStrength = 0.4f;

        [SerializeField, Range(0f, 2f), Tooltip("Gust cycles per second. 0.1 - 0.3 reads as natural gusting.")]
        float m_GustFrequency = 0.2f;

        [SerializeField, Range(0f, 2f), Tooltip("High-frequency needle / leaf flutter, independent of the main sway.")]
        float m_Turbulence = 0.3f;

        void OnDisable()
        {
            Shader.SetGlobalVector(s_WindDirectionId, Vector4.zero);
            Shader.SetGlobalVector(s_WindParamsId, Vector4.zero);
        }

        void Update()
        {
            var hasZone = m_WindZone != null;
            var source = hasZone ? m_WindZone.transform : transform;

            Shader.SetGlobalVector(s_WindDirectionId, HorizontalDirection(source.forward));
            Shader.SetGlobalVector(s_WindParamsId, hasZone
                ? new Vector4(m_WindZone.windMain, m_WindZone.windPulseMagnitude, m_WindZone.windPulseFrequency, m_WindZone.windTurbulence)
                : new Vector4(m_Strength, m_GustStrength, m_GustFrequency, m_Turbulence));
        }

        /// <summary>
        /// Wind blows horizontally: flattens <paramref name="forward"/> onto the XZ plane and normalizes it.
        /// Returns zero for a straight up/down forward, which the shader treats as "no bend".
        /// </summary>
        static Vector4 HorizontalDirection(Vector3 forward)
        {
            var flat = new Vector3(forward.x, 0f, forward.z);
            var direction = flat.sqrMagnitude > k_MinHorizontalSqrMagnitude ? flat.normalized : Vector3.zero;
            return new Vector4(direction.x, direction.y, direction.z, 0f);
        }
    }
}
