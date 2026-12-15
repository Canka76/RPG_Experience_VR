using LightSouls.Player;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    public class PlayerStatsTests
    {
        GameObject m_Player;
        PlayerStats m_Stats;

        [SetUp]
        public void SetUp()
        {
            m_Player = new GameObject("Player");
            m_Stats = m_Player.AddComponent<PlayerStats>();
            m_Stats.Configure(maxHealth: 100f, maxMana: 50f, health: 100f, mana: 50f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Player);

        [Test]
        public void TakeDamage_ReducesHealth()
        {
            var applied = m_Stats.TakeDamage(30f);

            Assert.AreEqual(30f, applied);
            Assert.AreEqual(70f, m_Stats.Health);
        }

        [Test]
        public void LethalDamage_KillsPlayerAndRaisesDiedOnce()
        {
            var deathCount = 0;
            m_Stats.Died.AddListener(() => deathCount++);

            m_Stats.TakeDamage(500f);
            m_Stats.TakeDamage(10f);

            Assert.IsTrue(m_Stats.IsDead);
            Assert.AreEqual(0f, m_Stats.Health);
            Assert.AreEqual(1, deathCount);
        }

        [Test]
        public void DeadPlayer_CannotBeHealed()
        {
            m_Stats.TakeDamage(500f);

            Assert.AreEqual(0f, m_Stats.Heal(50f));
        }

        [Test]
        public void TrySpendMana_FailsWhenNotEnoughMana()
        {
            Assert.IsTrue(m_Stats.TrySpendMana(40f));
            Assert.IsFalse(m_Stats.TrySpendMana(20f));
            Assert.AreEqual(10f, m_Stats.Mana);
        }

        [Test]
        public void Revive_RestoresFullHealthAndMana()
        {
            m_Stats.TrySpendMana(50f);
            m_Stats.TakeDamage(500f);

            m_Stats.Revive();

            Assert.IsFalse(m_Stats.IsDead);
            Assert.AreEqual(100f, m_Stats.Health);
            Assert.AreEqual(50f, m_Stats.Mana);
        }

        [Test]
        public void ZeroDamage_OnZeroStartPool_DoesNotRaiseDied()
        {
            var deathCount = 0;
            m_Stats.Died.AddListener(() => deathCount++);
            m_Stats.Configure(maxHealth: 100f, maxMana: 50f, health: 0f, mana: 50f);

            var applied = m_Stats.TakeDamage(0f);

            Assert.IsTrue(m_Stats.IsDead);
            Assert.AreEqual(0f, applied);
            Assert.AreEqual(0, deathCount);
        }
    }
}
