using System;

namespace LightSouls.Performance
{
    /// <summary>
    /// K12.5 – Plain C# rolling-window calculator for frame time, average FPS, 1%-low FPS, and max frame time.
    /// Allocates fixed buffers once so per-frame sampling produces zero GC pressure.
    /// </summary>
    public class FrameTimeStats
    {
        readonly float[] m_Samples;
        readonly float[] m_Scratch;

        int m_WriteIndex;
        int m_Count;
        bool m_Dirty;

        float m_AverageFps;
        float m_OnePercentLowFps;
        float m_AverageFrameTimeMs;
        float m_MaxFrameTimeMs;

        public FrameTimeStats(int windowSize = 120)
        {
            var clampedSize = Math.Max(1, windowSize);
            m_Samples = new float[clampedSize];
            m_Scratch = new float[clampedSize];
        }

        public int WindowSize => m_Samples.Length;
        public int SampleCount => m_Count;
        public bool HasSamples => m_Count > 0;

        public float AverageFps
        {
            get
            {
                EnsureComputed();
                return m_AverageFps;
            }
        }

        public float OnePercentLowFps
        {
            get
            {
                EnsureComputed();
                return m_OnePercentLowFps;
            }
        }

        public float AverageFrameTimeMs
        {
            get
            {
                EnsureComputed();
                return m_AverageFrameTimeMs;
            }
        }

        public float MaxFrameTimeMs
        {
            get
            {
                EnsureComputed();
                return m_MaxFrameTimeMs;
            }
        }

        /// <summary>Records one frame delta in seconds. Non-positive and non-finite values are ignored.</summary>
        public void Record(float deltaTimeSeconds)
        {
            if (!IsValidDelta(deltaTimeSeconds))
                return;

            m_Samples[m_WriteIndex] = deltaTimeSeconds;
            m_WriteIndex = (m_WriteIndex + 1) % m_Samples.Length;
            if (m_Count < m_Samples.Length)
                m_Count++;

            m_Dirty = true;
        }

        /// <summary>Clears all recorded samples and resets computed metrics to zero.</summary>
        public void Reset()
        {
            Array.Clear(m_Samples, 0, m_Samples.Length);
            Array.Clear(m_Scratch, 0, m_Scratch.Length);
            m_WriteIndex = 0;
            m_Count = 0;
            m_Dirty = false;
            m_AverageFps = 0f;
            m_OnePercentLowFps = 0f;
            m_AverageFrameTimeMs = 0f;
            m_MaxFrameTimeMs = 0f;
        }

        static bool IsValidDelta(float deltaTimeSeconds) =>
            !float.IsNaN(deltaTimeSeconds) && !float.IsInfinity(deltaTimeSeconds) && deltaTimeSeconds > 0f;

        void EnsureComputed()
        {
            if (!m_Dirty || m_Count == 0)
                return;

            var sum = 0f;
            var maxDelta = 0f;
            for (var i = 0; i < m_Count; i++)
            {
                var sample = m_Samples[i];
                m_Scratch[i] = sample;
                sum += sample;
                if (sample > maxDelta)
                    maxDelta = sample;
            }

            m_AverageFrameTimeMs = (sum / m_Count) * 1000f;
            m_AverageFps = sum > 0f ? m_Count / sum : 0f;
            m_MaxFrameTimeMs = maxDelta * 1000f;

            Array.Sort(m_Scratch, 0, m_Count);
            var worstCount = Math.Max(1, (int)Math.Ceiling(m_Count * 0.01f));
            var worstStart = m_Count - worstCount;
            var worstSum = 0f;
            for (var i = worstStart; i < m_Count; i++)
                worstSum += m_Scratch[i];

            var worstMeanDelta = worstSum / worstCount;
            m_OnePercentLowFps = worstMeanDelta > 0f ? 1f / worstMeanDelta : 0f;
            m_Dirty = false;
        }
    }
}
