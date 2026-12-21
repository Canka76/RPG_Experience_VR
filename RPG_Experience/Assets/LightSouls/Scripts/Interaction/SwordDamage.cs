using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Interaction
{
    /// <summary>Applies one damage hit per target during each sufficiently fast sword swing.</summary>
    public sealed class SwordDamage : MonoBehaviour
    {
        [Header("Blade references")]
        [Tooltip("Collider used for the blade hit. A child collider can be assigned when the model is replaced.")]
        [SerializeField] private Collider hitCollider;
        [Tooltip("Optional blade base reference, used as a movement fallback when no tip is assigned.")]
        [SerializeField] private Transform bladeBase;
        [Tooltip("Optional blade tip reference, used to measure kinematic/placeholder swing speed.")]
        [SerializeField] private Transform bladeTip;
        [SerializeField] private Rigidbody swordBody;

        [Header("Damage tuning")]
        [SerializeField, Min(0.01f)] private float minimumSwingSpeed = 1.5f;
        [Tooltip("Fraction of the minimum speed below which the current swing is considered finished.")]
        [SerializeField, Range(0.1f, 1f)] private float swingResetSpeedRatio = 0.5f;
        [SerializeField, Min(0f)] private float damage = 10f;
        [Tooltip("Optional layer filter for valid damageable targets.")]
        [SerializeField] private bool filterTargetLayers;
        [SerializeField] private LayerMask targetLayers = ~0;

        [SerializeField] private UnityEvent onHit = new UnityEvent();

        private readonly HashSet<LightSouls.Player.IDamageable> damagedTargets =
            new HashSet<LightSouls.Player.IDamageable>();
        private Vector3 previousSamplePosition;
        private float pointSpeed;
        private bool hasPreviousSample;
        private bool swingActive;

        private void Awake()
        {
            if (hitCollider == null)
                hitCollider = GetComponent<Collider>();
            if (swordBody == null)
                swordBody = GetComponentInParent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            Vector3 samplePosition = GetBladeSamplePosition();
            if (hasPreviousSample && Time.fixedDeltaTime > Mathf.Epsilon)
                pointSpeed = Vector3.Distance(samplePosition, previousSamplePosition) / Time.fixedDeltaTime;

            previousSamplePosition = samplePosition;
            hasPreviousSample = true;

            if (swingActive && GetSwingSpeed() < minimumSwingSpeed * swingResetSpeedRatio)
            {
                swingActive = false;
                damagedTargets.Clear();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TryDamageTarget(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            TryDamageTarget(collision.collider);
        }

        private void TryDamageTarget(Collider other)
        {
            // Trigger and collision messages reach disabled behaviours too: a disabled sword (sheathed) never hits.
            if (!isActiveAndEnabled || other == null || !IsTargetLayerAllowed(other.gameObject.layer))
                return;

            float swingSpeed = GetSwingSpeed();
            if (swingSpeed < minimumSwingSpeed)
                return;

            if (!swingActive)
            {
                swingActive = true;
                damagedTargets.Clear();
            }

            foreach (MonoBehaviour component in other.GetComponentsInParent<MonoBehaviour>())
            {
                LightSouls.Player.IDamageable damageable = component as LightSouls.Player.IDamageable;
                // The wielder's own rig (PlayerStats) is never a target, e.g. when a swing grazes the body.
                if (damageable == null || damageable is LightSouls.Player.PlayerStats
                    || damageable.IsDead || damagedTargets.Contains(damageable))
                    continue;

                damagedTargets.Add(damageable);
                if (damageable.TakeDamage(damage) > 0f)
                    onHit.Invoke();
                return;
            }
        }

        private Vector3 GetBladeSamplePosition()
        {
            if (bladeTip != null)
                return bladeTip.position;
            if (bladeBase != null)
                return bladeBase.position;
            return transform.position;
        }

        private float GetSwingSpeed()
        {
            if (swordBody != null && !swordBody.isKinematic)
                return swordBody.linearVelocity.magnitude;
            return pointSpeed;
        }

        private bool IsTargetLayerAllowed(int layer)
        {
            return !filterTargetLayers || (targetLayers.value & (1 << layer)) != 0;
        }
    }
}
