using UnityEngine;

namespace LightSouls.UI
{
    /// <summary>Keeps a world-space panel turned toward the player's eyes (readable from its front, upright).</summary>
    [DisallowMultipleComponent]
    public sealed class FaceViewer : MonoBehaviour
    {
        Transform m_Camera;

        void LateUpdate()
        {
            if (m_Camera == null)
            {
                var camera = Camera.main;
                if (camera == null)
                    return;
                m_Camera = camera.transform;
            }

            var away = transform.position - m_Camera.position;
            if (away.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(away, m_Camera.up);
        }
    }
}
