namespace LightSouls.Player
{
    /// <summary>Something that can be hurt (player, training dummy, enemies).</summary>
    public interface IDamageable
    {
        bool IsDead { get; }

        /// <summary>Returns the damage actually applied.</summary>
        float TakeDamage(float amount);
    }
}
