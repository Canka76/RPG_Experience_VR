using System;
using LightSouls.Quest;
using TMPro;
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
        TextMeshPro m_LockedHint;

        const float k_HintRange = 1.6f;
        const string k_LockedText = "Önce Usta ile konuş";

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
            // Grabbed with the ray (from the rack too), it flies into the hand instead of hanging at the ray's end.
            m_Grab.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;
            GrabWithWholeBody();
            ApplyLock();
        }

        // The grab used to answer only to the small handle capsule: a hand or ray on the blade or the guard did
        // nothing. Every collider of the gear (the blade's damage trigger included) now counts as a grab spot.
        void GrabWithWholeBody()
        {
            bool changed = false;
            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                if (m_Grab.colliders.Contains(col))
                    continue;
                m_Grab.colliders.Add(col);
                changed = true;
            }
            if (changed && m_Grab.enabled && m_Grab.isActiveAndEnabled)
            {
                // Already registered with the old list: register again so the manager knows the new colliders.
                m_Grab.enabled = false;
                m_Grab.enabled = true;
            }
        }

        void Update()
        {
            bool locked = !IsCarried && !m_Grab.enabled && !m_Grab.isSelected;
            var cam = Camera.main;
            bool show = locked && cam != null && (cam.transform.position - transform.position).sqrMagnitude < k_HintRange * k_HintRange;
            if (show && m_LockedHint == null)
                m_LockedHint = MakeHint();
            if (m_LockedHint == null)
                return;
            m_LockedHint.gameObject.SetActive(show);
            if (!show)
                return;
            var t = m_LockedHint.transform;
            t.position = transform.position + Vector3.up * 0.35f;
            t.rotation = Quaternion.LookRotation(t.position - cam.transform.position, Vector3.up);
        }

        TextMeshPro MakeHint()
        {
            var text = new GameObject(name + " Locked Hint").AddComponent<TextMeshPro>();
            text.text = k_LockedText;
            text.fontSize = 0.6f;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(1.2f, 0.3f);
            text.color = new Color(1f, 0.9f, 0.6f);
            text.outlineWidth = 0.2f;
            text.outlineColor = Color.black;
            return text;
        }

        void OnDestroy()
        {
            if (m_LockedHint != null)
                Destroy(m_LockedHint.gameObject);
        }

        void OnEnable()
        {
            ApplyLock();
            m_Grab.selectEntered.AddListener(OnSelected);
        }

        void OnDisable()
        {
            m_Grab.selectEntered.RemoveListener(OnSelected);
            if (m_LockedHint != null)
                m_LockedHint.gameObject.SetActive(false);
        }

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

        void OnSelected(SelectEnterEventArgs args)
        {
            // Press grip to take, press again to let go (not hold-to-carry).
            ToggleGrip.Engage(args.interactorObject as UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor);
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
