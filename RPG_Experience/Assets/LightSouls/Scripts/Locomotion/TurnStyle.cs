namespace LightSouls.Locomotion
{
    /// <summary>How the right thumbstick turns the player.</summary>
    public enum TurnStyle
    {
        /// <summary>Turns in fixed steps (the most comfortable for most players).</summary>
        Snap,
        /// <summary>Turns smoothly while the stick is held.</summary>
        Continuous,
    }
}
