using System;
using LightSouls.Quest;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Interaction
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
    public sealed class QuestGearPickup : MonoBehaviour
    {
        [SerializeField] string m_Id;

        XRGrabInteractable m_Grab;
        Rigidbody m_Body;
        bool m_DefaultKinematic;

        public string Id => m_Id;
        public event Action Acquired;

        /// <summary>The player's own copy, handed out by <see cref="PlayerInventory"/> (not the one on the rack).</summary>
        public bool IsCarried { get; private set; }

        public XRGrabInteractable Grab => m_Grab;

        /// <summary>Called by <see cref="PlayerInventory"/> right after it spawns the player's copy, before Start.</summary>
        public void MarkCarried() => IsCarried = true;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Body = GetComponent<Rigidbody>();
            m_DefaultKinematic = m_Body.isKinematic;
            ApplyLock();
        }

        void OnEnable()
        {
            ApplyLock();
            m_Grab.selectEntered.AddListener(OnSelected);
        }

        void OnDisable() => m_Grab.selectEntered.RemoveListener(OnSelected);

        void Start()
        {
            // Back at the rack after taking it: the player already carries this one, so the rack's copy goes away.
            if (!IsCarried && WolfQuestRun.HasGear(m_Id))
                Destroy(gameObject);
        }

        public void Unlock()
        {
            WolfQuestRun.UnlockGear(m_Id);
            if (m_Grab != null)
                ApplyLock();
        }

        void OnSelected(SelectEnterEventArgs _)
        {
            QuestGearPickupEvents.RaiseGrabbed(this);
            if (WolfQuestRun.TryAcquireGear(m_Id))
                Acquired?.Invoke();
        }

        void ApplyLock()
        {
            bool unlocked = WolfQuestRun.IsGearUnlocked(m_Id);
            m_Body.isKinematic = !unlocked || m_DefaultKinematic;
            m_Grab.enabled = unlocked;
        }
    }
}
