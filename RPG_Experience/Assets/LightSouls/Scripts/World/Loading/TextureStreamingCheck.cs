using System;
using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – Holds when mipmap streaming has nothing left to load (<see cref="Texture.streamingTextureLoadingCount"/>
    /// and <see cref="Texture.streamingTexturePendingLoadCount"/> both 0) for a few frames in a row, so the scene does not
    /// appear blurry and sharpen in front of the player. Holds at once when streaming is off for the quality level.
    /// The streaming system only notices a new scene's textures a frame or two after activation, hence the short streak.
    /// </summary>
    public sealed class TextureStreamingCheck : ILoadReadinessCheck
    {
        const int k_IdleFramesRequired = 3;

        readonly Func<bool> m_IsActive;
        readonly Func<int> m_Loading;
        readonly Func<int> m_Pending;
        int m_IdleFrames;
        int m_MostOutstanding;
        int m_Outstanding;
        bool m_Active;

        /// <summary>Reads Unity's streaming counters.</summary>
        public TextureStreamingCheck()
            : this(() => QualitySettings.streamingMipmapsActive,
                () => (int)Texture.streamingTextureLoadingCount,
                () => (int)Texture.streamingTexturePendingLoadCount)
        {
        }

        /// <summary>For tests: reads the given counters instead of Unity's.</summary>
        public TextureStreamingCheck(Func<bool> isActive, Func<int> loadingCount, Func<int> pendingCount)
        {
            m_IsActive = isActive ?? (() => false);
            m_Loading = loadingCount ?? (() => 0);
            m_Pending = pendingCount ?? (() => 0);
        }

        public string Name => "texture streaming";

        public float Progress
        {
            get
            {
                if (!m_Active)
                    return 1f;
                if (m_Outstanding > 0)
                    return m_MostOutstanding > 0 ? 1f - m_Outstanding / (float)m_MostOutstanding : 0f;
                return Math.Min(1f, m_IdleFrames / (float)k_IdleFramesRequired);
            }
        }

        public string Status => m_Active ? $"{m_Outstanding} textures still streaming" : "streaming off";

        public void Begin()
        {
            m_Active = m_IsActive();
            m_IdleFrames = 0;
            m_MostOutstanding = 0;
            m_Outstanding = 0;
        }

        public bool Evaluate(float unscaledDeltaTime)
        {
            if (!m_Active)
                return true;

            m_Outstanding = Math.Max(0, m_Loading()) + Math.Max(0, m_Pending());
            m_MostOutstanding = Math.Max(m_MostOutstanding, m_Outstanding);
            m_IdleFrames = m_Outstanding == 0 ? m_IdleFrames + 1 : 0;
            return m_IdleFrames >= k_IdleFramesRequired;
        }
    }
}
