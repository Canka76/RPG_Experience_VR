using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.2 – Data of one potion type (health, mana, ...): name, liquid colour and the effects it applies.
    /// Designers create new potions as assets without touching code.
    /// </summary>
    [CreateAssetMenu(menuName = "LightSouls/Potions/Potion Definition", fileName = "Potion")]
    public class PotionDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Name shown to the player (UI, tooltips).")]
        string m_DisplayName = "Potion";

        [SerializeField, Tooltip("Colour of the liquid; also tints the consume effect.")]
        Color m_LiquidColor = Color.red;

        [SerializeField, Tooltip("Applied in order when the potion is drunk.")]
        List<PotionEffect> m_Effects = new List<PotionEffect>();

        public string DisplayName => m_DisplayName;
        public Color LiquidColor => m_LiquidColor;
        public IReadOnlyList<PotionEffect> Effects => m_Effects;

        /// <summary>Sets all values at once (editor asset builder, tests).</summary>
        public void Configure(string displayName, Color liquidColor, params PotionEffect[] effects)
        {
            m_DisplayName = displayName;
            m_LiquidColor = liquidColor;
            m_Effects = new List<PotionEffect>(effects);
        }

        /// <summary>Applies every effect to <paramref name="drinker"/>. Returns how many effects found a target.</summary>
        public int ApplyTo(GameObject drinker)
        {
            var applied = 0;
            foreach (var effect in m_Effects)
            {
                if (effect != null && effect.Apply(drinker))
                    applied++;
            }

            return applied;
        }
    }
}
