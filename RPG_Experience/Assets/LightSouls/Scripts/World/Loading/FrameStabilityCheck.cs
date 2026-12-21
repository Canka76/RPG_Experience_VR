using System;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – Holds once <see cref="RequiredFrames"/> frames in a row stayed under the frame-time limit, so the first
    /// thing the player sees after the fade is not a stutter. A slower frame starts the count again.
    /// <para>
    /// On a headset the limit is fixed: <c>multiplier × the display's frame time</c> (1.5 × 1/72 s ≈ 20.8 ms). Without one
    /// (Editor, XR Device Simulator) the machine's own speed is unknown, so the check is <b>adaptive</b>: the limit is the
    /// larger of that budget and <c>multiplier × the median of the recent frames</c>, i.e. "no spikes" instead of "on budget".
    /// </para>
    /// </summary>
    public sealed class FrameStabilityCheck : ILoadReadinessCheck
    {
        const int k_MedianWindow = 15;

        readonly float m_BudgetSeconds;
        readonly float m_Multiplier;
        readonly bool m_Adaptive;
        readonly float[] m_Recent = new float[k_MedianWindow];
        readonly float[] m_Sorted = new float[k_MedianWindow];
        int m_RecentCount;
        int m_RecentIndex;
        int m_StableFrames;

        /// <param name="requiredFrames">Frames in a row that must stay under the limit.</param>
        /// <param name="targetFrameSeconds">The display's frame time (1/72 s on Quest at 72 Hz).</param>
        /// <param name="multiplier">How much slower than the target a frame may be and still count (1.5).</param>
        /// <param name="adaptive">True off-headset: also accept frames close to the recent median.</param>
        public FrameStabilityCheck(int requiredFrames, float targetFrameSeconds, float multiplier, bool adaptive)
        {
            RequiredFrames = Math.Max(1, requiredFrames);
            m_Multiplier = Math.Max(1f, multiplier);
            m_BudgetSeconds = Math.Max(0.001f, targetFrameSeconds) * m_Multiplier;
            m_Adaptive = adaptive;
        }

        public string Name => "frame stability";

        public int RequiredFrames { get; }

        /// <summary>Frames in a row under the limit so far.</summary>
        public int StableFrames => m_StableFrames;

        /// <summary>The limit the last frame was compared against, in seconds.</summary>
        public float LimitSeconds { get; private set; }

        public float Progress => Math.Min(1f, m_StableFrames / (float)RequiredFrames);

        public string Status => $"{Math.Min(m_StableFrames, RequiredFrames)}/{RequiredFrames} frames under {LimitSeconds * 1000f:0.0} ms";

        public void Begin()
        {
            m_StableFrames = 0;
            m_RecentCount = 0;
            m_RecentIndex = 0;
            LimitSeconds = m_BudgetSeconds;
        }

        public bool Evaluate(float unscaledDeltaTime)
        {
            if (float.IsNaN(unscaledDeltaTime) || float.IsInfinity(unscaledDeltaTime) || unscaledDeltaTime < 0f)
                unscaledDeltaTime = float.MaxValue;

            // The limit comes from the frames before this one, so a spike cannot raise its own bar.
            LimitSeconds = m_Adaptive && m_RecentCount > 0 ? Math.Max(m_BudgetSeconds, Median() * m_Multiplier) : m_BudgetSeconds;
            if (unscaledDeltaTime <= LimitSeconds)
                m_StableFrames = Math.Min(m_StableFrames + 1, RequiredFrames);
            else
                m_StableFrames = 0;

            if (unscaledDeltaTime < float.MaxValue)
                Remember(unscaledDeltaTime);
            return m_StableFrames >= RequiredFrames;
        }

        void Remember(float seconds)
        {
            m_Recent[m_RecentIndex] = seconds;
            m_RecentIndex = (m_RecentIndex + 1) % k_MedianWindow;
            if (m_RecentCount < k_MedianWindow)
                m_RecentCount++;
        }

        float Median()
        {
            Array.Copy(m_Recent, m_Sorted, m_RecentCount);
            Array.Sort(m_Sorted, 0, m_RecentCount);
            var middle = m_RecentCount / 2;
            return m_RecentCount % 2 == 1 ? m_Sorted[middle] : (m_Sorted[middle - 1] + m_Sorted[middle]) * 0.5f;
        }
    }
}
