using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Interaction
{
    /// <summary>
    /// K1.2 – Short controller vibration when an object is grabbed or released,
    /// so the player feels the Grip press "connect".
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRBaseInteractable))]
    public class GrabHaptics : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("Haptic strength when grabbing this object (0 = off).")]
        float m_GrabAmplitude = 0.4f;

        [SerializeField, Min(0f), Tooltip("Haptic duration in seconds on grab.")]
        float m_GrabDuration = 0.08f;

        [SerializeField, Range(0f, 1f), Tooltip("Haptic strength when releasing this object (0 = off).")]
        float m_ReleaseAmplitude = 0.15f;

        [SerializeField, Min(0f), Tooltip("Haptic duration in seconds on release.")]
        float m_ReleaseDuration = 0.04f;

        [SerializeField, Range(0f, 1f), Tooltip("Haptic strength when a held object lands a hit.")]
        float m_ImpactAmplitude = 0.65f;

        [SerializeField, Min(0f), Tooltip("Haptic duration in seconds on impact.")]
        float m_ImpactDuration = 0.1f;

        XRBaseInteractable m_Interactable;

        void Awake() => m_Interactable = GetComponent<XRBaseInteractable>();

        void OnEnable()
        {
            if (m_Interactable == null)
                return;

            m_Interactable.selectEntered.AddListener(OnGrabbed);
            m_Interactable.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            if (m_Interactable == null)
                return;

            m_Interactable.selectEntered.RemoveListener(OnGrabbed);
            m_Interactable.selectExited.RemoveListener(OnReleased);
        }

        void OnGrabbed(SelectEnterEventArgs args) => Pulse(args.interactorObject, m_GrabAmplitude, m_GrabDuration);

        void OnReleased(SelectExitEventArgs args)
        {
            if (args.isCanceled)
                return;

            Pulse(args.interactorObject, m_ReleaseAmplitude, m_ReleaseDuration);
        }

        public void PulseImpact()
        {
            foreach (var interactor in m_Interactable.interactorsSelecting)
                Pulse(interactor, m_ImpactAmplitude, m_ImpactDuration);
        }

        static void Pulse(IXRInteractor interactor, float amplitude, float duration)
        {
            if (amplitude > 0f && duration > 0f && interactor is XRBaseInputInteractor inputInteractor)
                inputInteractor.SendHapticImpulse(amplitude, duration);
        }
    }
}
