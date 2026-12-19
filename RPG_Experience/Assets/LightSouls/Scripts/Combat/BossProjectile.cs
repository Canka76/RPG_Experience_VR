using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Simple ranged boss projectile with one-hit IDamageable impact handling. It passes through
    /// its launcher and other enemies (see <see cref="ProjectileHitFilter"/>), so minions and the
    /// boss never hit each other.
    /// </summary>
    public sealed class BossProjectile : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float speed = 10f;
        [SerializeField, Min(0.05f)] private float lifetime = 5f;
        [SerializeField, Min(0f)] private float damage = 12f;
        [SerializeField] private Rigidbody projectileBody;
        [SerializeField] private bool hitTriggers = true;

        private Vector3 direction;
        private Transform launcher;
        private bool launched;
        private bool impacted;

        private void Awake()
        {
            if (projectileBody == null)
                projectileBody = GetComponent<Rigidbody>();
        }

        public void Launch(Vector3 launchDirection, float speedOverride, float damageOverride)
        {
            Launch(launchDirection, speedOverride, damageOverride, null);
        }

        /// <summary>Launches the projectile; <paramref name="launchedBy"/> is never hit by it.</summary>
        public void Launch(Vector3 launchDirection, float speedOverride, float damageOverride, Transform launchedBy)
        {
            launcher = launchedBy;
            direction = launchDirection.sqrMagnitude > Mathf.Epsilon
                ? launchDirection.normalized
                : transform.forward;
            launched = direction.sqrMagnitude > Mathf.Epsilon;
            if (!launched)
                return;

            if (speedOverride > 0f)
                speed = speedOverride;
            if (damageOverride >= 0f)
                damage = damageOverride;

            if (projectileBody != null)
                projectileBody.linearVelocity = direction * speed;
            else
                transform.forward = direction;

            Destroy(gameObject, lifetime);
        }

        private void Update()
        {
            if (launched && projectileBody == null)
                transform.position += direction * speed * Time.deltaTime;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (impacted || !hitTriggers || ProjectileHitFilter.ShouldIgnore(other, launcher))
                return;

            TryHit(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (impacted || ProjectileHitFilter.ShouldIgnore(collision.collider, launcher))
                return;

            TryHit(collision.collider);
        }

        private void TryHit(Collider other)
        {
            foreach (MonoBehaviour component in other.GetComponentsInParent<MonoBehaviour>())
            {
                LightSouls.Player.IDamageable damageable = component as LightSouls.Player.IDamageable;
                if (damageable == null || damageable.IsDead)
                    continue;

                damageable.TakeDamage(damage);
                break;
            }

            impacted = true;
            Destroy(gameObject);
        }
    }
}
