using System.Collections;
using UnityEngine;

namespace LightSouls.World
{
    /// <summary>An iron portcullis: <see cref="Open"/> slides it up into the wall over a few seconds (its collider goes with it).</summary>
    [DisallowMultipleComponent]
    public sealed class GateLift : MonoBehaviour
    {
        [SerializeField, Min(0f)] float m_Lift = 4f;
        [SerializeField, Min(0.05f)] float m_Seconds = 3f;

        bool m_Open;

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
