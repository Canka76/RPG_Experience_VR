using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.Locomotion
{
    /// <summary>
    /// Keeps the player's head out of walls, houses and characters. The thumbstick already collides through the rig's
    /// CharacterController, but moving the head itself (walking in the room, or WASD in the XR Simulator) does not.
    /// Every frame this pushes the XR Origin back horizontally until a small sphere around the camera no longer overlaps
    /// solid scene colliders. Loose physics props (anything with a Rigidbody) and triggers are ignored.
    /// Added to every scene's XR Origin automatically.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeadCollisionBlocker : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] float m_HeadRadius = 0.25f;
        [SerializeField, Range(1, 8)] int m_Iterations = 4;

        readonly Collider[] m_Hits = new Collider[16];
        XROrigin m_Origin;
        SphereCollider m_Probe;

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
            m_Probe = probe.AddComponent<SphereCollider>();
            m_Probe.isTrigger = true;
            m_Probe.radius = m_HeadRadius;
        }

        void LateUpdate()
        {
            if (m_Origin == null || m_Origin.Camera == null)
                return;

            var head = m_Origin.Camera.transform.position;
            var push = Vector3.zero;
            for (var i = 0; i < m_Iterations; i++)
            {
                var center = head + push;
                m_Probe.transform.position = center;
                var count = Physics.OverlapSphereNonAlloc(center, m_HeadRadius, m_Hits, ~0, QueryTriggerInteraction.Ignore);
                var moved = false;
                for (var h = 0; h < count; h++)
                {
                    var other = m_Hits[h];
                    if (other == m_Probe || other.attachedRigidbody != null || other.transform.IsChildOf(transform) || other is CharacterController)
                        continue;
                    if (!Physics.ComputePenetration(m_Probe, center, Quaternion.identity,
                            other, other.transform.position, other.transform.rotation, out var direction, out var distance))
                        continue;
                    direction.y = 0f;
                    if (direction.sqrMagnitude < 1e-6f)
                        continue;
                    push += direction.normalized * distance;
                    center = head + push;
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
