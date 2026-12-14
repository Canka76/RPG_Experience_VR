using System;
using UnityEngine;

namespace LightSouls.Player
{
    /// <summary>
    /// A clamped numeric resource such as health or mana.
    /// Plain C# so it can be reused and unit-tested without a scene.
    /// </summary>
    [Serializable]
    public class ResourcePool
    {
        [SerializeField, Min(0f)] float m_Max;
        [SerializeField, Min(0f)] float m_Start;

        float m_Current;
        bool m_Initialized;

        /// <summary>Raised with (current, max) whenever the value or the maximum changes.</summary>
        public event Action<float, float> Changed;

        public ResourcePool(float max, float start)
        {
            m_Max = Mathf.Max(0f, max);
            m_Start = start;
        }

        public float Max => m_Max;

        public float Current
        {
            get
            {
                EnsureInitialized();
                return m_Current;
            }
        }

        public float Normalized => m_Max > 0f ? Current / m_Max : 0f;
        public bool IsEmpty => Current <= 0f;
        public bool IsFull => Current >= m_Max;

        /// <summary>Adds up to <paramref name="amount"/>. Returns the amount actually added.</summary>
        public float Add(float amount)
        {
            if (!IsValidAmount(amount))
                return 0f;

            EnsureInitialized();
            var applied = Mathf.Clamp(amount, 0f, m_Max - m_Current);
            return Apply(applied);
        }

        /// <summary>Removes up to <paramref name="amount"/>. Returns the amount actually removed.</summary>
        public float Remove(float amount)
        {
            if (!IsValidAmount(amount))
                return 0f;

            EnsureInitialized();
            var applied = Mathf.Clamp(amount, 0f, m_Current);
            return -Apply(-applied);
        }

        /// <summary>Removes exactly <paramref name="amount"/> if available, otherwise nothing.</summary>
        public bool TrySpend(float amount)
        {
            if (!IsValidAmount(amount) || Current < amount)
                return false;

            Apply(-amount);
            return true;
        }

        public void Set(float max, float current)
        {
            m_Max = Mathf.Max(0f, max);
            m_Current = Mathf.Clamp(current, 0f, m_Max);
            m_Initialized = true;
            NotifyChanged();
        }

        public void Fill() => Set(m_Max, m_Max);

        public void NotifyChanged() => Changed?.Invoke(Current, m_Max);

        float Apply(float delta)
        {
            if (Mathf.Approximately(delta, 0f))
                return 0f;

            m_Current += delta;
            NotifyChanged();
            return delta;
        }

        static bool IsValidAmount(float amount) => !float.IsNaN(amount) && !float.IsInfinity(amount) && amount > 0f;

        void EnsureInitialized()
        {
            if (m_Initialized)
                return;

            m_Current = Mathf.Clamp(m_Start, 0f, m_Max);
            m_Initialized = true;
        }
    }
}
