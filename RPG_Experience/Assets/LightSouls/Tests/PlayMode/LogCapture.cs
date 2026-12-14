using System;
using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// K12.6 – Records every console message from construction until <see cref="Dispose"/>, so a test can judge the
    /// messages itself (see <see cref="HeadsetlessLogPolicy"/>) instead of failing on any error like LogAssert does.
    /// </summary>
    public sealed class LogCapture : IDisposable
    {
        readonly List<CapturedLog> m_Entries = new List<CapturedLog>();
        bool m_Disposed;

        public LogCapture() => Application.logMessageReceived += OnLogMessageReceived;

        /// <summary>Messages received so far, in order.</summary>
        public IReadOnlyList<CapturedLog> Entries => m_Entries;

        public void Dispose()
        {
            if (m_Disposed)
                return;

            m_Disposed = true;
            Application.logMessageReceived -= OnLogMessageReceived;
        }

        void OnLogMessageReceived(string message, string stackTrace, LogType type) =>
            m_Entries.Add(new CapturedLog(type, message, stackTrace));
    }
}
