namespace LightSouls.Player
{
    /// <summary>Something that owns a mana pool (restored by mana potions, spent by spells).</summary>
    public interface IManaUser
    {
        float Mana { get; }

        /// <summary>Returns the mana actually restored.</summary>
        float RestoreMana(float amount);

        /// <summary>Spends exactly <paramref name="amount"/> if available, otherwise nothing.</summary>
        bool TrySpendMana(float amount);
    }
}
