using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Dialogue
{
    /// <summary>
    /// A talking NPC. A conversation starts or moves on when the player, within talk range:
    /// grabs the NPC with the ray (grip, wired to the interactable's Select Entered),
    /// presses the trigger while the ray points at it,
    /// or presses the trigger or grip while looking at it from close by (no aiming needed).
    /// In the editor, T does the same as the trigger.
    /// </summary>
    public sealed class NpcDialogue : MonoBehaviour
    {
        const float k_TalkRangeSquared = 3f * 3f;
        const float k_GazeRange = 3f;
        const float k_GazeAngle = 25f;
        static readonly string[] k_TalkControls = { "triggerPressed", "triggerButton", "gripPressed", "gripButton" };
        static int s_LastInteractFrame = -1;
        const double k_WordInterval = 0.14;

        [SerializeField] Transform m_Viewer;
        [SerializeField] GameObject m_Panel;
        [SerializeField] TMP_Text m_Body;
        [SerializeField] AudioSource m_WordAudio;
        [SerializeField, TextArea] string[] m_Lines = Array.Empty<string>();
        [SerializeField] UnityEvent m_Completed = new UnityEvent();

        int m_LineIndex = -1;
        int m_VisibleWords;
        int m_WordCount;
        double m_NextReveal;
        XRSimpleInteractable m_Interactable;
        Camera m_Camera;
        int m_LastStepFrame = -1;

        bool InRange => m_Viewer != null &&
            (m_Viewer.position - transform.position).sqrMagnitude <= k_TalkRangeSquared;

        public UnityEvent Completed => m_Completed;

        public void SetLines(string[] lines)
        {
            Close();
            m_Lines = lines ?? Array.Empty<string>();
        }

        void Awake()
        {
            m_Interactable = GetComponentInParent<XRSimpleInteractable>();
            if (m_Interactable == null)
                m_Interactable = GetComponentInChildren<XRSimpleInteractable>(true);
            if (m_Viewer == null && Camera.main != null)
                m_Viewer = Camera.main.transform;
        }

        public void Interact()
        {
            if (!isActiveAndEnabled)
                return;
            if (!InRange)
            {
                Debug.Log(m_Viewer == null
                    ? $"[Dialogue] {name}: no viewer (player camera) assigned, so it cannot talk."
                    : $"[Dialogue] {name}: too far to talk ({Vector3.Distance(m_Viewer.position, transform.position):0.0} m, max 3 m).", this);
                return;
            }
            m_LastStepFrame = Time.frameCount;

            if (m_LineIndex < 0)
            {
                if (m_Lines.Length == 0)
                    return;

                m_Panel.SetActive(true);
                StartLine(0);
            }
            else if (m_VisibleWords < m_WordCount)
            {
                m_VisibleWords = m_WordCount;
                m_Body.maxVisibleCharacters = int.MaxValue;
            }
            else if (m_LineIndex + 1 < m_Lines.Length)
            {
                StartLine(m_LineIndex + 1);
            }
            else
            {
                Close();
                m_Completed.Invoke();
            }
        }

        void Update()
        {
            // One trigger press moves one conversation one step, even with several NPCs in view.
            // The grip on a pointed-at NPC already stepped it this frame (its Select Entered runs before this Update).
            if (s_LastInteractFrame != Time.frameCount && m_LastStepFrame != Time.frameCount
                && TalkPressed() && (IsPointedAt() || IsLookedAt()))
            {
                s_LastInteractFrame = Time.frameCount;
                Interact();
            }

            if (m_LineIndex < 0)
                return;

            if (!InRange)
            {
                Close();
                return;
            }

            if (m_VisibleWords < m_WordCount)
            {
                var now = Time.unscaledTimeAsDouble;
                if (now >= m_NextReveal)
                    RevealWord(now);
            }
        }

        void OnDisable() => Close();

        bool IsPointedAt() => m_Interactable != null && m_Interactable.isHovered;

        /// <summary>Close by and the head turned straight at the NPC.</summary>
        bool IsLookedAt()
        {
            if (m_Camera == null || !m_Camera.isActiveAndEnabled)
                m_Camera = Camera.main;
            if (m_Camera == null)
                return false;
            var head = m_Camera.transform;
            var toNpc = transform.position - head.position;
            if (toNpc.sqrMagnitude > k_GazeRange * k_GazeRange)
                return false;
            return Vector3.Angle(head.forward, toNpc) <= k_GazeAngle;
        }

        static bool TalkPressed()
        {
            if (Pressed(XRController.rightHand) || Pressed(XRController.leftHand))
                return true;
#if UNITY_EDITOR
            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
                return true;
#endif
            return false;
        }

        static bool Pressed(UnityEngine.InputSystem.InputDevice hand)
        {
            if (hand == null)
                return false;
            foreach (var control in k_TalkControls)
                if (hand.TryGetChildControl<ButtonControl>(control) is ButtonControl button && button.wasPressedThisFrame)
                    return true;
            return false;
        }

        void StartLine(int index)
        {
            m_LineIndex = index;
            var line = m_Lines[index];
            m_Body.text = line;
            m_Body.maxVisibleCharacters = 0;
            m_Body.ForceMeshUpdate();
            m_WordCount = string.IsNullOrWhiteSpace(line) ? 0 : m_Body.textInfo.wordCount;
            m_VisibleWords = 0;

            if (m_WordCount > 0)
                RevealWord(Time.unscaledTimeAsDouble);
        }

        void RevealWord(double now)
        {
            // Include punctuation after this word, up to (but not including) the next word.
            ++m_VisibleWords;
            m_Body.maxVisibleCharacters = m_VisibleWords < m_WordCount
                ? m_Body.textInfo.wordInfo[m_VisibleWords].firstCharacterIndex
                : int.MaxValue;
            m_WordAudio.Play();

            // Schedule from this reveal, not from the old deadline: no catch-up after a hitch.
            m_NextReveal = now + k_WordInterval;
        }

        void Close()
        {
            if (m_LineIndex < 0)
                return;

            m_LineIndex = -1;
            m_WordAudio.Stop();
            m_Panel.SetActive(false);
        }
    }
}
