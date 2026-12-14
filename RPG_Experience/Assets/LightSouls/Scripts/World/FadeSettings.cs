using System;
using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Timing and colour of a fade-to-black / fade-back pair, so every transition
    /// (doors now, death/respawn later) is tuned the same way in the Inspector.
    /// </summary>
    [Serializable]
    public class FadeSettings
    {
        [SerializeField, Min(0f), Tooltip("Seconds to fade the view out before the scene changes.")]
        float m_FadeOutDuration = 0.5f;

        [SerializeField, Min(0f), Tooltip("Seconds to fade the view back in after the new scene is ready.")]
        float m_FadeInDuration = 0.75f;

        [SerializeField, Tooltip("Colour the view fades to. Alpha is ignored.")]
        Color m_Color = Color.black;

        [SerializeField, Tooltip("Optional URP unlit transparent fade material (e.g. Assets/LightSouls/Data/Materials/ScreenFade.mat). Empty = runtime URP/Unlit fallback.")]
        Material m_FadeMaterial;

        public float FadeOutDuration => m_FadeOutDuration;

        public float FadeInDuration => m_FadeInDuration;

        public Color Color => m_Color;

        public Material FadeMaterial => m_FadeMaterial;
    }
}
