using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>Floating name and health bar above a boss. It turns to face the camera and hides when the boss dies.</summary>
    [DisallowMultipleComponent]
    public sealed class BossNameplate : MonoBehaviour
    {
        [SerializeField] BossAI m_Boss;
        [SerializeField, Tooltip("Bar pivoted at its left edge; its local X scale follows the boss health.")]
        Transform m_Fill;

        Transform m_Camera;
        float m_FullWidth;

        void Awake()
        {
            if (m_Fill != null)
                m_FullWidth = m_Fill.localScale.x;
        }

        void LateUpdate()
        {
            if (m_Boss == null)
                return;

            if (m_Boss.IsDead)
            {
                gameObject.SetActive(false);
                return;
            }

            if (m_Fill != null)
            {
                var scale = m_Fill.localScale;
                scale.x = m_FullWidth * HealthBarMath.Fill(m_Boss.CurrentHealth, m_Boss.MaxHealth);
                m_Fill.localScale = scale;
            }

            if (m_Camera == null && Camera.main != null)
                m_Camera = Camera.main.transform;
            if (m_Camera != null)
            {
                var away = transform.position - m_Camera.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(away);
            }
        }
    }
}
