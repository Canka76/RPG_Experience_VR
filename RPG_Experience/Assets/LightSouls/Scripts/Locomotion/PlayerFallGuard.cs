using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.Locomotion
{
    /// <summary>
    /// Safety net under every level: remembers the last spot where the player stood on solid ground and puts the
    /// XR Origin back there if it ever drops well below it (fell through a gap, got pushed out of the level).
    /// Added to every scene's XR Origin automatically, like <see cref="HeadCollisionBlocker"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFallGuard : MonoBehaviour
    {
        [SerializeField, Min(0.5f), Tooltip("How far below the last safe spot counts as falling out of the level.")]
        float m_FallDistance = 3f;

        [SerializeField, Min(0.05f), Tooltip("Seconds between safe-spot samples.")]
        float m_SampleInterval = 0.5f;

        readonly RaycastHit[] m_Hits = new RaycastHit[8];
        Vector3 m_SafePosition;
        bool m_HasSafePosition;
        float m_NextSample;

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
                if (origin.GetComponent<PlayerFallGuard>() == null)
                    origin.gameObject.AddComponent<PlayerFallGuard>();
            }
        }

        void LateUpdate()
        {
            var position = transform.position;
            if (m_HasSafePosition && position.y < m_SafePosition.y - m_FallDistance)
            {
                ReturnToSafety();
                return;
            }

            if (Time.time < m_NextSample || !IsOnGround(position))
                return;
            m_NextSample = Time.time + m_SampleInterval;
            m_SafePosition = position;
            m_HasSafePosition = true;
        }

        bool IsOnGround(Vector3 position)
        {
            var count = Physics.RaycastNonAlloc(position + Vector3.up * 0.3f, Vector3.down, m_Hits, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!m_Hits[i].collider.transform.IsChildOf(transform))
                    return true;
            }
            return false;
        }

        void ReturnToSafety()
        {
            // A CharacterController overrides a plain position change; switch it off for the move.
            var body = GetComponentInChildren<CharacterController>();
            var wasEnabled = body != null && body.enabled;
            if (wasEnabled)
                body.enabled = false;
            transform.position = m_SafePosition;
            Physics.SyncTransforms();
            if (wasEnabled)
                body.enabled = true;
            Debug.Log($"[FallGuard] Player fell out of the level; returned to {m_SafePosition}.");
        }
    }
}
