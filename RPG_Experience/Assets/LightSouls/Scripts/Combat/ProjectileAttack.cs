using System.Collections;
using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Minions – Ranged attack for <see cref="EnemyAI"/>: after the attack animation's release moment,
    /// launches a slow <see cref="BossProjectile"/> at the target so the player can dodge or block it.
    /// </summary>
    [RequireComponent(typeof(EnemyAI))]
    public sealed class ProjectileAttack : MonoBehaviour, IEnemyAttack
    {
        [Tooltip("Projectile prefab carrying BossProjectile.")]
        [SerializeField] BossProjectile m_ProjectilePrefab;
        [Tooltip("Where the projectile appears, usually a child of the casting hand.")]
        [SerializeField] Transform m_SpawnPoint;
        [Tooltip("Projectile speed in m/s. Still dodgeable in VR at 7 (3.5 drifted so slowly it was no threat).")]
        [SerializeField, Min(0.1f)] float m_Speed = 7f;
        [SerializeField, Min(0f)] float m_Damage = 6f;
        [Tooltip("Seconds from the attack trigger to the release frame of the attack animation.")]
        [SerializeField, Min(0f)] float m_ReleaseDelay = 0.85f;
        [Tooltip("Fallback aim height above the target's root when there is no main camera (the player's head).")]
        [SerializeField, Min(0f)] float m_AimHeight = 1.3f;

        EnemyAI m_Enemy;

        void Awake()
        {
            m_Enemy = GetComponent<EnemyAI>();
        }

        public void PerformAttack(Transform target, LightSouls.Player.IDamageable damageable)
        {
            if (m_ProjectilePrefab != null && target != null && isActiveAndEnabled)
                StartCoroutine(ReleaseAfterDelay(target));
        }

        IEnumerator ReleaseAfterDelay(Transform target)
        {
            yield return new WaitForSeconds(m_ReleaseDelay);
            if (target == null || m_Enemy.IsDead)
                yield break;

            Vector3 origin = m_SpawnPoint != null ? m_SpawnPoint.position : transform.position + Vector3.up;
            Vector3 direction = AimPoint(target) - origin;
            if (direction.sqrMagnitude < Mathf.Epsilon)
                yield break;

            BossProjectile projectile = Instantiate(m_ProjectilePrefab, origin, Quaternion.LookRotation(direction));
            projectile.Launch(direction, m_Speed, m_Damage, transform);
        }

        /// <summary>The player's head: in room-scale VR the rig root can be far from where the player stands.</summary>
        Vector3 AimPoint(Transform target)
        {
            Camera head = Camera.main;
            return head != null ? head.transform.position : target.position + Vector3.up * m_AimHeight;
        }
    }
}
