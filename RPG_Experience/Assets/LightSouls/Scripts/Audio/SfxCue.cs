namespace LightSouls.Audio
{
    /// <summary>
    /// Every gameplay sound the <see cref="SfxPlayer"/> can raise. The values are stored in assets
    /// (<see cref="SfxLibrary"/>, component fields): append new cues, never renumber.
    /// </summary>
    public enum SfxCue
    {
        None = 0,
        SwordSwing = 1,
        SwordHit = 2,
        RuneSuccess = 3,
        FireballCast = 4,
        FireballImpact = 5,
        PlayerHurt = 6,
    }
}
