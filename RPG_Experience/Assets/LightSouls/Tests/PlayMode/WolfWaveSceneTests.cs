using System.Collections;
using System.Linq;
using LightSouls.Combat;
using LightSouls.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LightSouls.Tests.PlayMode
{
    public class WolfWaveSceneTests
    {
        const string k_ScenePath = "Assets/LightSouls/Scenes/WolfWaveTest.unity";
        Scene m_Scene;
        LogCapture m_Log;
        bool m_PreviousIgnoreFailingMessages;

        [UnityTest]
        public IEnumerator WolvesChaseAndAttack_AndEarlyKillsAdvanceWaves()
        {
#if UNITY_EDITOR
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(k_ScenePath),
                Is.Not.Null, "The standalone wolf test scene must be playable from the Project window.");
#endif
            m_PreviousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            m_Log = new LogCapture();
            yield return PlayModeTestUtility.LoadSceneAdditive(k_ScenePath);
            m_Scene = SceneManager.GetSceneByPath(k_ScenePath);
            var player = PlayModeTestUtility.FindAllInScene<PlayerStats>(m_Scene).Single();
            var victory = m_Scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Single(node => node.name == "Victory Message").gameObject;
            Assert.That(victory.activeSelf, Is.False);
            var first = LiveWolves().Single();
            var agent = first.GetComponent<NavMeshAgent>();
            var animator = first.GetComponentInChildren<Animator>();
            var start = first.transform.position;
            Assert.That(agent.isOnNavMesh, Is.True, "The spawned wolf must be on the baked floor.");
            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => InState(animator, "Run"), 2f);
            Assert.That(InState(animator, "Run"), Is.True, "Chasing must play the imported run animation.");
            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => player.Health < player.MaxHealth, 7f);
            Assert.That(player.Health, Is.LessThan(player.MaxHealth), "The wolf must hit the player without test input.");
            Assert.That(Vector3.Distance(first.transform.position, start), Is.GreaterThan(1f), "The wolf must chase, not attack from spawn.");
            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => InState(animator, "Attack"), 1f);
            Assert.That(InState(animator, "Attack"), Is.True, "The bite must play the imported attack animation.");

            var sword = m_Scene.GetRootGameObjects().Single(root => root.name == "Training Sword");
            var swordBody = sword.GetComponent<Rigidbody>();
            swordBody.useGravity = false;
            swordBody.isKinematic = false;
            var blade = sword.GetComponentsInChildren<BoxCollider>().Single(collider => collider.isTrigger);
            var hitbox = first.GetComponentInChildren<CapsuleCollider>();
            Vector3 bladeOffset = sword.transform.InverseTransformPoint(blade.bounds.center);
            swordBody.position = hitbox.bounds.center - bladeOffset - Vector3.right * (hitbox.bounds.extents.x + 0.5f);
            swordBody.rotation = Quaternion.identity;
            swordBody.linearVelocity = Vector3.right * 3f;
            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => first.CurrentHealth < first.MaxHealth, 1f);
            Assert.That(first.CurrentHealth, Is.LessThan(first.MaxHealth), "The training sword blade must damage the wolf through physics.");
            sword.SetActive(false);

            first.TakeDamage(first.MaxHealth);
            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => InState(animator, "Die"), 1f);
            Assert.That(InState(animator, "Die"), Is.True, "A defeated wolf must play the imported death animation.");

            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => LiveWolves().Length == 3, 2f);
            var second = LiveWolves();
            Assert.That(second, Has.Length.EqualTo(3));
            second[0].TakeDamage(second[0].MaxHealth);
            second[1].TakeDamage(second[1].MaxHealth);
            yield return null;
            Assert.That(LiveWolves(), Is.EqualTo(new[] { second[2] }), "A surviving wolf must keep the next wave from starting.");
            Assert.That(victory.activeSelf, Is.False, "A surviving wolf must keep victory hidden.");
            second[2].TakeDamage(second[2].MaxHealth);

            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => LiveWolves().Length == 5, 2f);
            var final = LiveWolves();
            Assert.That(final, Has.Length.EqualTo(5));
            foreach (var wolf in final)
                wolf.TakeDamage(wolf.MaxHealth);
            yield return null;
            yield return null;
            Assert.That(LiveWolves(), Is.Empty, "Clearing the final wave must not spawn another wave.");
            Assert.That(victory.activeSelf, Is.True, "The final kill must show victory.");
        }

        [UnityTest]
        public IEnumerator TimeoutAddsWolves_AndSurvivorsStillCountTowardVictory()
        {
            m_PreviousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            m_Log = new LogCapture();
            yield return PlayModeTestUtility.LoadSceneAdditive(k_ScenePath);
            m_Scene = SceneManager.GetSceneByPath(k_ScenePath);
            var first = LiveWolves().Single();
            float previousTimeScale = Time.timeScale;
            float start = Time.time;
            try
            {
                Time.timeScale = 30f;
                yield return new WaitForSeconds(43f);
                Assert.That(LiveWolves(), Is.EqualTo(new[] { first }), "The timer must not advance the wave early.");
                yield return PlayModeTestUtility.WaitUntilOrTimeout(() => LiveWolves().Length == 4, 4f);
                Assert.That(LiveWolves(), Has.Length.EqualTo(4), $"Wave two should have spawned by {Time.time - start:F1} seconds.");
                Assert.That(LiveWolves(), Does.Contain(first), "A timeout must not remove survivors.");

                foreach (var wolf in LiveWolves().Where(wolf => wolf != first))
                    wolf.TakeDamage(wolf.MaxHealth);
                yield return PlayModeTestUtility.WaitUntilOrTimeout(() => LiveWolves().Length == 6, 2f);
                Assert.That(LiveWolves(), Has.Length.EqualTo(6), "Clearing wave two should start wave three despite a survivor from wave one.");
                foreach (var wolf in LiveWolves().Where(wolf => wolf != first))
                    wolf.TakeDamage(wolf.MaxHealth);

                var victory = m_Scene.GetRootGameObjects().Single(root => root.name == "Victory Message");
                yield return null;
                Assert.That(victory.activeSelf, Is.False, "An earlier wave's survivor must prevent victory.");
                first.TakeDamage(first.MaxHealth);
                yield return PlayModeTestUtility.WaitUntilOrTimeout(() => victory.activeSelf, 2f);
                Assert.That(victory.activeSelf, Is.True);
            }
            finally
            {
                Time.timeScale = previousTimeScale;
            }
        }

        static bool InState(Animator animator, string state) =>
            animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer." + state) ||
            (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("Base Layer." + state));

        EnemyAI[] LiveWolves() => PlayModeTestUtility.FindAllInScene<EnemyAI>(m_Scene)
            .Where(wolf => wolf.isActiveAndEnabled && !wolf.IsDead).ToArray();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                yield return PlayModeTestUtility.UnloadScene(m_Scene);
            }
            finally
            {
                if (m_Log != null)
                    LogAssert.ignoreFailingMessages = m_PreviousIgnoreFailingMessages;
                m_Log?.Dispose();
            }
            if (m_Log != null)
                Assert.That(m_Log.Entries.Where(HeadsetlessLogPolicy.IsUnexpected), Is.Empty);
        }
    }
}
