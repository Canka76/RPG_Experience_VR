using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Quest
{
    /// <summary>
    /// K1.5 – Interaction side of the quest scroll: grabbing it opens the <see cref="QuestScrollView"/>,
    /// releasing it (with no other hand still holding it) rolls it up again.
    /// Raises <see cref="FirstRead"/> the first time it is opened, as the hook for the quest system.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public class QuestScroll : MonoBehaviour
    {
        [SerializeField, Tooltip("View to open/close. Found in children when empty.")]
        QuestScrollView m_View;

        [SerializeField, Tooltip("Raised once, the first time the player grabs (opens) the scroll.")]
        UnityEvent m_FirstRead = new UnityEvent();

        [SerializeField, Tooltip("Lie still where it was placed (no physics) and glide back there after being let go, " +
                                 "so it never tips over or sinks into the table.")]
        bool m_ReturnToRest = true;

        [SerializeField, Min(0f)] float m_ReturnDelay = 0.4f;
        [SerializeField, Min(0.01f)] float m_ReturnSeconds = 0.35f;

        XRGrabInteractable m_Interactable;
        Rigidbody m_Body;
        Vector3 m_RestPosition;
        Quaternion m_RestRotation;
        Coroutine m_Return;

        /// <summary>True once the scroll has been opened at least once.</summary>
        public bool HasBeenRead { get; private set; }

        public QuestDefinition Quest => m_View != null ? m_View.Quest : null;

        public UnityEvent FirstRead => m_FirstRead;

        void Awake()
        {
            m_Interactable = GetComponent<XRGrabInteractable>();
            m_Body = GetComponent<Rigidbody>();
            m_RestPosition = transform.position;
            m_RestRotation = transform.rotation;
            if (m_ReturnToRest && m_Body != null)
            {
                // Kinematic before the first grab: the grab restores this state on release, so it never falls.
                m_Body.isKinematic = true;
                m_Body.useGravity = false;
            }

            if (m_View == null)
                m_View = GetComponentInChildren<QuestScrollView>();

            if (m_View == null)
                Debug.LogError($"[QuestScroll] No {nameof(QuestScrollView)} assigned or found under '{name}'.", this);
        }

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

        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (m_Return != null)
            {
                StopCoroutine(m_Return);
                m_Return = null;
            }
            if (m_View == null)
                return;

            m_View.Open();

            if (HasBeenRead)
                return;

            HasBeenRead = true;
            m_FirstRead.Invoke();
        }

        void OnReleased(SelectExitEventArgs args)
        {
            // isSelected is already updated when selectExited fires: if another hand still holds it, stay open.
            if (m_View != null && !m_Interactable.isSelected)
                m_View.Close();
            if (m_ReturnToRest && !m_Interactable.isSelected && isActiveAndEnabled)
                m_Return = StartCoroutine(ReturnToRest());
        }

        IEnumerator ReturnToRest()
        {
            yield return new WaitForSeconds(m_ReturnDelay);
            if (m_Body != null)
            {
                m_Body.isKinematic = true;
                m_Body.useGravity = false;
            }
            var startPosition = transform.position;
            var startRotation = transform.rotation;
            for (var t = 0f; t < 1f; t += Time.deltaTime / m_ReturnSeconds)
            {
                var k = Mathf.SmoothStep(0f, 1f, t);
                transform.SetPositionAndRotation(Vector3.Lerp(startPosition, m_RestPosition, k), Quaternion.Slerp(startRotation, m_RestRotation, k));
                yield return null;
            }
            transform.SetPositionAndRotation(m_RestPosition, m_RestRotation);
            m_Return = null;
        }
    }
}
