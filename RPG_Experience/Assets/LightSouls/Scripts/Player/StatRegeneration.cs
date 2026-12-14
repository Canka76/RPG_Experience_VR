using UnityEngine;

namespace LightSouls.Player
{
    /// <summary>
    /// Slowly refills health and/or mana every frame. Kept separate from <see cref="PlayerStats"/>
    /// so the pool itself stays a pure data holder and regeneration can be tuned or removed per scene.
    /// </summary>
    [RequireComponent(typeof(PlayerStats))]
    public class StatRegeneration : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Health restored per second. 0 = off.")]
        float m_HealthPerSecond;

        [SerializeField, Min(0f), Tooltip("Mana restored per second. 0 = off.")]
        float m_ManaPerSecond = 2f;

        PlayerStats m_Stats;

        void Awake() => m_Stats = GetComponent<PlayerStats>();

        void Update()
        {
            if (m_Stats.IsDead)
                return;

            if (m_HealthPerSecond > 0f)
                m_Stats.Heal(m_HealthPerSecond * Time.deltaTime);

            if (m_ManaPerSecond > 0f)
                m_Stats.RestoreMana(m_ManaPerSecond * Time.deltaTime);
        }
    }
}
