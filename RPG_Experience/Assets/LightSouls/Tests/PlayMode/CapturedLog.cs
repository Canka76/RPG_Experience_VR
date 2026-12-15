using UnityEngine;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>K12.6 – One console message recorded by <see cref="LogCapture"/>.</summary>
    public readonly struct CapturedLog
    {
        public CapturedLog(LogType type, string message, string stackTrace)
        {
            Type = type;
            Message = message ?? string.Empty;
            StackTrace = stackTrace ?? string.Empty;
        }

        public LogType Type { get; }

        public string Message { get; }

        public string StackTrace { get; }

        public override string ToString() => $"{Type}: {Message}";
    }
}
