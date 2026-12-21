using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.Locomotion
{
    /// <summary>
    /// Keeps the player's head out of walls, houses and characters. The thumbstick already collides through the rig's
    /// CharacterController, but moving the head itself (walking in the room, or WASD in the XR Simulator) does not.
    /// Every frame this pushes the XR Origin back horizontally until a capsule from the camera down to knee height no longer
    /// overlaps solid scene colliders (so tables block too, not only head-high walls). Floors, ceilings and table tops
    /// right above or below never push: only sideways overlaps do. Loose physics props (anything with a Rigidbody) and
    /// triggers are ignored.
    /// Added to every scene's XR Origin automatically.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeadCollisionBlocker : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] float m_HeadRadius = 0.25f;
        [SerializeField, Range(1, 8)] int m_Iterations = 4;
        [SerializeField, Min(0f), Tooltip("Height above the rig's floor where the body probe stops (keeps it off the floor).")]
        float m_KneeHeight = 0.45f;

        readonly Collider[] m_Hits = new Collider[16];
        XROrigin m_Origin;
        CapsuleCollider m_Probe;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AttachToScene();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToScene();

        static void AttachToScene()
        {
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
            {
                if (origin.GetComponent<HeadCollisionBlocker>() == null)
                    origin.gameObject.AddComponent<HeadCollisionBlocker>();
            }
        }

        void Awake()
        {
            m_Origin = GetComponent<XROrigin>();
            var probe = new GameObject("Head Collision Probe");
            probe.transform.SetParent(transform, false);
            probe.layer = 2; // Ignore Raycast: XR ray interactors and teleport rays never see it
            m_Probe = probe.AddComponent<CapsuleCollider>();
            m_Probe.isTrigger = true;
            m_Probe.radius = m_HeadRadius;
            m_Probe.direction = 1;
        }

        void LateUpdate()
        {
            if (m_Origin == null || m_Origin.Camera == null)
                return;

            var head = m_Origin.Camera.transform.position;
            // Capsule from the head down to knee height (just a sphere when the head is lower than that).
            var length = Mathf.Max(0f, head.y - (transform.position.y + m_KneeHeight + m_HeadRadius));
            m_Probe.height = length + 2f * m_HeadRadius;
            m_Probe.center = Vector3.zero;
            var toCenter = Vector3.down * (length * 0.5f);
            var push = Vector3.zero;
            for (var i = 0; i < m_Iterations; i++)
            {
                var center = head + push + toCenter;
                m_Probe.transform.SetPositionAndRotation(center, Quaternion.identity);
                var count = Physics.OverlapCapsuleNonAlloc(head + push, head + push + 2f * toCenter, m_HeadRadius, m_Hits, ~0, QueryTriggerInteraction.Ignore);
                var moved = false;
                for (var h = 0; h < count; h++)
                {
                    var other = m_Hits[h];
                    if (other == m_Probe || other.attachedRigidbody != null || other.transform.IsChildOf(transform) || other is CharacterController)
                        continue;
                    if (!Physics.ComputePenetration(m_Probe, center, Quaternion.identity,
                            other, other.transform.position, other.transform.rotation, out var direction, out var distance))
                        continue;
                    // Mostly vertical = a floor or table top under the head (or a ceiling over it): never shove sideways for
                    // that, or the tiny horizontal rest gets blown up and throws the player through a wall.
                    var horizontal = new Vector3(direction.x, 0f, direction.z);
                    if (horizontal.magnitude < 0.5f)
                        continue;
                    push += horizontal.normalized * (distance * horizontal.magnitude);
                    center = head + push + toCenter;
                    moved = true;
                }
                if (!moved)
                    break;
            }

            if (push.sqrMagnitude > 0f)
            {
                transform.position += push;
                Physics.SyncTransforms();
            }
        }
    }
}
