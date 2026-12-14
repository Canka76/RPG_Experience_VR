namespace LightSouls.Potions
{
    /// <summary>
    /// K5.1 – Counts how long the drinking gesture has been held without interruption,
    /// so a bottle merely swung past the mouth is not consumed. Plain C# for unit tests.
    /// </summary>
    public class DrinkHoldTimer
    {
        /// <summary>Seconds the gesture has been held so far.</summary>
        public float Elapsed { get; private set; }

        /// <summary>
        /// Advances the timer while <paramref name="gestureActive"/> is true and resets it otherwise.
        /// Returns true once the gesture has been held for <paramref name="requiredDuration"/> seconds.
        /// </summary>
        public bool Tick(bool gestureActive, float deltaTime, float requiredDuration)
        {
            if (!gestureActive)
            {
                Reset();
                return false;
            }

            Elapsed += deltaTime;
            return Elapsed >= requiredDuration;
        }

        public void Reset() => Elapsed = 0f;
    }
}
