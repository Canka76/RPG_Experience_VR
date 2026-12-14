using Unity.XR.CoreUtils;
using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Moves an XR rig so the player's head stands above a floor point and looks along a direction,
    /// regardless of where the player physically stands in the play area.
    /// </summary>
    public static class XROriginPlacement
    {
        /// <summary>
        /// Turns the rig so the camera looks along <paramref name="forward"/> (on the horizontal plane), then shifts it so the
        /// camera is straight above <paramref name="floorPosition"/> with the rig base on that floor height.
        /// </summary>
        public static void MoveTo(XROrigin origin, Vector3 floorPosition, Vector3 forward)
        {
            if (origin == null || origin.Origin == null)
                return;

            var up = Vector3.up;
            var flatForward = Vector3.ProjectOnPlane(forward, up);
            var originTransform = origin.Origin.transform;

            if (origin.Camera == null)
            {
                // No head to align: put the rig base on the point instead.
                var rotation = flatForward.sqrMagnitude > 0f ? Quaternion.LookRotation(flatForward, up) : originTransform.rotation;
                originTransform.SetPositionAndRotation(floorPosition, rotation);
            }
            else
            {
                if (flatForward.sqrMagnitude > 0f)
                    origin.MatchOriginUpCameraForward(up, flatForward.normalized);

                var headOffset = Vector3.ProjectOnPlane(origin.Camera.transform.position - originTransform.position, up);
                originTransform.position = floorPosition - headOffset;
            }

            // A CharacterController would otherwise snap back to its old position on its next Move().
            Physics.SyncTransforms();
        }
    }
}
