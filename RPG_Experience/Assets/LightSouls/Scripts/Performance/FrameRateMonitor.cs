using System;
using UnityEngine;
using UnityEngine.XR;

namespace LightSouls.Performance
{
    /// <summary>
    /// K12.5 – Samples <see cref="Time.unscaledDeltaTime"/> over a rolling window and periodically logs
    /// average FPS, 1%-low FPS, and max frame time for Editor.log / adb logcat profiling.
    /// </summary>
    [DisallowMultipleComponent]
    public class FrameRateMonitor : MonoBehaviour
    {
        [Header("Sampling")]
        [SerializeField, Range(30, 600), Tooltip("Number of recent frames kept in the rolling window.")]
        int m_WindowSize = 120;

        [SerializeField, Min(1f), Tooltip("Fallback target FPS when no XR headset refresh rate is reported (Quest default: 72).")]
        float m_FallbackTargetFps = 72f;

        [SerializeField, Tooltip("Read XRDevice.refreshRate when an XR display is active.")]
        bool m_UseXrRefreshRate = true;

        [Header("Logging")]
        [SerializeField, Min(0f), Tooltip("Seconds between Debug.Log summary lines (0 = disabled).")]
        float m_LogIntervalSeconds = 5f;

        FrameTimeStats m_Stats;
        float m_LogTimer;
        float m_TargetFps;

        /// <summary>Raised each time a periodic summary log is emitted.</summary>
        public event Action<FrameRateMonitor> SummaryLogged;

        public float TargetFps => m_TargetFps;
        public float TargetFrameBudgetMs => m_TargetFps > 0f ? 1000f / m_TargetFps : 0f;
        public float AverageFps => m_Stats != null ? m_Stats.AverageFps : 0f;
        public float OnePercentLowFps => m_Stats != null ? m_Stats.OnePercentLowFps : 0f;
        public float AverageFrameTimeMs => m_Stats != null ? m_Stats.AverageFrameTimeMs : 0f;
        public float MaxFrameTimeMs => m_Stats != null ? m_Stats.MaxFrameTimeMs : 0f;
        public bool HasSamples => m_Stats != null && m_Stats.HasSamples;

        void Awake()
        {
            m_Stats = new FrameTimeStats(m_WindowSize);
            RefreshTargetFps();
        }

        void Update()
        {
            var delta = Time.unscaledDeltaTime;
            m_Stats.Record(delta);

            if (m_LogIntervalSeconds <= 0f)
                return;

            m_LogTimer += delta;
            if (m_LogTimer < m_LogIntervalSeconds)
                return;

            m_LogTimer -= m_LogIntervalSeconds;
            RefreshTargetFps();
            Debug.Log(FormatSummary(), this);
            SummaryLogged?.Invoke(this);
        }

        /// <summary>Clears all collected frame samples and resets the log timer.</summary>
        public void ResetStats()
        {
            m_Stats?.Reset();
            m_LogTimer = 0f;
        }

        /// <summary>Refreshes <see cref="TargetFps"/> from XR hardware if available, else the fallback target.</summary>
        public void RefreshTargetFps()
        {
            var xrRate = m_UseXrRefreshRate ? XRDevice.refreshRate : 0f;
            m_TargetFps = xrRate > 0f ? xrRate : m_FallbackTargetFps;
        }

        /// <summary>Formats a single-line summary suitable for Editor.log and adb logcat.</summary>
        public string FormatSummary() =>
            $"[FrameRateMonitor] Avg={AverageFps:F1} FPS ({AverageFrameTimeMs:F2} ms) | 1%Low={OnePercentLowFps:F1} FPS | Max={MaxFrameTimeMs:F2} ms | Target={m_TargetFps:F0} FPS ({TargetFrameBudgetMs:F2} ms)";
    }
}
