using LightSouls.EditorTools;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>G3 – Unit tests for <see cref="VillageMaterialRules"/>.</summary>
    public class VillageMaterialRulesTests
    {
        [TestCase("MI_Branch_Pine_Short", true)]
        [TestCase("M_Branch_01", true)]
        [TestCase("branch_small", true)]
        [TestCase("MI_Wood_Planks_004", false)]
        [TestCase(null, false)]
        public void IsBranchMaterial_MatchesBranchSubstring(string name, bool expected)
        {
            Assert.AreEqual(expected, VillageMaterialRules.IsBranchMaterial(name));
        }

        [TestCase("M_Lantern_01", true)]
        [TestCase("M_Ember_Forge", true)]
        [TestCase("M_Crystal_Blue", true)]
        [TestCase("M_Brew_Green", true)]
        [TestCase("M_Potion_Red", true)]
        [TestCase("MI_Wood_Planks_004", false)]
        [TestCase("Lantern_WithoutPrefix", false)]
        [TestCase("", false)]
        public void IsEmissiveMaterial_MatchesKnownPrefixes(string name, bool expected)
        {
            Assert.AreEqual(expected, VillageMaterialRules.IsEmissiveMaterial(name));
        }

        [TestCase("M_Potion_0", true)]
        [TestCase("M_Brew", true)]
        [TestCase("M_LanternGlass", false)]
        [TestCase("M_Ember", false)]
        public void IsPotionOrBrewMaterial_SeparatesPotionsFromFlickerLights(string name, bool expected)
        {
            Assert.AreEqual(expected, VillageMaterialRules.IsPotionOrBrewMaterial(name));
        }
    }
}
