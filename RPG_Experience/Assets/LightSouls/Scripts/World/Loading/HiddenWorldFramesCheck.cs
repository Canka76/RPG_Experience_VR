using System;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – Holds once the camera has drawn the new scene for a few frames while the view is still covered. During the
    /// readiness phase the camera renders the real world behind the opaque <see cref="ScreenFader"/>, so materials and
    /// shader variants seen from the spawn point are compiled and uploaded where the player cannot see the hitch. Used when
    /// no shader collection is assigned for <see cref="ShaderWarmupCheck"/>.
    /// </summary>
    public sealed class HiddenWorldFramesCheck : ILoadReadinessCheck
    {
        readonly int m_RequiredFrames;
        int m_Frames;

        public HiddenWorldFramesCheck(int requiredFrames) => m_RequiredFrames = Math.Max(1, requiredFrames);

        public string Name => "hidden warm-up frames";

        public float Progress => Math.Min(1f, m_Frames / (float)m_RequiredFrames);

        public string Status => $"{Math.Min(m_Frames, m_RequiredFrames)}/{m_RequiredFrames} frames drawn";

        public void Begin() => m_Frames = 0;

        public bool Evaluate(float unscaledDeltaTime)
        {
            if (m_Frames < m_RequiredFrames)
                m_Frames++;
            return m_Frames >= m_RequiredFrames;
        }
    }
}
