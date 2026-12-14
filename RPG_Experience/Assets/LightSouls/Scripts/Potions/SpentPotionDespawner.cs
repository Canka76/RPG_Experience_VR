using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.2 – Removes a bottle after it was drunk: forces it out of the hand, makes it ungrabbable,
    /// hides it and destroys it after a short delay. Runs in LateUpdate of the consume frame so that
    /// listeners of <see cref="PotionBottle.Consumed"/> (FX, haptics) act before the release.
    /// </summary>
    [RequireComponent(typeof(PotionBottle), typeof(XRBaseInteractable))]
    public class SpentPotionDespawner : MonoBehaviour
    {
        [SerializeField, Min(0.1f), Tooltip("Seconds between drinking and destroying the hidden, empty bottle. Must outlive one frame so PotionConsumeFeedback can still send its haptic pulse.")]
        float m_DestroyDelay = 0.5f;

        PotionBottle m_Bottle;
        XRBaseInteractable m_Interactable;
        bool m_DespawnPending;

        void Awake()
        {
            m_Bottle = GetComponent<PotionBottle>();
            m_Interactable = GetComponent<XRBaseInteractable>();
        }

        void OnEnable() => m_Bottle.Consumed.AddListener(OnConsumed);

        void OnDisable() => m_Bottle.Consumed.RemoveListener(OnConsumed);

        void OnConsumed(PotionBottle bottle) => m_DespawnPending = true;

        void LateUpdate()
        {
            if (!m_DespawnPending)
                return;

            m_DespawnPending = false;
            Despawn();
        }

        void Despawn()
        {
            ReleaseFromAllInteractors();
            m_Interactable.enabled = false;
            HideAndFreeze();
            Destroy(gameObject, m_DestroyDelay);
        }

        void ReleaseFromAllInteractors()
        {
            var manager = m_Interactable.interactionManager;
            if (manager == null)
                return;

            // Live list: SelectExit removes entries, so walk it backwards.
            IXRSelectInteractable selectable = m_Interactable;
            var interactors = m_Interactable.interactorsSelecting;
            for (var i = interactors.Count - 1; i >= 0; i--)
                manager.SelectExit(interactors[i], selectable);
        }

        void HideAndFreeze()
        {
            foreach (var bottleRenderer in GetComponentsInChildren<Renderer>())
                bottleRenderer.enabled = false;

            foreach (var bottleCollider in GetComponentsInChildren<Collider>())
                bottleCollider.enabled = false;

            if (TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }
    }
}
