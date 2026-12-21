using System;

namespace LightSouls.Combat
{
    /// <summary>
    /// Read-only health of an enemy or target, with an event per damaging hit. Hit reactions and health bars depend on
    /// this instead of a concrete AI, so wolves, goblins and bosses share them.
    /// </summary>
    public interface IHealthSource
    {
        float CurrentHealth { get; }
        float MaxHealth { get; }
        bool IsDead { get; }

        /// <summary>Raised after every hit that removed health, with the amount removed (the killing hit too).</summary>
        event Action<float> DamageTaken;
    }
}
