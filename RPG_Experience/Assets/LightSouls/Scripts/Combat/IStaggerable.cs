namespace LightSouls.Combat
{
    /// <summary>An enemy that can be interrupted by a hit: it stops moving and attacking for a moment.</summary>
    public interface IStaggerable
    {
        /// <summary>
        /// Staggers for <paramref name="duration"/> seconds. Returns false when the enemy shrugs the hit off
        /// (dead, or a boss whose stagger is still on cooldown); callers then skip the knockback too.
        /// </summary>
        bool TryStagger(float duration);
    }
}
