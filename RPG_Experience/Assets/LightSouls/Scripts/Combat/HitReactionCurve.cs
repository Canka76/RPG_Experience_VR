using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>Pure curves for <see cref="HitReaction"/>: the scale punch and the ease-out knockback.</summary>
    public static class HitReactionCurve
    {
        /// <summary>Extra scale at <paramref name="time"/>: rises to <paramref name="amount"/> and back to 0 over <paramref name="duration"/>.</summary>
        public static float Punch(float time, float duration, float amount)
        {
            if (duration <= 0f || time <= 0f || time >= duration)
                return 0f;
            return amount * Mathf.Sin(Mathf.PI * (time / duration));
        }

        /// <summary>Fraction of the knockback distance covered at <paramref name="time"/> (fast start, soft stop).</summary>
        public static float Knockback(float time, float duration)
        {
            if (duration <= 0f)
                return 1f;
            float x = Mathf.Clamp01(time / duration);
            return 1f - (1f - x) * (1f - x);
        }
    }
}
