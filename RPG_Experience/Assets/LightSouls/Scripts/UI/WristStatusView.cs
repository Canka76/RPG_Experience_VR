using LightSouls.Player;
using UnityEngine;
using UnityEngine.UI;

namespace LightSouls.UI
{
    [DisallowMultipleComponent]
    public sealed class WristStatusView : MonoBehaviour
    {
        [SerializeField] PlayerStats m_Stats;
        [SerializeField] Image m_HealthFill;
        [SerializeField] Image m_ManaFill;
        [SerializeField, Min(0f)] float m_TweenDuration = 0.2f;

        FillTween m_HealthTween;
        FillTween m_ManaTween;

        /// <summary>Sets the stats to show. Call it before the view is enabled (see WristStatusInstaller).</summary>
        public void Bind(PlayerStats stats) => m_Stats = stats;

        void OnEnable()
        {
            if (m_Stats == null || m_HealthFill == null || m_ManaFill == null)
            {
                Debug.LogError("Wrist status requires PlayerStats and both fill images.", this);
                return;
            }

            m_HealthTween.Snap(m_HealthFill, m_Stats.HealthNormalized);
            m_ManaTween.Snap(m_ManaFill, m_Stats.ManaNormalized);
            m_Stats.HealthChanged.AddListener(OnHealthChanged);
            m_Stats.ManaChanged.AddListener(OnManaChanged);
        }

        void OnDisable()
        {
            if (m_Stats == null)
                return;

            m_Stats.HealthChanged.RemoveListener(OnHealthChanged);
            m_Stats.ManaChanged.RemoveListener(OnManaChanged);
        }

        void OnHealthChanged(float current, float maximum) =>
            m_HealthTween.Retarget(m_HealthFill, Fraction(current, maximum), m_TweenDuration);

        void OnManaChanged(float current, float maximum) =>
            m_ManaTween.Retarget(m_ManaFill, Fraction(current, maximum), m_TweenDuration);

        void Update()
        {
            if (!m_HealthTween.IsRunning && !m_ManaTween.IsRunning)
                return;

            var now = Time.unscaledTimeAsDouble;
            m_HealthTween.Advance(m_HealthFill, now, m_TweenDuration);
            m_ManaTween.Advance(m_ManaFill, now, m_TweenDuration);
        }

        static float Fraction(float current, float maximum) => maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;

        struct FillTween
        {
            float m_From;
            float m_Target;
            double m_StartedAt;

            public bool IsRunning => m_From != m_Target;

            public void Snap(Image fill, float value)
            {
                m_From = m_Target = value;
                fill.fillAmount = value;
            }

            public void Retarget(Image fill, float value, float duration)
            {
                if (duration <= 0f)
                {
                    Snap(fill, value);
                    return;
                }

                if (value == m_Target)
                    return;

                m_From = fill.fillAmount;
                m_Target = value;
                m_StartedAt = Time.unscaledTimeAsDouble;
            }

            public void Advance(Image fill, double now, float duration)
            {
                if (!IsRunning)
                    return;

                var elapsed = now - m_StartedAt;
                if (elapsed >= duration)
                {
                    Snap(fill, m_Target);
                    return;
                }

                var remaining = 1f - (float)(elapsed / duration);
                fill.fillAmount = Mathf.LerpUnclamped(m_Target, m_From, remaining * remaining);
            }
        }
    }
}
