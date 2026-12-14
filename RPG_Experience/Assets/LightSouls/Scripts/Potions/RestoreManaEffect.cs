using LightSouls.Player;
using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>K5.2 – Instantly restores mana on the drinker's <see cref="IManaUser"/> (mana potion).</summary>
    [CreateAssetMenu(menuName = "LightSouls/Potions/Effects/Restore Mana", fileName = "RestoreMana")]
    public class RestoreManaEffect : PotionEffect
    {
        [SerializeField, Min(0f), Tooltip("Mana restored when the potion is drunk (clamped to max mana).")]
        float m_Amount = 40f;

        public float Amount
        {
            get => m_Amount;
            set => m_Amount = Mathf.Max(0f, value);
        }

        public override bool Apply(GameObject drinker)
        {
            var manaUser = FindOnDrinker<IManaUser>(drinker);
            if (manaUser == null)
                return false;

            manaUser.RestoreMana(m_Amount);
            return true;
        }
    }
}
