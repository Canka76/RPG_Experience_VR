using LightSouls.Player;
using LightSouls.Potions;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>K5.2 – Restore effects act on a PlayerStats through IHealable / IManaUser.</summary>
    public class PotionEffectTests
    {
        GameObject m_Player;
        PlayerStats m_Stats;
        RestoreHealthEffect m_HealthEffect;
        RestoreManaEffect m_ManaEffect;

        [SetUp]
        public void SetUp()
        {
            m_Player = new GameObject("Player");
            m_Stats = m_Player.AddComponent<PlayerStats>();
            m_Stats.Configure(maxHealth: 100f, maxMana: 100f, health: 30f, mana: 20f);

            m_HealthEffect = ScriptableObject.CreateInstance<RestoreHealthEffect>();
            m_HealthEffect.Amount = 40f;
            m_ManaEffect = ScriptableObject.CreateInstance<RestoreManaEffect>();
            m_ManaEffect.Amount = 40f;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Player);
            Object.DestroyImmediate(m_HealthEffect);
            Object.DestroyImmediate(m_ManaEffect);
        }

        [Test]
        public void RestoreHealth_HealsDrinker()
        {
            Assert.IsTrue(m_HealthEffect.Apply(m_Player));
            Assert.AreEqual(70f, m_Stats.Health);
            Assert.AreEqual(20f, m_Stats.Mana);
        }

        [Test]
        public void RestoreHealth_ClampsToMaxHealth()
        {
            m_HealthEffect.Apply(m_Player);
            m_HealthEffect.Apply(m_Player);

            Assert.AreEqual(100f, m_Stats.Health);
        }

        [Test]
        public void RestoreMana_RestoresDrinkerMana()
        {
            Assert.IsTrue(m_ManaEffect.Apply(m_Player));
            Assert.AreEqual(60f, m_Stats.Mana);
            Assert.AreEqual(30f, m_Stats.Health);
        }

        [Test]
        public void Effects_FindStatsOnParentOfDrinker()
        {
            var head = new GameObject("Head");
            head.transform.SetParent(m_Player.transform);

            Assert.IsTrue(m_HealthEffect.Apply(head));
            Assert.AreEqual(70f, m_Stats.Health);
        }

        [Test]
        public void Effects_WithoutTarget_ReturnFalse()
        {
            var rock = new GameObject("Rock");
            try
            {
                Assert.IsFalse(m_HealthEffect.Apply(rock));
                Assert.IsFalse(m_ManaEffect.Apply(rock));
                Assert.IsFalse(m_HealthEffect.Apply(null));
            }
            finally
            {
                Object.DestroyImmediate(rock);
            }
        }

        [Test]
        public void Definition_AppliesAllEffects()
        {
            var definition = ScriptableObject.CreateInstance<PotionDefinition>();
            try
            {
                definition.Configure("Elixir", Color.magenta, m_HealthEffect, m_ManaEffect);

                Assert.AreEqual(2, definition.ApplyTo(m_Player));
                Assert.AreEqual(70f, m_Stats.Health);
                Assert.AreEqual(60f, m_Stats.Mana);
            }
            finally
            {
                Object.DestroyImmediate(definition);
            }
        }
    }
}
