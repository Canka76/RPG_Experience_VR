using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Workshop → Dungeon door. When the player's body (a non-trigger collider under the XR Origin) or headset
    /// enters this object's trigger collider (and, if required, the door was opened with <see cref="Open"/>), it hands the scene change to
    /// <see cref="SceneTransitioner"/>. Fires only once; the fade, load, stat carry-over and spawn are not its job.
    /// </summary>
    [DisallowMultipleComponent]
    public class SceneTransitionDoor : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField, Tooltip("Scene to load (name or path). Must be enabled in File > Build Profiles > Scene List.")]
        string m_TargetScene = "Dungeon";

        [SerializeField, Tooltip("Id of the SpawnPoint to arrive at in the target scene. Empty = the scene's default spawn point.")]
        string m_SpawnPointId = string.Empty;

        [Header("Behaviour")]
        [SerializeField, Tooltip("When on, entering the trigger does nothing until Open() is called (e.g. wired from a handle or lever). " +
                                 "When off, walking in opens the door and starts the transition.")]
        bool m_RequireOpen;

        [SerializeField, Tooltip("Ignore trigger colliders of the rig (hand/interactor volumes), so only the body (CharacterController) counts.")]
        bool m_IgnoreTriggerColliders = true;

        [SerializeField, Tooltip("Also count the player as inside when the headset (XR Origin camera) is in the trigger volume. " +
                                 "Covers room-scale walking that does not move the CharacterController.")]
        bool m_DetectHeadset = true;

        [SerializeField]
        FadeSettings m_Fade = new FadeSettings();

        [Header("Events")]
        [SerializeField, Tooltip("Raised once when the door opens (drive the door animation / sound from here).")]
        UnityEvent m_Opened = new UnityEvent();

        [SerializeField, Tooltip("Raised when the scene change actually starts.")]
        UnityEvent m_TransitionStarted = new UnityEvent();

        const float k_InsideTolerance = 0.0001f;

        readonly HashSet<Collider> m_PlayerCollidersInside = new HashSet<Collider>();
        Collider m_Volume;
        Transform m_Headset;
        bool m_HeadsetInside;
        bool m_HasTriggered;

        public bool IsOpen { get; private set; }

        public string TargetScene => m_TargetScene;
        public string SpawnPointId => m_SpawnPointId;

        public UnityEvent Opened => m_Opened;

        public UnityEvent TransitionStarted => m_TransitionStarted;

        void Awake()
        {
            foreach (var candidate in GetComponents<Collider>())
            {
                if (candidate.isTrigger)
                {
                    m_Volume = candidate;
                    break;
                }
            }

            if (m_Volume == null)
                Debug.LogError($"[SceneTransitionDoor] '{name}' needs a trigger collider on the same GameObject.", this);
        }

        void Start()
        {
            // Early, clear feedback for level designers; the door still works once the scene is added.
            if (!SceneTransitioner.CanLoad(m_TargetScene))
                Debug.LogWarning($"[SceneTransitionDoor] Target scene '{m_TargetScene}' is not in the build scene list yet.", this);

            var origin = FindAnyObjectByType<XROrigin>();
            if (origin != null && origin.Camera != null)
                m_Headset = origin.Camera.transform;
        }

        void Update()
        {
            if (!m_DetectHeadset || m_HasTriggered || m_Volume == null || m_Headset == null)
                return;

            var headPosition = m_Headset.position;
            var inside = (m_Volume.ClosestPoint(headPosition) - headPosition).sqrMagnitude < k_InsideTolerance;
            if (inside == m_HeadsetInside)
                return;

            m_HeadsetInside = inside;
            if (inside)
                TryStartTransition();
        }

        void OnTriggerEnter(Collider other)
        {
            if (!IsPlayerBody(other))
                return;

            m_PlayerCollidersInside.Add(other);
            TryStartTransition();
        }

        void OnTriggerExit(Collider other) => m_PlayerCollidersInside.Remove(other);

        void OnDisable()
        {
            m_PlayerCollidersInside.Clear();
            m_HeadsetInside = false;
        }

        /// <summary>Opens the door (raises <see cref="Opened"/> once). Starts the transition right away if the player already stands inside.</summary>
        public void Open()
        {
            MarkOpen();
            TryStartTransition();
        }

        void MarkOpen()
        {
            if (IsOpen)
                return;

            IsOpen = true;
            m_Opened.Invoke();
        }

        void TryStartTransition()
        {
            var playerInside = m_HeadsetInside || m_PlayerCollidersInside.Count > 0;
            if (m_HasTriggered || !enabled || !playerInside)
                return;

            if (m_RequireOpen && !IsOpen)
                return;

            if (!SceneTransitioner.TryStart(m_TargetScene, m_SpawnPointId, m_Fade, this))
                return; // Logged by the transitioner; re-entering the trigger tries again.

            m_HasTriggered = true;
            MarkOpen();
            m_TransitionStarted.Invoke();
        }

        bool IsPlayerBody(Collider other)
        {
            if (m_IgnoreTriggerColliders && other.isTrigger)
                return false;

            return other.GetComponentInParent<XROrigin>() != null;
        }
    }
}
