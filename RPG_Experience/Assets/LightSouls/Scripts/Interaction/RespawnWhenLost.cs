using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Interaction
{
    /// <summary>
    /// K1.2 – Puts a loose object back where it started if it falls out of the level
    /// (dropped through the floor, thrown off a ledge), so key items can never be lost.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public class RespawnWhenLost : MonoBehaviour
    {
        [SerializeField, Tooltip("World Y below which the object counts as lost.")]
        float m_KillHeight = -10f;

        Rigidbody m_Body;
        XRBaseInteractable m_Interactable;
        Vector3 m_StartPosition;
        Quaternion m_StartRotation;

        void Awake()
        {
            m_Body = GetComponent<Rigidbody>();
            m_Interactable = GetComponent<XRBaseInteractable>();
            m_StartPosition = transform.position;
            m_StartRotation = transform.rotation;
        }

        void FixedUpdate()
        {
            if ((m_Interactable == null || !m_Interactable.isSelected) && transform.position.y < m_KillHeight)
                Respawn();
        }

        /// <summary>Updates the respawn anchor pose (e.g. for dynamically spawned objects).</summary>
        public void SetRespawnPose(Vector3 position, Quaternion rotation)
        {
            m_StartPosition = position;
            m_StartRotation = rotation;
        }

        /// <summary>Returns the object to its respawn pose and clears linear/angular momentum.</summary>
        public void Respawn()
        {
            if (!m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
            }

            m_Body.position = m_StartPosition;
            m_Body.rotation = m_StartRotation;
            transform.SetPositionAndRotation(m_StartPosition, m_StartRotation);
        }
    }
}
