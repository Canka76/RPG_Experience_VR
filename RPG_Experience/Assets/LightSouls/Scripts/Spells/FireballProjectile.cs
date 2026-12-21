using LightSouls.Audio;
using UnityEngine;

namespace LightSouls.Spells
{
    /// <summary>Moves a simple fireball and applies one hit of damage on impact, where it plays the impact sound.</summary>
    public sealed class FireballProjectile : MonoBehaviour
    {
        [Tooltip("Projectile travel speed in metres per second.")]
        [SerializeField, Min(0f)] private float speed = 12f;
        [Tooltip("Projectile lifetime before automatic cleanup.")]
        [SerializeField, Min(0.05f)] private float lifetime = 5f;
        [Tooltip("Damage applied to the first IDamageable hit.")]
        [SerializeField, Min(0f)] private float damage = 10f;
        [Tooltip("Optional layer filter for valid targets. Leave disabled to let the scene decide with colliders.")]
        [SerializeField] private bool filterTargetLayers;
        [SerializeField] private LayerMask targetLayers = ~0;
        [Tooltip("Whether trigger colliders should be considered for impact handling.")]
        [SerializeField] private bool hitTriggers = true;
        [SerializeField] private Rigidbody projectileBody;
        [Tooltip("Sound played where the fireball bursts (not when it fizzles out at the end of its lifetime).")]
        [SerializeField] private SfxCue impactCue = SfxCue.FireballImpact;

        private Vector3 direction;
        private bool launched;
        private bool impacted;

        public Vector3 Direction => direction;

        private void Awake()
        {
            if (projectileBody == null)
                projectileBody = GetComponent<Rigidbody>();
        }

        public void Launch(Vector3 launchDirection)
        {
            direction = launchDirection.sqrMagnitude > Mathf.Epsilon
                ? launchDirection.normalized
                : transform.forward;
            launched = direction.sqrMagnitude > Mathf.Epsilon;
            if (!launched)
                return;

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
            if (impacted || !hitTriggers || !IsTargetLayerAllowed(other.gameObject.layer))
                return;

            bool damaged = TryApplyDamage(other);
            if (damaged || !other.isTrigger)
                CleanupAfterImpact();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (impacted || !IsTargetLayerAllowed(collision.gameObject.layer))
                return;

            TryApplyDamage(collision.collider);
            CleanupAfterImpact();
        }

        private bool TryApplyDamage(Collider other)
        {
            foreach (MonoBehaviour component in other.GetComponentsInParent<MonoBehaviour>())
            {
                LightSouls.Player.IDamageable damageable = component as LightSouls.Player.IDamageable;
                if (damageable == null || damageable.IsDead)
                    continue;

                damageable.TakeDamage(damage);
                return true;
            }

            return false;
        }

        private bool IsTargetLayerAllowed(int layer)
        {
            return !filterTargetLayers || (targetLayers.value & (1 << layer)) != 0;
        }

        private void CleanupAfterImpact()
        {
            impacted = true;
            SfxPlayer.Play(impactCue, transform.position);
            Destroy(gameObject);
        }
    }
}
