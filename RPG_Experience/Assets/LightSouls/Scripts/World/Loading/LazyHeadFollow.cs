using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – Where a panel in front of the player should be: level, at eye height, <see cref="Distance"/> ahead. It stays
    /// put (never head-locked) until the head turns further than <see cref="RecenterAngle"/> away or moves more than
    /// <see cref="RecenterOffset"/> from where the panel expects it, then glides back in front of the view and stops again.
    /// Works in whatever space the caller gives it (the rig's tracking space, so moving the rig does not make it slide).
    /// </summary>
    public sealed class LazyHeadFollow
    {
        const float k_SettleAngle = 1.5f;
        const float k_SettleDistance = 0.02f;

        float m_Yaw;
        float m_YawVelocity;
        Vector3 m_Velocity;
        bool m_Recentering;

        public LazyHeadFollow(float distance, float recenterAngle, float recenterOffset = 0.4f, float smoothTime = 0.3f)
        {
            Distance = Mathf.Max(0.1f, distance);
            RecenterAngle = Mathf.Clamp(recenterAngle, 1f, 179f);
            RecenterOffset = Mathf.Max(0.01f, recenterOffset);
            SmoothTime = Mathf.Max(0.01f, smoothTime);
        }

        public float Distance { get; }
        public float RecenterAngle { get; }
        public float RecenterOffset { get; }
        public float SmoothTime { get; }

        /// <summary>True once <see cref="Snap"/> has placed the panel.</summary>
        public bool HasPose { get; private set; }

        /// <summary>True while the panel glides back in front of the head.</summary>
        public bool IsRecentering => m_Recentering;

        public Vector3 Position { get; private set; }

        /// <summary>Level rotation whose forward is the viewing direction (a canvas or quad layer reads correctly).</summary>
        public Quaternion Rotation => Quaternion.Euler(0f, m_Yaw, 0f);

        /// <summary>Puts the panel straight in front of the head at once.</summary>
        public void Snap(Vector3 headPosition, Vector3 headForward)
        {
            m_Yaw = YawOf(headForward, m_Yaw);
            Position = Anchor(headPosition, m_Yaw);
            m_Velocity = Vector3.zero;
            m_YawVelocity = 0f;
            m_Recentering = false;
            HasPose = true;
        }

        /// <summary>Advances the panel by <paramref name="deltaTime"/> seconds.</summary>
        public void Step(Vector3 headPosition, Vector3 headForward, float deltaTime)
        {
            if (!HasPose)
            {
                Snap(headPosition, headForward);
                return;
            }

            var headYaw = YawOf(headForward, m_Yaw);
            if (!m_Recentering)
            {
                var turned = Mathf.Abs(Mathf.DeltaAngle(m_Yaw, headYaw)) > RecenterAngle;
                var moved = Vector3.Distance(Position, Anchor(headPosition, m_Yaw)) > RecenterOffset;
                m_Recentering = turned || moved;
                if (!m_Recentering)
                    return;
            }

            deltaTime = Mathf.Max(0f, deltaTime);
            m_Yaw = Mathf.SmoothDampAngle(m_Yaw, headYaw, ref m_YawVelocity, SmoothTime, Mathf.Infinity, deltaTime);
            var target = Anchor(headPosition, m_Yaw);
            Position = Vector3.SmoothDamp(Position, target, ref m_Velocity, SmoothTime, Mathf.Infinity, deltaTime);

            if (Mathf.Abs(Mathf.DeltaAngle(m_Yaw, headYaw)) < k_SettleAngle && Vector3.Distance(Position, target) < k_SettleDistance)
            {
                m_Recentering = false;
                m_Velocity = Vector3.zero;
                m_YawVelocity = 0f;
            }
        }

        Vector3 Anchor(Vector3 headPosition, float yaw) => headPosition + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * Distance;

        /// <summary>Heading of <paramref name="forward"/> around the vertical; <paramref name="fallback"/> when looking straight up or down.</summary>
        public static float YawOf(Vector3 forward, float fallback)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f)
                return fallback;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }
    }
}
