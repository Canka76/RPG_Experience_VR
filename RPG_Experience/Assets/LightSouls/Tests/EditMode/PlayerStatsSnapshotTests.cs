using System;
using LightSouls.Player;
using LightSouls.World;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LightSouls.Tests
{
    /// <summary>K12.1 – Player stats survive a scene change: capture → apply round trip.</summary>
    public class PlayerStatsSnapshotTests
    {
        GameObject m_OldScenePlayer;
        GameObject m_NewScenePlayer;
        PlayerStats m_OldStats;
        PlayerStats m_NewStats;

        [SetUp]
        public void SetUp()
        {
            m_OldScenePlayer = new GameObject("Workshop Player");
            m_OldStats = m_OldScenePlayer.AddComponent<PlayerStats>();
            m_OldStats.Configure(maxHealth: 120f, maxMana: 80f, health: 120f, mana: 80f);

            m_NewScenePlayer = new GameObject("Dungeon Player");
            m_NewStats = m_NewScenePlayer.AddComponent<PlayerStats>();
            m_NewStats.Configure(maxHealth: 100f, maxMana: 100f, health: 100f, mana: 100f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_OldScenePlayer);
            Object.DestroyImmediate(m_NewScenePlayer);
        }

        [Test]
        public void CaptureThenApply_CopiesAllValues()
        {
            m_OldStats.TakeDamage(45.5f);
            m_OldStats.TrySpendMana(30f);

            PlayerStatsSnapshot.Capture(m_OldStats).ApplyTo(m_NewStats);

            Assert.AreEqual(120f, m_NewStats.MaxHealth);
            Assert.AreEqual(80f, m_NewStats.MaxMana);
            Assert.AreEqual(74.5f, m_NewStats.Health, 0.0001f);
            Assert.AreEqual(50f, m_NewStats.Mana, 0.0001f);
            Assert.IsFalse(m_NewStats.IsDead);
        }

        [Test]
        public void Snapshot_IsNotAffectedByLaterChanges()
        {
            var snapshot = PlayerStatsSnapshot.Capture(m_OldStats);

            m_OldStats.TakeDamage(50f);
            snapshot.ApplyTo(m_NewStats);

            Assert.AreEqual(120f, m_NewStats.Health);
        }

        [Test]
        public void CaptureThenApply_DeadPlayerStaysDead()
        {
            m_OldStats.TakeDamage(500f);

            PlayerStatsSnapshot.Capture(m_OldStats).ApplyTo(m_NewStats);

            Assert.AreEqual(0f, m_NewStats.Health);
            Assert.IsTrue(m_NewStats.IsDead);
        }

        [Test]
        public void NullStats_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => PlayerStatsSnapshot.Capture(null));
            Assert.Throws<ArgumentNullException>(() => new PlayerStatsSnapshot(1f, 1f, 1f, 1f).ApplyTo(null));
        }
    }
}
