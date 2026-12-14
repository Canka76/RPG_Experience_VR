using System;
using System.Collections;
using System.Text.RegularExpressions;
using LightSouls.Player;
using LightSouls.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// K12.6 – Scene transition safety net (checklist section 7) in a running scene:
    /// a door pointing at a scene that is not in the build list refuses to start, says why, starts no fade and
    /// leaves no stuck "transition running" guard; and <see cref="PlayerStatsSnapshot"/> carries health, mana
    /// and the dead state from one live <see cref="PlayerStats"/> to the next scene's one.
    /// <para>
    /// A successful door transition is not automated: <c>CanLoad</c> requires the target in the build scene list,
    /// and no LightSouls scene is listed there yet.
    /// </para>
    /// </summary>
    public class SceneTransitionTests
    {
        Scene m_Scene;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Scene = PlayModeTestUtility.CreateFreshScene(nameof(SceneTransitionTests));
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // A wrongly started transition lives in DontDestroyOnLoad and would block every later TryStart.
            PlayModeTestUtility.DestroyAllLoaded<SceneTransitioner>();
            yield return PlayModeTestUtility.UnloadScene(m_Scene);
            m_Scene = default;
            yield return null; // OnDestroy of the destroyed transitioner / players
        }

        [UnityTest]
        public IEnumerator TryStart_SceneNotInBuildList_RefusesLogsErrorAndLeavesNoGuard()
        {
            var missingScene = "K12_6_MissingScene_" + Guid.NewGuid().ToString("N");
            var expectedError = new Regex(@"^\[SceneTransition\] Cannot load scene '" + Regex.Escape(missingScene) + "'");

            LogAssert.Expect(LogType.Error, expectedError);
            Assert.IsFalse(SceneTransitioner.TryStart(missingScene, null, new FadeSettings()), "TryStart accepted a scene that is not in the build list.");
            AssertNoTransitionRunning();

            yield return null;

            // A stuck IsRunning guard would make TryStart return false silently; logging the scene error again
            // proves the second call got past the guard.
            LogAssert.Expect(LogType.Error, expectedError);
            Assert.IsFalse(SceneTransitioner.TryStart(missingScene, null, new FadeSettings()));
            AssertNoTransitionRunning();
        }

        [UnityTest]
        public IEnumerator PlayerStatsSnapshot_CarriesHealthAndManaToTheNextScenesPlayer()
        {
            var workshopPlayer = CreatePlayer("Workshop Player");
            workshopPlayer.Configure(maxHealth: 120f, maxMana: 80f, health: 60f, mana: 30f);
            yield return null;

            var snapshot = PlayerStatsSnapshot.Capture(workshopPlayer);

            // Like a single-mode scene load: the old player is gone before the new one exists.
            Object.Destroy(workshopPlayer.gameObject);
            yield return null;
            Assert.IsTrue(PlayerStats.Instance == null, "PlayerStats.Instance still points at the destroyed player.");

            var dungeonPlayer = CreatePlayer("Dungeon Player");
            yield return null;
            Assert.AreEqual(dungeonPlayer.MaxHealth, dungeonPlayer.Health, "Precondition: the new player starts full.");

            var reportedHealth = float.NaN;
            var reportedMaxHealth = float.NaN;
            dungeonPlayer.HealthChanged.AddListener((current, max) =>
            {
                reportedHealth = current;
                reportedMaxHealth = max;
            });

            snapshot.ApplyTo(dungeonPlayer);

            Assert.AreEqual(120f, dungeonPlayer.MaxHealth);
            Assert.AreEqual(80f, dungeonPlayer.MaxMana);
            Assert.AreEqual(60f, dungeonPlayer.Health);
            Assert.AreEqual(30f, dungeonPlayer.Mana);
            Assert.IsFalse(dungeonPlayer.IsDead);
            Assert.AreEqual(60f, reportedHealth, "HealthChanged (health bar) was not told the restored health.");
            Assert.AreEqual(120f, reportedMaxHealth, "HealthChanged (health bar) was not told the restored max health.");
            Assert.IsTrue(PlayerStats.Instance == dungeonPlayer);
        }

        [UnityTest]
        public IEnumerator PlayerStatsSnapshot_CarriesTheDeadState()
        {
            var deadPlayer = CreatePlayer("Dead Player");
            deadPlayer.Configure(maxHealth: 100f, maxMana: 100f, health: 0f, mana: 50f);
            yield return null;
            Assert.IsTrue(deadPlayer.IsDead, "Precondition: 0 health means dead.");

            var snapshot = PlayerStatsSnapshot.Capture(deadPlayer);
            Object.Destroy(deadPlayer.gameObject);
            yield return null;

            var nextPlayer = CreatePlayer("Next Player");
            yield return null;
            snapshot.ApplyTo(nextPlayer);

            Assert.IsTrue(nextPlayer.IsDead, "A dead player came back alive through the scene change.");
            Assert.AreEqual(0f, nextPlayer.Health);
            Assert.AreEqual(50f, nextPlayer.Mana);
            Assert.AreEqual(0f, nextPlayer.Heal(10f), "A dead player must not be healed.");
        }

        static PlayerStats CreatePlayer(string name) => new GameObject(name).AddComponent<PlayerStats>();

        static void AssertNoTransitionRunning()
        {
            Assert.IsFalse(SceneTransitioner.IsRunning, "A refused transition left IsRunning set.");
            Assert.IsTrue(Object.FindAnyObjectByType<SceneTransitioner>() == null, "A refused transition still created a runner.");
            Assert.IsTrue(Object.FindAnyObjectByType<ScreenFader>() == null, "A refused transition still started a fade.");
        }
    }
}
