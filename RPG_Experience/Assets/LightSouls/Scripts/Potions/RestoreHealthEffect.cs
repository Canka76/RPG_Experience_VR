using LightSouls.Player;
using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>K5.2 – Instantly restores health on the drinker's <see cref="IHealable"/> (health potion).</summary>
    [CreateAssetMenu(menuName = "LightSouls/Potions/Effects/Restore Health", fileName = "RestoreHealth")]
    public class RestoreHealthEffect : PotionEffect
    {
        [SerializeField, Min(0f), Tooltip("Health restored when the potion is drunk (clamped to max health).")]
        float m_Amount = 40f;

        public float Amount
        {
            get => m_Amount;
            set => m_Amount = Mathf.Max(0f, value);
        }

        public override bool Apply(GameObject drinker)
        {
            var healable = FindOnDrinker<IHealable>(drinker);
            if (healable == null)
                return false;

            healable.Heal(m_Amount);
            return true;
        }
    }
}
