using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.2 – One thing a potion does to whoever drinks it. New potion behaviour = new subclass asset
    /// (open/closed): <see cref="PotionDefinition"/> just runs its list of effects.
    /// Effects find their target through interfaces (<c>IHealable</c>, <c>IManaUser</c>), never a concrete player class.
    /// </summary>
    public abstract class PotionEffect : ScriptableObject
    {
        /// <summary>
        /// Applies the effect to <paramref name="drinker"/> (searched on the object, its parents and children).
        /// Returns false when the drinker has nothing this effect can act on.
        /// </summary>
        public abstract bool Apply(GameObject drinker);

        /// <summary>Finds a component/interface on the drinker, its parents or its children; null if missing.</summary>
        protected static T FindOnDrinker<T>(GameObject drinker) where T : class
        {
            if (drinker == null)
                return null;

            var target = drinker.GetComponentInParent<T>();
            if (IsMissing(target))
                target = drinker.GetComponentInChildren<T>();

            return IsMissing(target) ? null : target;
        }

        // Unity can return "fake null" objects; compare through UnityEngine.Object to be safe.
        static bool IsMissing(object component) =>
            component == null || (component is Object unityObject && unityObject == null);
    }
}
