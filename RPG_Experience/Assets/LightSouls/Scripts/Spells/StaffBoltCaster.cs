using System;
using LightSouls.Audio;
using LightSouls.Player;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Spells
{
    /// <summary>
    /// The staff's basic attack (what a sword swing is for the sword): a tap of the trigger while the staff is held
    /// fires a light bolt from the staff tip along the direction the staff points. Drawing with the trigger held is
    /// left to the rune recognizer (<see cref="SpellGestureInput.Tapped"/> vs. GestureCompleted).
    /// </summary>
    public sealed class StaffBoltCaster : MonoBehaviour
    {
        [Tooltip("Gesture input whose Tapped event fires the bolt.")]
        [SerializeField] private SpellGestureInput gestureInput;
        [Tooltip("Bolt prefab (a FireballProjectile without explosion).")]
        [SerializeField] private FireballProjectile projectilePrefab;
        [Tooltip("Spawn position; its forward (the staff's long axis) is the flight direction.")]
        [SerializeField] private Transform spawnPoint;
        [Tooltip("Seconds between two bolts.")]
        [SerializeField, Min(0f)] private float cooldown = 0.3f;
        [Tooltip("Mana per bolt. 0 = free basic attack.")]
        [SerializeField, Min(0f)] private float manaCost;
        [Tooltip("Controller rumble when a bolt is fired (0 turns it off).")]
        [SerializeField, Range(0f, 1f)] private float fireHapticAmplitude = 0.35f;
        [SerializeField, Min(0f)] private float fireHapticDuration = 0.05f;
        [Tooltip("Sound at the staff tip for every bolt (None = silent).")]
        [SerializeField] private SfxCue castCue = SfxCue.FireballCast;

        private XRGrabInteractable grab;
        private float nextShotTime;

        /// <summary>Raised with the bolt every time one is fired.</summary>
        public event Action<FireballProjectile> BoltFired;

        private void Awake()
        {
            if (gestureInput == null)
                gestureInput = GetComponent<SpellGestureInput>();
            grab = GetComponentInParent<XRGrabInteractable>();
        }

        private void OnEnable()
        {
            if (gestureInput != null)
                gestureInput.Tapped += HandleTapped;
        }

        private void OnDisable()
        {
            if (gestureInput != null)
                gestureInput.Tapped -= HandleTapped;
        }

        /// <summary>Fires one bolt if off cooldown (and the mana is there). Returns the bolt, or null.</summary>
        public FireballProjectile Fire()
        {
            if (projectilePrefab == null || spawnPoint == null)
            {
                Debug.LogWarning("[Staff] No bolt: the bolt prefab or the staff tip is not set.", this);
                return null;
            }
            if (Time.time < nextShotTime)
                return null;

            Vector3 direction = spawnPoint.forward;
            if (direction.sqrMagnitude <= Mathf.Epsilon)
                return null;
            if (manaCost > 0f && (PlayerStats.Instance == null || !PlayerStats.Instance.TrySpendMana(manaCost)))
            {
                Debug.Log("[Staff] No bolt: not enough mana.", this);
                return null;
            }

            nextShotTime = Time.time + cooldown;
            FireballProjectile bolt = Instantiate(projectilePrefab, spawnPoint.position, Quaternion.LookRotation(direction));
            bolt.IgnoreCollisionsWith(grab != null ? grab.transform : transform);   // never hit the own staff
            bolt.Launch(direction);
            PulseHand();
            SfxPlayer.Play(castCue, spawnPoint.position);
            Debug.Log($"[Staff] Bolt fired from {spawnPoint.position} toward {direction}.", this);
            BoltFired?.Invoke(bolt);
            return bolt;
        }

        private void HandleTapped() => Fire();

        private void PulseHand()
        {
            if (fireHapticAmplitude <= 0f || grab == null)
                return;
            foreach (var interactor in grab.interactorsSelecting)
                if (interactor is XRBaseInputInteractor hand)
                    hand.SendHapticImpulse(fireHapticAmplitude, fireHapticDuration);
        }
    }
}
