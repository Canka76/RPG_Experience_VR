namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – One condition the freshly activated scene must meet before the loading screen lifts (textures streamed,
    /// shaders warmed, frame time steady, …). <see cref="LoadReadinessGate"/> asks every check once per frame, in parallel,
    /// and reveals the scene when all of them hold at the same time.
    /// </summary>
    public interface ILoadReadinessCheck
    {
        /// <summary>Short name for the log line ("frame stability").</summary>
        string Name { get; }

        /// <summary>0–1 for the progress bar; 1 once the condition holds.</summary>
        float Progress { get; }

        /// <summary>
        /// What the check is waiting for, for the timeout warning ("6/10 frames under 20.8 ms").
        /// </summary>
        string Status { get; }

        /// <summary>Called once when the scene is active and the readiness phase starts.</summary>
        void Begin();

        /// <summary>
        /// Called once per frame with the unscaled frame time; returns true while the condition holds. A check may drop
        /// back to false (a frame spike resets the stability count).
        /// </summary>
        bool Evaluate(float unscaledDeltaTime);
    }
}
