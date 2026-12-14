using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Presentation only: swings a door panel around its hinge (local Y axis) when
    /// <see cref="Open"/> / <see cref="Close"/> are called, e.g. from <see cref="SceneTransitionDoor.Opened"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class DoorSwing : MonoBehaviour
    {
        [SerializeField, Tooltip("Transform that rotates (the hinge). Empty = this transform.")]
        Transform m_Hinge;

        [SerializeField, Range(-180f, 180f), Tooltip("Hinge angle around local Y when fully open. Negative swings toward +Z for a hinge on the left.")]
        float m_OpenAngle = -100f;

        [SerializeField, Min(0f), Tooltip("Seconds to swing fully open or closed. 0 = instant.")]
        float m_Duration = 0.8f;

        Quaternion m_ClosedRotation;
        float m_Progress;
        float m_TargetProgress;

        public bool IsOpen => m_TargetProgress > 0f;

        void Awake()
        {
            if (m_Hinge == null)
                m_Hinge = transform;

            m_ClosedRotation = m_Hinge.localRotation;
        }

        void Update()
        {
            if (Mathf.Approximately(m_Progress, m_TargetProgress))
                return;

            var step = m_Duration > 0f ? Time.deltaTime / m_Duration : 1f;
            m_Progress = Mathf.MoveTowards(m_Progress, m_TargetProgress, step);

            var angle = m_OpenAngle * Mathf.SmoothStep(0f, 1f, m_Progress);
            m_Hinge.localRotation = m_ClosedRotation * Quaternion.Euler(0f, angle, 0f);
        }

        public void Open() => m_TargetProgress = 1f;

        public void Close() => m_TargetProgress = 0f;
    }
}
