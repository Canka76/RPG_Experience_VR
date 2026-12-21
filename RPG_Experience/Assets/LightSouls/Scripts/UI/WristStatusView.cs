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

        /// <summary>
        /// Eases the bar toward the latest value. A new value only moves the target: mana regeneration sends one every
        /// frame, and restarting the ease from the bar's current fill on each of them froze the bar (a cast never showed).
        /// </summary>
        struct FillTween
        {
            float m_Target;
            bool m_Running;
            double m_LastTime;

            public bool IsRunning => m_Running;

            public void Snap(Image fill, float value)
            {
                m_Target = value;
                m_Running = false;
                fill.fillAmount = value;
            }

            public void Retarget(Image fill, float value, float duration)
            {
                if (duration <= 0f)
                {
                    Snap(fill, value);
                    return;
                }

                m_Target = value;
                if (fill.fillAmount == value)
                {
                    m_Running = false;
                    return;
                }
                if (!m_Running)
                    m_LastTime = Time.unscaledTimeAsDouble;
                m_Running = true;
            }

            public void Advance(Image fill, double now, float duration)
            {
                if (!m_Running)
                    return;

                var dt = (float)(now - m_LastTime);
                m_LastTime = now;
                if (duration <= 0f)
                {
                    Snap(fill, m_Target);
                    return;
                }

                // Most of the way in one duration, with a floor speed so it lands exactly on the value.
                var current = fill.fillAmount;
                var gap = Mathf.Abs(m_Target - current);
                var speed = Mathf.Max(gap * 4f / duration, 0.1f / duration);
                var next = Mathf.MoveTowards(current, m_Target, speed * dt);
                if (next == m_Target)
                    Snap(fill, m_Target);
                else
                    fill.fillAmount = next;
            }
        }
    }
}
