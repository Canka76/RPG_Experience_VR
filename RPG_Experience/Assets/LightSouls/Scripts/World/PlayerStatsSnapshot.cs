using System;
using LightSouls.Player;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Immutable copy of the player's health and mana, taken before a scene unloads
    /// and applied to the next scene's <see cref="PlayerStats"/> so the values carry over.
    /// Plain C# value type: no scene, asset or singleton needed, so it is unit-testable.
    /// </summary>
    public readonly struct PlayerStatsSnapshot
    {
        public PlayerStatsSnapshot(float maxHealth, float maxMana, float health, float mana)
        {
            MaxHealth = maxHealth;
            MaxMana = maxMana;
            Health = health;
            Mana = mana;
        }

        public float MaxHealth { get; }

        public float MaxMana { get; }

        public float Health { get; }

        public float Mana { get; }

        /// <summary>Copies the current values of <paramref name="stats"/>.</summary>
        public static PlayerStatsSnapshot Capture(PlayerStats stats)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            return new PlayerStatsSnapshot(stats.MaxHealth, stats.MaxMana, stats.Health, stats.Mana);
        }

        /// <summary>Writes the stored values into <paramref name="stats"/> (also restores the dead state when health is 0).</summary>
        public void ApplyTo(PlayerStats stats)
        {
            if (stats == null)
                throw new ArgumentNullException(nameof(stats));

            stats.Configure(MaxHealth, MaxMana, Health, Mana);
        }

        public override string ToString() => $"Health {Health}/{MaxHealth}, Mana {Mana}/{MaxMana}";
    }
}
