using System;

namespace LightSouls.Combat
{
    /// <summary>Health of an enemy as the hit feedback (flash, flinch, health bar, damage numbers) reads it.</summary>
    public interface IEnemyHealth
    {
        bool IsDead { get; }
        float CurrentHealth { get; }
        float MaxHealth { get; }

        /// <summary>Raised after every hit that took health, the lethal one included, with the damage applied.</summary>
        event Action<float> Damaged;
    }
}
