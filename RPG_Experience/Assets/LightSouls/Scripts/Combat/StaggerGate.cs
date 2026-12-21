using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Tracks a stagger window and its cooldown ("poise"): with a cooldown, a fast series of hits staggers only once,
    /// so a boss cannot be stun-locked. Times are passed in, which keeps it testable.
    /// </summary>
    public sealed class StaggerGate
    {
        float m_StaggeredUntil = float.NegativeInfinity;
        float m_NextAllowed = float.NegativeInfinity;

        public bool IsStaggered(float now) => now < m_StaggeredUntil;

        /// <summary>Starts (or extends) a stagger unless it is on cooldown. Returns whether it was accepted.</summary>
        public bool TryBegin(float now, float duration, float cooldown)
        {
            if (duration <= 0f || now < m_NextAllowed)
                return false;

            m_StaggeredUntil = Mathf.Max(m_StaggeredUntil, now + duration);
            m_NextAllowed = now + Mathf.Max(0f, cooldown);
            return true;
        }

        public void Clear()
        {
            m_StaggeredUntil = float.NegativeInfinity;
            m_NextAllowed = float.NegativeInfinity;
        }
    }
}
