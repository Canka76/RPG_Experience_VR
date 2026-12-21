namespace LightSouls.Combat
{
    /// <summary>
    /// Turns a blade speed signal into discrete swings for the whoosh sound: a swing starts when the speed rises over
    /// <see cref="StartSpeed"/>, and the next one only after the blade slowed below <see cref="RearmSpeed"/> and
    /// <see cref="Cooldown"/> seconds passed. Times are passed in, which keeps it testable.
    /// </summary>
    public sealed class SwingDetector
    {
        bool m_Armed = true;
        float m_NextAllowed = float.NegativeInfinity;

        public SwingDetector(float startSpeed, float rearmSpeed, float cooldown)
        {
            StartSpeed = startSpeed;
            RearmSpeed = rearmSpeed < startSpeed ? rearmSpeed : startSpeed;
            Cooldown = cooldown < 0f ? 0f : cooldown;
        }

        public float StartSpeed { get; }
        public float RearmSpeed { get; }
        public float Cooldown { get; }

        /// <summary>Feeds one speed sample (m/s) at time <paramref name="now"/>; true on the sample that starts a swing.</summary>
        public bool Sample(float speed, float now)
        {
            if (!m_Armed)
            {
                if (speed <= RearmSpeed)
                    m_Armed = true;
                return false;
            }

            if (speed < StartSpeed || now < m_NextAllowed)
                return false;

            m_Armed = false;
            m_NextAllowed = now + Cooldown;
            return true;
        }

        /// <summary>Forgets the current swing (e.g. when the sword is let go).</summary>
        public void Reset()
        {
            m_Armed = true;
            m_NextAllowed = float.NegativeInfinity;
        }
    }
}
