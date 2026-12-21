using System.Collections.Generic;
using LightSouls.Audio;
using LightSouls.Player;
using LightSouls.Potions;
using UnityEngine;

namespace LightSouls.Spells
{
    /// <summary>
    /// A spell projectile flying straight along its launch direction. With Explosion Radius 0 it damages the first
    /// target it hits (the staff's basic bolt); with a radius above 0 it explodes on impact and damages every target
    /// in the radius (the rune fireball). The player is never damaged and the caster's own colliders are passed through.
    /// </summary>
    public sealed class FireballProjectile : MonoBehaviour
    {
        [Tooltip("Projectile travel speed in metres per second.")]
        [SerializeField, Min(0f)] private float speed = 12f;
        [Tooltip("Projectile lifetime before automatic cleanup.")]
        [SerializeField, Min(0.05f)] private float lifetime = 5f;
        [Tooltip("Damage applied to the first IDamageable hit (only without an explosion).")]
        [SerializeField, Min(0f)] private float damage = 10f;
        [Tooltip("Optional layer filter for valid targets. Leave disabled to let the scene decide with colliders.")]
        [SerializeField] private bool filterTargetLayers;
        [SerializeField] private LayerMask targetLayers = ~0;
        [Tooltip("Whether trigger colliders should be considered for impact handling.")]
        [SerializeField] private bool hitTriggers = true;
        [SerializeField] private Rigidbody projectileBody;
        [Tooltip("Sound played where the projectile bursts (not when it fizzles out at the end of its lifetime).")]
        [SerializeField] private SfxCue impactCue = SfxCue.FireballImpact;

        [Header("Explosion (0 radius = single-target hit)")]
        [Tooltip("Radius (m) of the area damage on impact. 0 turns the explosion off.")]
        [SerializeField, Min(0f)] private float explosionRadius;
        [Tooltip("Damage at the centre of the explosion.")]
        [SerializeField, Min(0f)] private float explosionDamage = 40f;
        [Tooltip("Fraction of the explosion damage a target at the very edge of the radius still takes.")]
        [SerializeField, Range(0f, 1f)] private float explosionEdgeDamage = 0.5f;
        [Tooltip("Colour of the explosion sparks and flash.")]
        [SerializeField] private Color explosionColor = new Color(1f, 0.45f, 0.1f);
        [SerializeField] private PotionBurstSettings explosionBurst = new PotionBurstSettings(140, 7f, 0.14f, 0.7f, -0.15f, 0.3f);

        private readonly List<Collider> ownColliders = new List<Collider>();
        private readonly List<Transform> ignoredRoots = new List<Transform>();
        private Vector3 direction;
        private bool launched;
        private bool impacted;

        public Vector3 Direction => direction;
        public float Damage => damage;
        public float ExplosionRadius => explosionRadius;
        public float ExplosionDamage => explosionDamage;

        private void Awake()
        {
            if (projectileBody == null)
                projectileBody = GetComponent<Rigidbody>();
            GetComponentsInChildren(true, ownColliders);
        }

        /// <summary>The projectile flies through everything under <paramref name="root"/> (the staff, the player rig).</summary>
        public void IgnoreCollisionsWith(Transform root)
        {
            if (root == null || ignoredRoots.Contains(root))
                return;
            ignoredRoots.Add(root);
            foreach (Collider other in root.GetComponentsInChildren<Collider>(true))
                foreach (Collider own in ownColliders)
                    if (own != null && other != null)
                        Physics.IgnoreCollision(own, other);
        }

        public void Launch(Vector3 launchDirection)
        {
            // The player can never be hit by their own spell.
            if (PlayerStats.Instance != null)
                IgnoreCollisionsWith(PlayerStats.Instance.transform);

            direction = launchDirection.sqrMagnitude > Mathf.Epsilon
                ? launchDirection.normalized
                : transform.forward;
            launched = direction.sqrMagnitude > Mathf.Epsilon;
            if (!launched)
                return;

            transform.forward = direction;
            if (projectileBody != null)
                projectileBody.linearVelocity = direction * speed;

            Destroy(gameObject, lifetime);
        }

