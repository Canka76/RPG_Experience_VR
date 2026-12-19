using LightSouls.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>Minions – Projectile friendly-fire filter and wave row layout.</summary>
    public class MinionCombatTests
    {
        GameObject m_Launcher;
        GameObject m_OtherEnemy;
        GameObject m_Player;

        [SetUp]
        public void SetUp()
        {
            m_Launcher = new GameObject("Launcher");
            m_Launcher.AddComponent<EnemyAI>();
            new GameObject("Hand", typeof(BoxCollider)).transform.SetParent(m_Launcher.transform);
            m_OtherEnemy = new GameObject("OtherMinion", typeof(BoxCollider));
            m_OtherEnemy.AddComponent<EnemyAI>();
            m_Player = new GameObject("Player", typeof(BoxCollider));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Launcher);
            Object.DestroyImmediate(m_OtherEnemy);
            Object.DestroyImmediate(m_Player);
        }

        [Test]
        public void Projectile_IgnoresItsLauncher()
        {
            var hand = m_Launcher.GetComponentInChildren<BoxCollider>();
            Assert.IsTrue(ProjectileHitFilter.ShouldIgnore(hand, m_Launcher.transform));
        }

        [Test]
        public void Projectile_IgnoresOtherEnemies()
        {
            Assert.IsTrue(ProjectileHitFilter.ShouldIgnore(m_OtherEnemy.GetComponent<Collider>(), m_Launcher.transform));
        }

        [Test]
        public void Projectile_HitsThePlayer()
        {
            Assert.IsFalse(ProjectileHitFilter.ShouldIgnore(m_Player.GetComponent<Collider>(), m_Launcher.transform));
        }

        [Test]
        public void RowOffsets_AreCentredAndSpaced()
        {
            CollectionAssert.AreEqual(new[] { -1.2f, 0f, 1.2f }, MinionFormation.RowOffsets(3, 1.2f));
            CollectionAssert.AreEqual(new[] { -0.5f, 0.5f }, MinionFormation.RowOffsets(2, 1f));
        }

        [Test]
        public void RowOffsets_EmptyForNoMinions()
        {
            Assert.IsEmpty(MinionFormation.RowOffsets(0, 1f));
        }
    }
}
