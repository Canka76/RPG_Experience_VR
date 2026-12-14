using LightSouls.Player;
using LightSouls.Potions;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>K5.2 – A potion bottle is consumed exactly once.</summary>
    public class PotionBottleTests
    {
        GameObject m_Player;
        PlayerStats m_Stats;
        GameObject m_BottleObject;
        PotionBottle m_Bottle;
        PotionDefinition m_Definition;
        RestoreHealthEffect m_Effect;

        [SetUp]
        public void SetUp()
        {
            m_Player = new GameObject("Player");
            m_Stats = m_Player.AddComponent<PlayerStats>();
            m_Stats.Configure(maxHealth: 100f, maxMana: 100f, health: 10f, mana: 100f);

            m_Effect = ScriptableObject.CreateInstance<RestoreHealthEffect>();
            m_Effect.Amount = 40f;
            m_Definition = ScriptableObject.CreateInstance<PotionDefinition>();
            m_Definition.Configure("Health Potion", Color.red, m_Effect);

            m_BottleObject = new GameObject("Bottle");
            m_Bottle = m_BottleObject.AddComponent<PotionBottle>();
            m_Bottle.Definition = m_Definition;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_BottleObject);
            Object.DestroyImmediate(m_Player);
            Object.DestroyImmediate(m_Definition);
            Object.DestroyImmediate(m_Effect);
        }

        [Test]
        public void Consume_AppliesEffectsAndMarksSpent()
        {
            Assert.IsTrue(m_Bottle.Consume(m_Player));

            Assert.IsTrue(m_Bottle.IsSpent);
            Assert.AreEqual(50f, m_Stats.Health);
        }

        [Test]
        public void Consume_OnlyWorksOnce()
        {
            var consumedCount = 0;
            m_Bottle.Consumed.AddListener(_ => consumedCount++);

            m_Bottle.Consume(m_Player);
            Assert.IsFalse(m_Bottle.Consume(m_Player));

            Assert.AreEqual(1, consumedCount);
            Assert.AreEqual(50f, m_Stats.Health);
        }

        [Test]
        public void Consume_AtFullHealth_StillConsumesBottle()
        {
            m_Stats.Configure(maxHealth: 100f, maxMana: 100f, health: 100f, mana: 100f);

            Assert.IsTrue(m_Bottle.Consume(m_Player));
            Assert.IsTrue(m_Bottle.IsSpent);
        }

        [Test]
        public void Consume_WithoutDrinker_DoesNothing()
        {
            Assert.IsFalse(m_Bottle.Consume(null));
            Assert.IsFalse(m_Bottle.IsSpent);
        }
    }
}
