using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Minions – How an enemy delivers its attack once <see cref="EnemyAI"/> decides to attack.
    /// Without one, EnemyAI hits its target directly (melee).
    /// </summary>
    public interface IEnemyAttack
    {
        void PerformAttack(Transform target, LightSouls.Player.IDamageable damageable);
    }
}
