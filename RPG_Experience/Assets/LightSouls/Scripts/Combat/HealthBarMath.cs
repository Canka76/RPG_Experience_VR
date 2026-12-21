using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>Pure rules shared by <see cref="EnemyHealthBar"/> and <see cref="BossNameplate"/>.</summary>
    public static class HealthBarMath
    {
        /// <summary>Fill fraction in [0, 1]; 0 for a non-positive maximum.</summary>
        public static float Fill(float current, float max) => max > 0f ? Mathf.Clamp01(current / max) : 0f;

        /// <summary>A regular enemy's bar appears after its first hit and goes away when it dies.</summary>
        public static bool ShouldShow(bool hasBeenHit, bool isDead) => hasBeenHit && !isDead;
    }
}
