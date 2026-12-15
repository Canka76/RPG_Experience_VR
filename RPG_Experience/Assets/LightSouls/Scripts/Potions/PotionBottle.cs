using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.2 – A single-use potion bottle: applies its <see cref="PotionDefinition"/> to the drinker exactly once
    /// and raises <see cref="Consumed"/>. It knows nothing about XR, FX or despawning – those are separate
    /// components listening to <see cref="Consumed"/> (<see cref="PotionDrinkDetector"/> calls <see cref="Consume"/>,
    /// <see cref="PotionConsumeFeedback"/> plays FX, <see cref="SpentPotionDespawner"/> removes the empty bottle).
    /// </summary>
    [DisallowMultipleComponent]
    public class PotionBottle : MonoBehaviour
    {
        [System.Serializable]
        public class ConsumedEvent : UnityEvent<PotionBottle> { }

        [SerializeField, Tooltip("What this bottle contains.")]
        PotionDefinition m_Definition;

        [SerializeField, Tooltip("Raised once when the potion has been drunk.")]
        ConsumedEvent m_Consumed = new ConsumedEvent();

        public PotionDefinition Definition
        {
            get => m_Definition;
            set => m_Definition = value;
        }

        /// <summary>True after the potion has been drunk; a spent bottle can never be consumed again.</summary>
        public bool IsSpent { get; private set; }

        /// <summary>Raised once with this bottle after its effects were applied.</summary>
        public ConsumedEvent Consumed => m_Consumed;

        /// <summary>
        /// Drinks the potion: applies all effects to <paramref name="drinker"/> and raises <see cref="Consumed"/>.
        /// Returns false (and does nothing) if the bottle is already spent, empty or there is no drinker.
        /// The bottle is consumed even if a stat is already full.
        /// </summary>
        public bool Consume(GameObject drinker)
        {
            if (IsSpent || drinker == null)
                return false;

            if (m_Definition == null)
            {
                Debug.LogWarning($"[PotionBottle] '{name}' has no PotionDefinition and cannot be consumed.", this);
                return false;
            }

            IsSpent = true;
            m_Definition.ApplyTo(drinker);
            m_Consumed.Invoke(this);
            return true;
        }
    }
}
