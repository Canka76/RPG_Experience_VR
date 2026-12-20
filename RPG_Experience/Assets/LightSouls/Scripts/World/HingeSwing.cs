using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// Swings a door panel around a vertical hinge line given in world space, without re-parenting it.
    /// Used for door meshes that live inside an imported model (e.g. the village FBX), where the panel's own pivot is not the hinge.
    /// The panel must not be static (static batching would freeze it).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HingeSwing : MonoBehaviour
    {
        [SerializeField] Transform m_Panel;
        [SerializeField, Tooltip("A point on the hinge line, in world space.")] Vector3 m_HingeWorld;
        [SerializeField, Range(-180f, 180f)] float m_OpenAngle = -100f;
        [SerializeField, Min(0f)] float m_Duration = 0.9f;
        [SerializeField] AudioSource m_Sound;

        Vector3 m_ClosedPosition;
        Quaternion m_ClosedRotation;
        float m_Progress;
        float m_Target;

        void Awake()
        {
            if (m_Panel == null)
                return;
            m_ClosedPosition = m_Panel.position;
            m_ClosedRotation = m_Panel.rotation;
        }

        void Update()
        {
            if (m_Panel == null || Mathf.Approximately(m_Progress, m_Target))
                return;

            m_Progress = Mathf.MoveTowards(m_Progress, m_Target, m_Duration > 0f ? Time.deltaTime / m_Duration : 1f);
            var turn = Quaternion.AngleAxis(m_OpenAngle * Mathf.SmoothStep(0f, 1f, m_Progress), Vector3.up);
            m_Panel.SetPositionAndRotation(m_HingeWorld + turn * (m_ClosedPosition - m_HingeWorld), turn * m_ClosedRotation);
        }

        public void Open()
        {
            if (m_Target > 0f)
                return;
            m_Target = 1f;
            if (m_Sound != null)
                m_Sound.Play();
        }

        public void Close() => m_Target = 0f;
    }
}
