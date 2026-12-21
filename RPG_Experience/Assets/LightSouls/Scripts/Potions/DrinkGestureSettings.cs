using System;
using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.1 – Tunables of the drinking gesture: where the mouth and chest zones are relative to the head,
    /// how far the bottle must be tilted and how long the pose must be held.
    /// Plain serializable data so <see cref="DrinkGesture"/> stays a pure, unit-testable function.
    /// </summary>
    [Serializable]
    public class DrinkGestureSettings
    {
        [Header("Mouth zone")]
        [SerializeField, Tooltip("Mouth position in head space (x = right, y = up, z = forward), in metres.")]
        Vector3 m_MouthOffset = new Vector3(0f, -0.08f, 0.08f);

        [SerializeField, Min(0f), Tooltip("How close (m) the bottle's spout must be to the mouth.")]
        float m_MouthRadius = 0.12f;

        [SerializeField, Tooltip("The bottle must be tilted (see Min Tilt Angle) to drink at the mouth.")]
        bool m_MouthRequiresTilt = true;

        [Header("Chest zone")]
        [SerializeField, Tooltip("Allows drinking by pressing the bottle against the chest/body. Off: an upright bottle carried past\n" +
                                 "the chin on its way to the belt was drunk; only raising it to the mouth and tipping it counts.")]
        bool m_ChestZoneEnabled;

        [SerializeField, Tooltip("Chest position relative to the head, rotated by head yaw only (looking down does not move it), in metres.")]
        Vector3 m_ChestOffset = new Vector3(0f, -0.4f, 0.1f);

        [SerializeField, Min(0f), Tooltip("How close (m) the bottle's spout must be to the chest.")]
        float m_ChestRadius = 0.12f;

        [SerializeField, Tooltip("The bottle must also be tilted to drink at the chest.")]
        bool m_ChestRequiresTilt;

        [Header("Tilt & timing")]
        [SerializeField, Range(0f, 180f), Tooltip("Minimum angle (deg) between the bottle's up axis and world up that counts as 'tilted'.")]
        float m_MinTiltAngle = 65f;

        [SerializeField, Min(0f), Tooltip("Seconds the gesture must be held before the potion is consumed.")]
        float m_HoldDuration = 0.4f;

        public Vector3 MouthOffset { get => m_MouthOffset; set => m_MouthOffset = value; }
        public float MouthRadius { get => m_MouthRadius; set => m_MouthRadius = Mathf.Max(0f, value); }
        public bool MouthRequiresTilt { get => m_MouthRequiresTilt; set => m_MouthRequiresTilt = value; }

        public bool ChestZoneEnabled { get => m_ChestZoneEnabled; set => m_ChestZoneEnabled = value; }
        public Vector3 ChestOffset { get => m_ChestOffset; set => m_ChestOffset = value; }
        public float ChestRadius { get => m_ChestRadius; set => m_ChestRadius = Mathf.Max(0f, value); }
        public bool ChestRequiresTilt { get => m_ChestRequiresTilt; set => m_ChestRequiresTilt = value; }

        public float MinTiltAngle { get => m_MinTiltAngle; set => m_MinTiltAngle = Mathf.Clamp(value, 0f, 180f); }
        public float HoldDuration { get => m_HoldDuration; set => m_HoldDuration = Mathf.Max(0f, value); }
    }
}
