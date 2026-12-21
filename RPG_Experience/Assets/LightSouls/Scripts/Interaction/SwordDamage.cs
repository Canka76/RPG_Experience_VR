using System.Collections.Generic;
using LightSouls.Audio;
using LightSouls.Combat;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Interaction
{
    /// <summary>
    /// Applies one damage hit per target during each sufficiently fast sword swing. While the sword is held, a fast
    /// blade tip plays the swing whoosh; every landed hit plays the hit sound at the blade (see <see cref="SfxPlayer"/>).
    /// </summary>
    public sealed class SwordDamage : MonoBehaviour
    {
        private const float k_QuietestSwing = 0.6f;
        private const float k_LoudestSwingSpeedRatio = 2.5f;
        private const float k_GrabSettleSeconds = 0.2f;
        // A target already cut in this swing is cut again once the blade has been out of it this long and comes back:
        // fast back-and-forth slashes never slow down enough to end the swing, so the second, third... cut did nothing.
        // While the blade stays inside the body (one pass, many hit zones), it is one cut.
        private const float k_ReentryGapSeconds = 0.12f;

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

        [Header("Hit feel")]
        [Tooltip("Controller rumble when the blade lands a hit (0 turns it off).")]
        [SerializeField, Range(0f, 1f)] private float hitHapticAmplitude = 0.75f;
        [SerializeField, Min(0f)] private float hitHapticDuration = 0.09f;

        [SerializeField] private UnityEvent onHit = new UnityEvent();

        [Header("Sound")]
        [Tooltip("Blade tip speed (m/s) that starts a swing whoosh while the sword is held.")]
        [SerializeField, Min(0.01f)] private float swingSoundSpeed = 3.5f;
        [Tooltip("Fraction of the whoosh speed the blade must slow below before the next whoosh.")]
        [SerializeField, Range(0.1f, 1f)] private float swingSoundRearmRatio = 0.4f;
        [Tooltip("Shortest time between two whooshes.")]
        [SerializeField, Min(0f)] private float swingSoundCooldown = 0.3f;
        [SerializeField] private SfxCue swingCue = SfxCue.SwordSwing;
        [SerializeField] private SfxCue hitCue = SfxCue.SwordHit;

        private readonly Dictionary<LightSouls.Player.IDamageable, float> damagedTargets =
            new Dictionary<LightSouls.Player.IDamageable, float>();
        private SwingDetector swingSound;
        private Vector3 previousSamplePosition;
        private float pointSpeed;
        private float swingSoundBlockedUntil;
        private bool hasPreviousSample;
        private bool swingActive;
        private bool wasHeld;
        private XRGrabInteractable grab;

        private void Awake()
        {
            if (hitCollider == null)
                hitCollider = GetComponent<Collider>();
            if (swordBody == null)
                swordBody = GetComponentInParent<Rigidbody>();
            grab = GetComponentInParent<XRGrabInteractable>();
            swingSound = new SwingDetector(swingSoundSpeed, swingSoundSpeed * swingSoundRearmRatio, swingSoundCooldown);
        }

        private void OnEnable()
        {
            // Drawn from the holster or respawned: the blade jumped, which is not a swing.
            hasPreviousSample = false;
            pointSpeed = 0f;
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

            UpdateSwingSound();
        }

        private void UpdateSwingSound()
        {
            bool held = grab == null || grab.isSelected;
            if (held && !wasHeld)
                swingSoundBlockedUntil = Time.time + k_GrabSettleSeconds;   // the grab itself snaps the blade into the hand
            wasHeld = held;
            if (!held || Time.time < swingSoundBlockedUntil)
            {
                swingSound.Reset();
                return;
            }

            float tipSpeed = Mathf.Max(pointSpeed, GetSwingSpeed());
            if (!swingSound.Sample(tipSpeed, Time.time))
                return;

            float strength = Mathf.InverseLerp(swingSoundSpeed, swingSoundSpeed * k_LoudestSwingSpeedRatio, tipSpeed);
            SfxPlayer.Play(swingCue, GetBladeSamplePosition(), Mathf.Lerp(k_QuietestSwing, 1f, strength));
        }

        private void OnTriggerEnter(Collider other)
        {
            TryDamageTarget(other);
        }

        // The blade can enter a body slowly and only then speed up (or start the swing already inside it): the cut
        // still counts while it is inside.
        private void OnTriggerStay(Collider other)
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
                if (damageable == null || damageable is LightSouls.Player.PlayerStats || damageable.IsDead)
                    continue;
                // One cut per pass through the body (it has many hit zones); a new pass after the blade left it cuts again.
                bool stillInside = damagedTargets.TryGetValue(damageable, out float lastContact) &&
                    Time.fixedTime - lastContact <= k_ReentryGapSeconds;
                damagedTargets[damageable] = Time.fixedTime;
                if (stillInside)
                    return;
                if (damageable.TakeDamage(damage) > 0f)
                {
                    PulseHand();
                    onHit.Invoke();
                    Vector3 hitPoint = hitCollider != null ? hitCollider.ClosestPointOnBounds(other.bounds.center) : transform.position;
                    SfxPlayer.Play(hitCue, hitPoint);
                }
                return;
            }
        }

        /// <summary>A short rumble in the hand that holds the sword, so a landed hit is felt as well as seen.</summary>
        private void PulseHand()
        {
            if (hitHapticAmplitude <= 0f || grab == null)
                return;
            foreach (var interactor in grab.interactorsSelecting)
                if (interactor is XRBaseInputInteractor hand)
                    hand.SendHapticImpulse(hitHapticAmplitude, hitHapticDuration);
        }

        private Vector3 GetBladeSamplePosition()
        {
            if (bladeTip != null)
                return bladeTip.position;
            if (bladeBase != null)
                return bladeBase.position;
            return transform.position;
        }

        /// <summary>
        /// The faster of the blade tip and the body. The body's velocity is that of its centre near the grip: a wrist
        /// flick moves the tip fast while the grip hardly moves, and such cuts used to count as too slow.
        /// </summary>
        private float GetSwingSpeed()
        {
            float bodySpeed = swordBody != null && !swordBody.isKinematic ? swordBody.linearVelocity.magnitude : 0f;
            return Mathf.Max(bodySpeed, pointSpeed);
        }

        private bool IsTargetLayerAllowed(int layer)
        {
            return !filterTargetLayers || (targetLayers.value & (1 << layer)) != 0;
        }
    }
}
