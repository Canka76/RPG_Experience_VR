using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;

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

        void Awake()
        {
            EnsureBodyAboveOrigin();
        }

        void Start()
        {
            EnsureBodyAboveOrigin();
            SnapToGroundOnStart();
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
                var col = m_Hits[i].collider;
                // Standing on a rock or stump is fine, but it is never remembered as the safe spot to return to.
                if (!col.transform.IsChildOf(transform) && !LightSouls.World.SolidScenery.IsProp(col))
                    return true;
            }
            return false;
        }

        void EnsureBodyAboveOrigin()
        {
            var body = GetComponentInChildren<CharacterController>();
            if (body == null)
                return;

            var minCenterY = body.height * 0.5f + body.skinWidth;
            if (body.center.y < minCenterY - 0.001f)
                body.center = new Vector3(body.center.x, minCenterY, body.center.z);
        }

        void SnapToGroundOnStart()
        {
            Physics.SyncTransforms();
            var position = transform.position;
            var count = Physics.RaycastNonAlloc(position + Vector3.up * 1.5f, Vector3.down, m_Hits, 3.0f, ~0, QueryTriggerInteraction.Ignore);
            var bestY = float.NegativeInfinity;
            for (var i = 0; i < count; i++)
            {
                var hit = m_Hits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.normal.y <= 0.5f || hit.point.y > position.y + 1.5f)
                    continue;
                if (hit.point.y > bestY)
                    bestY = hit.point.y;
            }

            if (float.IsNegativeInfinity(bestY))
                return;

            if (position.y < bestY || position.y > bestY + 0.05f)
            {
                MoveRig(new Vector3(position.x, bestY + 0.01f, position.z));
                ResetGravityVelocity();
            }

            m_SafePosition = transform.position;
            m_HasSafePosition = true;
            m_NextSample = Time.time + m_SampleInterval;
        }

        void MoveRig(Vector3 targetPosition)
        {
            // A CharacterController overrides a plain position change; switch it off for the move.
            var body = GetComponentInChildren<CharacterController>();
            var wasEnabled = body != null && body.enabled;
            if (wasEnabled)
                body.enabled = false;
            transform.position = targetPosition;
            Physics.SyncTransforms();
            if (wasEnabled)
                body.enabled = true;
        }

        void ResetGravityVelocity()
        {
            GetComponentInChildren<GravityProvider>()?.ResetFallForce();
        }

        void ReturnToSafety()
        {
            EnsureBodyAboveOrigin();
            MoveRig(m_SafePosition);
            ResetGravityVelocity();
            Debug.Log($"[FallGuard] Player fell out of the level; returned to {m_SafePosition}.");
        }
    }
}