        private void Update()
        {
            if (launched && projectileBody == null)
                transform.position += direction * speed * Time.deltaTime;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (impacted || !hitTriggers || IsIgnored(other) || !IsTargetLayerAllowed(other.gameObject.layer))
                return;

            // Triggers that are not targets (doors, pickup zones) are flown through.
            if (FindTarget(other) != null || !other.isTrigger)
                Impact(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (impacted || IsIgnored(collision.collider) || !IsTargetLayerAllowed(collision.gameObject.layer))
                return;

            Impact(collision.collider);
        }

        private void Impact(Collider hit)
        {
            impacted = true;
            Debug.Log($"[Spell] {name} hit '{(hit != null ? hit.name : "nothing")}'.", hit);
            SfxPlayer.Play(impactCue, transform.position);
            if (explosionRadius > 0f)
                Explode(transform.position);
            else
                FindTarget(hit)?.TakeDamage(damage);
            Destroy(gameObject);
        }

        /// <summary>
        /// Damages every target within the explosion radius once, falling off toward the edge. The player is skipped.
        /// Returns how many targets took damage.
        /// </summary>
        public int Explode(Vector3 centre)
        {
            SpawnExplosionEffect(centre);

            var hitTargets = new HashSet<IDamageable>();
            int damaged = 0;
            foreach (Collider other in Physics.OverlapSphere(centre, explosionRadius, ~0, QueryTriggerInteraction.Collide))
            {
                if (!IsTargetLayerAllowed(other.gameObject.layer))
                    continue;
                IDamageable target = FindTarget(other);
                if (target == null || !hitTargets.Add(target))
                    continue;

                float distance = Vector3.Distance(centre, other.bounds.ClosestPoint(centre));
                float amount = ExplosionDamageAt(distance, explosionRadius, explosionDamage, explosionEdgeDamage);
                if (target.TakeDamage(amount) > 0f)
                    damaged++;
            }

            return damaged;
        }

        /// <summary>Linear falloff from full damage at the centre to <paramref name="edgeFraction"/> at the radius.</summary>
        public static float ExplosionDamageAt(float distance, float radius, float fullDamage, float edgeFraction)
        {
            if (radius <= 0f)
                return fullDamage;
            if (distance > radius)
                return 0f;
            return fullDamage * Mathf.Lerp(1f, edgeFraction, Mathf.Clamp01(distance / radius));
        }

        /// <summary>The living target the collider belongs to, never the player.</summary>
        private static IDamageable FindTarget(Collider other)
        {
            foreach (MonoBehaviour component in other.GetComponentsInParent<MonoBehaviour>())
                if (component is IDamageable damageable && !(damageable is PlayerStats) && !damageable.IsDead)
                    return damageable;
            return null;
        }

        private bool IsIgnored(Collider other)
        {
            if (other == null)
                return true;
            if (PlayerStats.Instance != null && other.transform.IsChildOf(PlayerStats.Instance.transform))
                return true;
            foreach (Transform root in ignoredRoots)
                if (root != null && other.transform.IsChildOf(root))
                    return true;
            return false;
        }

        private bool IsTargetLayerAllowed(int layer)
        {
            return !filterTargetLayers || (targetLayers.value & (1 << layer)) != 0;
        }

        private void SpawnExplosionEffect(Vector3 centre)
        {
            if (explosionBurst != null)
                PotionBurstFactory.Spawn(centre, explosionColor, explosionBurst);

            var flash = new GameObject("FireballExplosionFlash");
            flash.transform.position = centre;
            var light = flash.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = explosionColor;
            light.range = explosionRadius * 2f;
            light.intensity = 8f;
            flash.AddComponent<FadingLight>();
        }

        /// <summary>Fades the explosion flash out and removes it.</summary>
        private sealed class FadingLight : MonoBehaviour
        {
            private const float Duration = 0.35f;
            private Light flash;
            private float start;
            private float elapsed;

            private void Awake()
            {
                flash = GetComponent<Light>();
                start = flash.intensity;
            }

            private void Update()
            {
                elapsed += Time.deltaTime;
                flash.intensity = Mathf.Lerp(start, 0f, elapsed / Duration);
                if (elapsed >= Duration)
                    Destroy(gameObject);
            }
        }
    }
}
