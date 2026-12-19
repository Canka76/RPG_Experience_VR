using System;
using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Minions – Gives the golem-spawn minions their chunky proportions (big head and hands) by
    /// scaling bones after the Animator has posed them, so the golem's own clips can be shared.
    /// </summary>
    public sealed class MinionBoneProportions : MonoBehaviour
    {
        [Serializable]
        public struct BoneScale
        {
            public Transform bone;
            [Min(0.01f)] public float scale;
        }

        [SerializeField] BoneScale[] m_Bones = Array.Empty<BoneScale>();

        void LateUpdate()
        {
            foreach (BoneScale entry in m_Bones)
            {
                if (entry.bone != null)
                    entry.bone.localScale = Vector3.one * entry.scale;
            }
        }
    }
}
