using System.Collections;
using LightSouls.Player;
using LightSouls.Spells;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// Staff attacks in a running scene: the big fireball's explosion damages every target in its radius but never the
    /// player, and the basic bolt flies along the staff's pointing direction and hits only what it touches.
    /// </summary>
    public class StaffAttackPlayTests
    {
        UnityEngine.SceneManagement.Scene m_Scene;
        GameObject m_Player;
        PlayerStats m_Stats;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Scene = PlayModeTestUtility.CreateFreshScene(nameof(StaffAttackPlayTests));
            m_Player = new GameObject("Player");
            m_Player.AddComponent<CapsuleCollider>();
            m_Stats = m_Player.AddComponent<PlayerStats>();
            m_Stats.Configure(maxHealth: 100f, maxMana: 100f, health: 100f, mana: 100f);
            yield return null;
        }

        [Test]
        public void FireballExplosionHitsTargetsInRadiusButNeverThePlayer()
        {
            var near = Target("Near", new Vector3(1f, 0f, 0f));
            var far = Target("Far", new Vector3(10f, 0f, 0f));
            var fireball = Projectile(explosionRadius: 4f, explosionDamage: 40f);
            Physics.SyncTransforms();

            fireball.Explode(Vector3.zero);   // the player stands right in the blast

            Assert.That(near.CurrentHealth, Is.LessThan(near.MaxHealth), "A target inside the radius must take damage.");
            Assert.That(far.CurrentHealth, Is.EqualTo(far.MaxHealth), "A target outside the radius must not.");
            Assert.That(m_Stats.Health, Is.EqualTo(100f), "The player's own fireball must never hurt the player.");
        }

        [UnityTest]
        public IEnumerator BoltFliesWhereTheStaffPointsAndHitsTheTarget()
        {
            var ahead = Target("Ahead", new Vector3(0f, 0f, 4f));
            var aside = Target("Aside", new Vector3(3f, 0f, 0f));
            var bolt = Projectile(explosionRadius: 0f, explosionDamage: 0f);
            bolt.transform.position = new Vector3(0f, 0f, 1f);
            bolt.Launch(Vector3.forward);

            for (var i = 0; i < 120 && ahead.CurrentHealth >= ahead.MaxHealth; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(ahead.CurrentHealth, Is.LessThan(ahead.MaxHealth), "The bolt did not hit the target it was aimed at.");
            Assert.That(aside.CurrentHealth, Is.EqualTo(aside.MaxHealth));
            Assert.That(m_Stats.Health, Is.EqualTo(100f));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return PlayModeTestUtility.UnloadScene(m_Scene);   // the bursts and flashes live in this scene too
            m_Scene = default;
        }

        static DamageableTarget Target(string name, Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = position;
            return go.AddComponent<DamageableTarget>();
        }

        static FireballProjectile Projectile(float explosionRadius, float explosionDamage)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.localScale = Vector3.one * 0.2f;
            go.SetActive(false);
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var projectile = go.AddComponent<FireballProjectile>();
#if UNITY_EDITOR
            var so = new UnityEditor.SerializedObject(projectile);
            so.FindProperty("explosionRadius").floatValue = explosionRadius;
            so.FindProperty("explosionDamage").floatValue = explosionDamage;
            so.FindProperty("speed").floatValue = 20f;
            so.ApplyModifiedPropertiesWithoutUndo();
#endif
            go.SetActive(true);
            return projectile;
        }
    }
}
