using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Minions – Decides which colliders a hostile projectile passes through: its own launcher
    /// and any other enemy (minions and the boss do not hit each other).
    /// </summary>
    public static class ProjectileHitFilter
    {
        public static bool ShouldIgnore(Collider hit, Transform launcher)
        {
            if (hit == null)
                return true;

            if (launcher != null && hit.transform.IsChildOf(launcher))
                return true;

            return hit.GetComponentInParent<EnemyAI>() != null || hit.GetComponentInParent<BossAI>() != null;
        }
    }
}
