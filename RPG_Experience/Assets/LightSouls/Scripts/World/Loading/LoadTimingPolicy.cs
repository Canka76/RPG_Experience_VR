using System;

namespace LightSouls.World.Loading
{
    /// <summary>What the loading screen should do this frame.</summary>
    public enum RevealDecision
    {
        /// <summary>Keep the loading screen up.</summary>
        Wait,

        /// <summary>Everything is ready and the panel was up long enough.</summary>
        Reveal,

        /// <summary>Waited too long: reveal anyway (and warn which check did not hold).</summary>
        RevealTimedOut,
    }

    /// <summary>
    /// Loading – When the loading screen may lift: never before <see cref="MinVisibleSeconds"/> since it appeared (a panel
    /// that flashes up for a few frames reads as a glitch), and at the latest <see cref="TimeoutSeconds"/> after the
    /// readiness phase began, even when a check never held (a slow device must not trap the player on a black screen).
    /// </summary>
    public readonly struct LoadTimingPolicy
    {
        public LoadTimingPolicy(float minVisibleSeconds, float timeoutSeconds)
        {
            MinVisibleSeconds = Math.Max(0f, minVisibleSeconds);
            TimeoutSeconds = Math.Max(0.01f, timeoutSeconds);
        }

        public float MinVisibleSeconds { get; }

        public float TimeoutSeconds { get; }

        /// <param name="allReady">Every readiness check holds this frame.</param>
        /// <param name="visibleSeconds">Seconds since the loading panel appeared.</param>
        /// <param name="waitingSeconds">Seconds since the readiness phase began (the scene is active).</param>
        public RevealDecision Decide(bool allReady, float visibleSeconds, float waitingSeconds)
        {
            if (allReady && visibleSeconds >= MinVisibleSeconds)
                return RevealDecision.Reveal;
            if (waitingSeconds >= TimeoutSeconds)
                return RevealDecision.RevealTimedOut;
            return RevealDecision.Wait;
        }
    }
}
