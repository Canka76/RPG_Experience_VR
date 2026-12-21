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

        const float k_StepTolerance = 0.35f;   // a floor this much above or below the spawn still counts as the same ground
        const float k_BodyRadius = 0.25f;
        const float k_BodyHeight = 1.7f;
        static readonly float[] k_SearchRings = { 0f, 0.75f, 1.5f, 2.25f, 3f, 4f };
        const int k_SearchDirections = 12;
        static readonly Collider[] s_Overlap = new Collider[16];
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        /// <summary>
        /// A spot near <paramref name="floorPosition"/> where the player stands on open ground at about the same height: not
        /// on top of a fence or a crate, not inside a wall (the village's spawns sit right by its fences). Tries the point
        /// itself first, then rings around it, starting along <paramref name="forward"/>. Returns the point unchanged when
        /// nothing better is found. Colliders under <paramref name="ignore"/> (the player's own rig) do not count.
        /// </summary>
        public static Vector3 FindClearFloor(Vector3 floorPosition, Vector3 forward, Transform ignore = null)
        {
            Physics.SyncTransforms();
            // The ground the spawn belongs to: a spawn baked on top of a fence (1.4 m up) still means the road under it.
            var groundY = GroundBelow(floorPosition, ignore);
            var flatForward = Vector3.ProjectOnPlane(forward, Vector3.up);
            var start = flatForward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(flatForward) : Quaternion.identity;
            foreach (var ring in k_SearchRings)
            {
                var steps = ring == 0f ? 1 : k_SearchDirections;
                for (var i = 0; i < steps; ++i)
                {
                    // Alternate left and right of forward: 0, +30°, -30°, +60°, ...
                    var angle = ((i + 1) / 2) * (360f / k_SearchDirections) * (i % 2 == 0 ? 1f : -1f);
                    var candidate = floorPosition + start * Quaternion.Euler(0f, angle, 0f) * Vector3.forward * ring;
                    candidate.y = groundY;
                    if (TryStandAt(candidate, groundY, ignore, out var floor))
                        return floor;
                }
            }
            Debug.LogWarning($"[Spawn] No clear ground found around {floorPosition}; using the ground under the spawn point.");
            return new Vector3(floorPosition.x, groundY, floorPosition.z);
        }

        const float k_GroundSearchDepth = 1.6f;   // how far under the spawn the real ground may lie (a fence is 1.4 m)

        /// <summary>
        /// The lowest walkable surface under <paramref name="point"/>, at most <see cref="k_GroundSearchDepth"/> below it
        /// (and a step above it); the point's own height when there is none. A fence rail, a crate lid or a bench seat is
        /// above the ground; the ground is what lies under all of them.
        /// </summary>
        static float GroundBelow(Vector3 point, Transform ignore)
        {
            var count = Physics.RaycastNonAlloc(point + Vector3.up * k_StepTolerance, Vector3.down, s_Hits,
                k_StepTolerance + k_GroundSearchDepth, ~0, QueryTriggerInteraction.Ignore);
            var lowest = float.PositiveInfinity;
            for (var i = 0; i < count; ++i)
            {
                var hit = s_Hits[i];
                if ((ignore != null && hit.collider.transform.IsChildOf(ignore)) || hit.normal.y <= 0.7f)
                    continue;
                lowest = Mathf.Min(lowest, hit.point.y);
            }
            return float.IsPositiveInfinity(lowest) ? point.y : lowest;
        }

        static bool TryStandAt(Vector3 point, float expectedY, Transform ignore, out Vector3 floor)
        {
            floor = point;
            var count = Physics.RaycastNonAlloc(point + Vector3.up * 2f, Vector3.down, s_Hits, 2f + k_StepTolerance * 2f,
                ~0, QueryTriggerInteraction.Ignore);
            var best = float.NegativeInfinity;
            var found = false;
            for (var i = 0; i < count; ++i)
            {
                var hit = s_Hits[i];
                if (ignore != null && hit.collider.transform.IsChildOf(ignore))
                    continue;
                if (hit.point.y > best)
                {
                    best = hit.point.y;
                    found = hit.normal.y > 0.7f;
                }
            }
            // The top surface under this point must be the ground at the spawn's height (not a fence rail or a crate lid).
            if (!found || Mathf.Abs(best - expectedY) > k_StepTolerance)
                return false;
            floor = new Vector3(point.x, best, point.z);

            var bottom = floor + Vector3.up * (k_BodyRadius + 0.1f);
            var top = floor + Vector3.up * (k_BodyHeight - k_BodyRadius);
            var overlaps = Physics.OverlapCapsuleNonAlloc(bottom, top, k_BodyRadius, s_Overlap, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < overlaps; ++i)
                if (ignore == null || !s_Overlap[i].transform.IsChildOf(ignore))
                    return false;
            return true;
        }
    }
}
