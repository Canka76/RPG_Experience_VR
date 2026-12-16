using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>Simple ranged boss projectile with one-hit IDamageable impact handling.</summary>
    public sealed class BossProjectile : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float speed = 10f;
        [SerializeField, Min(0.05f)] private float lifetime = 5f;
        [SerializeField, Min(0f)] private float damage = 12f;
        [SerializeField] private Rigidbody projectileBody;
        [SerializeField] private bool hitTriggers = true;

        private Vector3 direction;
        private bool launched;
        private bool impacted;

        private void Awake()
        {
            if (projectileBody == null)
                projectileBody = GetComponent<Rigidbody>();
        }

        public void Launch(Vector3 launchDirection, float speedOverride, float damageOverride)
        {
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
            if (impacted || !hitTriggers)
                return;

            TryHit(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (impacted)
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
