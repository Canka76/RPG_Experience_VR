using System;
using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>K5.3 – Tunables of the code-built droplet burst played when a potion is drunk.</summary>
    [Serializable]
    public class PotionBurstSettings
    {
        [SerializeField, Range(1, 200), Tooltip("Number of droplets in the burst.")]
        int m_Count = 40;

        [SerializeField, Min(0f), Tooltip("Maximum outward speed of the droplets (m/s).")]
        float m_Speed = 1.2f;

        [SerializeField, Min(0.001f), Tooltip("Maximum droplet diameter (m).")]
        float m_Size = 0.015f;

        [SerializeField, Min(0.05f), Tooltip("Maximum droplet lifetime (s); droplets shrink to nothing over it.")]
        float m_Lifetime = 0.7f;

        [SerializeField, Tooltip("Gravity multiplier; small values let the droplets float like magic.")]
        float m_Gravity = 0.4f;

        [SerializeField, Min(0f), Tooltip("Radius (m) of the sphere the droplets spawn in.")]
        float m_SpawnRadius = 0.03f;

        public int Count => m_Count;
        public float Speed => m_Speed;
        public float Size => m_Size;
        public float Lifetime => m_Lifetime;
        public float Gravity => m_Gravity;
        public float SpawnRadius => m_SpawnRadius;
    }
}
