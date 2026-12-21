using UnityEngine;

namespace LightSouls.Rendering
{
    /// <summary>
    /// Keeps an ambient particle volume (dust, motes, embers) centred on the player's head. The particles simulate in
    /// world space, so moving the emitter only changes where new ones are born: nothing drifts with the head, which keeps
    /// it comfortable in VR. Stays at a fixed height offset below the head so the volume covers the floor to above eye level.
    /// </summary>
    public sealed class AmbienceFollow : MonoBehaviour
    {
        [SerializeField, Tooltip("Height of the volume's centre relative to the head.")]
        float m_HeightOffset = -0.4f;

        Transform m_Head;

        void LateUpdate()
        {
            if (m_Head == null)
            {
                var cam = Camera.main;
                if (cam == null)
                    return;
                m_Head = cam.transform;
            }

            var p = m_Head.position;
            transform.position = new Vector3(p.x, p.y + m_HeightOffset, p.z);
        }
    }
}
