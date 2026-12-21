using System.Collections;
using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// An iron portcullis: <see cref="Open"/> slides it up into the wall over a few seconds (its collider goes with it).
    /// While it is shut, the player's head cannot pass it either: the body capsule stops the stick, but walking in the
    /// room (or a capsule left a step behind the head) carried the view straight through the bars. A head that reaches
    /// the bars is pushed back, by moving the rig, to the side it came from.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GateLift : MonoBehaviour
    {
        [SerializeField, Min(0f)] float m_Lift = 4f;
        [SerializeField, Min(0.05f)] float m_Seconds = 3f;

        bool m_Open;
        BoxCollider m_Box;
        bool m_HasSide;
        float m_Side;
        Transform m_Head;
        Unity.XR.CoreUtils.XROrigin m_Origin;

        const float k_HeadClearance = 0.25f;   // how close to the bars the head may come

        public bool IsOpen => m_Open;

        public void Open()
        {
            if (m_Open)
                return;
            m_Open = true;
            if (isActiveAndEnabled)
                StartCoroutine(Rise());
            else
                transform.localPosition += Vector3.up * m_Lift;
        }

        /// <summary>Already open (a cleared level loaded again): no animation.</summary>
        public void OpenAtOnce()
        {
            if (m_Open)
                return;
            m_Open = true;
            transform.localPosition += Vector3.up * m_Lift;
        }

        void Awake() => m_Box = GetComponent<BoxCollider>();

        void LateUpdate()
        {
            if (m_Open || m_Box == null)
                return;
            if (m_Head == null)
            {
                var camera = Camera.main;
                if (camera == null)
                    return;
                m_Head = camera.transform;
                m_Origin = camera.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
            }

            var local = transform.InverseTransformPoint(m_Head.position) - m_Box.center;
            var half = m_Box.size * 0.5f;
            if (Mathf.Abs(local.x) > half.x + 0.2f || local.y > half.y + 0.5f)
            {
                m_HasSide = false;   // beside or above the gate: not passing through it
                return;
            }
            if (!m_HasSide)
            {
                if (Mathf.Abs(local.z) > k_HeadClearance)
                {
                    m_Side = Mathf.Sign(local.z);
                    m_HasSide = true;
                }
                return;
            }
            var depth = k_HeadClearance - local.z * m_Side;   // > 0: closer than allowed, or already through
            if (depth <= 0f || m_Origin == null)
                return;
            var rig = m_Origin.Origin != null ? m_Origin.Origin.transform : m_Origin.transform;
            rig.position += transform.TransformDirection(Vector3.forward) * (depth * m_Side);
            Physics.SyncTransforms();
        }

        IEnumerator Rise()
        {
            var from = transform.localPosition;
            var to = from + Vector3.up * m_Lift;
            for (var t = 0f; t < 1f; t += Time.deltaTime / m_Seconds)
            {
                transform.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.localPosition = to;
        }
    }
}
