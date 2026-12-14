using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.1 – Pure geometry of the drinking gesture: is the bottle's spout at the mouth (and tilted)
    /// or pressed against the chest? No scene access, so every decision is unit-testable.
    /// </summary>
    public static class DrinkGesture
    {
        /// <summary>True when the bottle is held at the mouth or against the chest as configured.</summary>
        /// <param name="spoutPosition">World position of the bottle's opening.</param>
        /// <param name="bottleUp">World up axis of the bottle (neck direction).</param>
        /// <param name="head">World pose of the player's head (main camera).</param>
        public static bool IsDrinking(Vector3 spoutPosition, Vector3 bottleUp, Pose head, DrinkGestureSettings settings) =>
            IsAtMouth(spoutPosition, bottleUp, head, settings) || IsAtChest(spoutPosition, bottleUp, head, settings);

        public static bool IsAtMouth(Vector3 spoutPosition, Vector3 bottleUp, Pose head, DrinkGestureSettings settings)
        {
            var near = IsWithin(spoutPosition, MouthPoint(head, settings), settings.MouthRadius);
            return near && (!settings.MouthRequiresTilt || IsTilted(bottleUp, settings));
        }

        public static bool IsAtChest(Vector3 spoutPosition, Vector3 bottleUp, Pose head, DrinkGestureSettings settings)
        {
            if (!settings.ChestZoneEnabled)
                return false;

            var near = IsWithin(spoutPosition, ChestPoint(head, settings), settings.ChestRadius);
            return near && (!settings.ChestRequiresTilt || IsTilted(bottleUp, settings));
        }

        /// <summary>World position of the mouth: follows the full head rotation.</summary>
        public static Vector3 MouthPoint(Pose head, DrinkGestureSettings settings) =>
            head.position + head.rotation * settings.MouthOffset;

        /// <summary>World position of the chest: follows head yaw only, so looking down does not move the body.</summary>
        public static Vector3 ChestPoint(Pose head, DrinkGestureSettings settings) =>
            head.position + YawOnly(head.rotation) * settings.ChestOffset;

        /// <summary>Angle in degrees between the bottle's up axis and world up (0 = upright, 180 = upside down).</summary>
        public static float TiltAngle(Vector3 bottleUp) => Vector3.Angle(bottleUp, Vector3.up);

        public static bool IsTilted(Vector3 bottleUp, DrinkGestureSettings settings) =>
            TiltAngle(bottleUp) >= settings.MinTiltAngle;

        static bool IsWithin(Vector3 point, Vector3 center, float radius) =>
            (point - center).sqrMagnitude <= radius * radius;

        static Quaternion YawOnly(Quaternion rotation) => Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
    }
}
