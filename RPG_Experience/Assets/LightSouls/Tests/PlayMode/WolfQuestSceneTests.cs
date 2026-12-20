using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using LightSouls.Combat;
using LightSouls.Dialogue;
using LightSouls.Interaction;
using LightSouls.Player;
using LightSouls.Quest;
using LightSouls.Spells;
using LightSouls.World;
using NUnit.Framework;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Tests.PlayMode
{
    public sealed class WolfQuestSceneTests
    {
        LogCapture m_Log;
        bool m_PreviousIgnoreFailingMessages;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            typeof(WolfQuestRun).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            m_PreviousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            m_Log = new LogCapture();
            // The real door uses a single-mode load; preserve the Unity Test Framework coroutine owner.
            UnityEngine.Object.DontDestroyOnLoad(GameObject.Find("Code-based tests runner"));
            Assert.That(SceneUtility.GetScenePathByBuildIndex(0), Does.EndWith("/Hub.unity"));
            yield return Load("Hub");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                PlayModeTestUtility.DestroyAllLoaded<SceneTransitioner>();
                yield return null;
                var previous = SceneManager.GetActiveScene();
                PlayModeTestUtility.CreateFreshScene(nameof(WolfQuestSceneTests));
                yield return PlayModeTestUtility.UnloadScene(previous);
                typeof(WolfQuestRun).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            }
            finally
            {
                m_Log?.Dispose();
                LogAssert.ignoreFailingMessages = m_PreviousIgnoreFailingMessages;
            }
            if (m_Log != null)
                Assert.That(m_Log.Entries.Where(HeadsetlessLogPolicy.IsUnexpected), Is.Empty);
        }

        [UnityTest]
        public IEnumerator WolfLoopUsesOnlyAcquiredGearAndTurnsInOnce()
        {
            var hubDoor = Find<SceneTransitionDoor>();
            MoveViewerInto(hubDoor);
            yield return null;
            yield return null;
            Assert.That(SceneTransitioner.IsRunning, Is.False, "The wolf route was available before acceptance.");
            MoveViewerToNpc();
            yield return null;
            FinishConversation();
            Assert.That(hubDoor.IsOpen, Is.False, "Accepting the quest should only unlock the rack.");
            MoveViewerInto(hubDoor);
            yield return null;
            yield return null;
            Assert.That(SceneTransitioner.IsRunning, Is.False, "The wolf route was available before a weapon was acquired.");

            AcquireSword();
            Assert.That(hubDoor.IsOpen, Is.True);
            Assert.That(SceneTransitioner.IsRunning, Is.True, "Acquiring a weapon while already in the door should start the transition.");
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "WolfArena" && !SceneTransitioner.IsRunning,
                "The first weapon did not let the player through the wolf door.");
            Assert.That(GearIds(), Is.EqualTo(new[] { "sword" }));

            var arenaDoor = Find<SceneTransitionDoor>();
            MoveViewerInto(arenaDoor);
            yield return null;
            yield return null;
            Assert.That(SceneTransitioner.IsRunning, Is.False, "The return route was available before victory.");
            Assert.That(arenaDoor.IsOpen, Is.False);
            Viewer().position += Vector3.up * 10f;
            for (var waveSize = 1; waveSize <= 5; waveSize += 2)
            {
                var expected = waveSize;
                yield return WaitFor(() => Wolves().Length == expected, $"Wolf wave of {expected} did not spawn.");
                foreach (var wolf in Wolves())
                    wolf.TakeDamage(wolf.MaxHealth);
                yield return null;
            }
            yield return WaitFor(() => arenaDoor.IsOpen, "The return route did not open after the last wolf died.");
            Assert.That(WolfQuestRun.Stage, Is.EqualTo(WolfQuestStage.Cleared));
            yield return EnterDoor(arenaDoor, "Hub");
            Assert.That(GearIds(), Is.EquivalentTo(new[] { "sword", "staff" }));
            var rewards = 0;
            Find<HubQuestGiver>().TurnedIn.AddListener(() => rewards++);
            FinishConversation();
            FinishConversation();
            Assert.That(rewards, Is.EqualTo(1));
            Assert.That(WolfQuestRun.Stage, Is.EqualTo(WolfQuestStage.TurnedIn));
            yield return EnterDoor(Find<SceneTransitionDoor>(), "WolfArena");
            Assert.That(Find<SceneTransitionDoor>().IsOpen, Is.True);
            Assert.That(Wolves(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator DeathRetriesWithoutAcceptingStaleClear()
        {
            FinishConversation();
            AcquireSword();
            yield return EnterDoor(Find<SceneTransitionDoor>(), "WolfArena");
            Assert.That(Wolves(), Is.Empty, "The first wave spawned before the player could prepare.");
            yield return WaitFor(() => Wolves().Length == 1, "The first wave did not spawn after preparation.");
            var stats = Find<PlayerStats>();
            var maxHealth = stats.MaxHealth;
            var maxMana = stats.MaxMana;
            var door = Find<SceneTransitionDoor>();
            var encounter = Find<WaveEncounter>();
            var handle = SceneManager.GetActiveScene().handle;
            Assert.That(stats.TrySpendMana(10f), Is.True);
            stats.TakeDamage(stats.Health);
            encounter.Completed.Invoke();
            Assert.That(door.IsOpen, Is.False, "A stale clear opened the return door during retry.");
            Assert.That(WolfQuestRun.Stage, Is.EqualTo(WolfQuestStage.Active));
            yield return WaitFor(() => SceneManager.GetActiveScene().handle != handle && !SceneTransitioner.IsRunning,
                "Death did not restart the arena.");
            var revived = Find<PlayerStats>();
            Assert.That(revived.IsDead, Is.False);
            Assert.That(revived.Health, Is.EqualTo(maxHealth));
            Assert.That(revived.Mana, Is.EqualTo(maxMana));
            Assert.That(revived.MaxHealth, Is.EqualTo(maxHealth));
            Assert.That(revived.MaxMana, Is.EqualTo(maxMana));
            Assert.That(GearIds(), Is.EqualTo(new[] { "sword" }));
            Assert.That(Wolves(), Is.Empty, "The retry skipped preparation.");
            yield return WaitFor(() => Wolves().Length == 1, "The first wave did not spawn after retry preparation.");
        }

        [UnityTest]
        public IEnumerator AcquiredStaffCastsADamagingFireballUsingPlayerMana()
        {
            FinishConversation();
            var hubDoor = Find<SceneTransitionDoor>();
            Assert.That(hubDoor.IsOpen, Is.False);
            AcquireGear("staff");
            Assert.That(hubDoor.IsOpen, Is.True, "The staff alone must be enough to open the wolf route.");
            yield return EnterDoor(hubDoor, "WolfArena");
            var staff = Find<QuestGearPickup>();
            Assert.That(staff.Id, Is.EqualTo("staff"));
            Assert.That(staff.GetComponent<SpellGestureInput>().IsConfigured, Is.True);
            yield return WaitFor(() => Wolves().Length == 1, "The first wave did not spawn after preparation.");
            var wolf = Wolves().Single();
            var target = wolf.GetComponentInChildren<CapsuleCollider>().bounds.center;
            staff.transform.SetPositionAndRotation(target + Vector3.back * 2f, Quaternion.identity);
            Physics.SyncTransforms();
            var stats = Find<PlayerStats>();
            var mana = stats.Mana;
            var health = wolf.CurrentHealth;
            Assert.That(staff.GetComponent<UnistrokeRuneRecognizer>().Submit2D(RuneExampleStrokes.Create(0), out _, out _), Is.True);
            Assert.That(stats.Mana, Is.LessThan(mana), "The staff must spend the running player's mana.");
            yield return WaitFor(() => wolf.CurrentHealth < health, "The staff fireball did not damage the wolf.");
        }

        static IEnumerator Load(string sceneName)
        {
            var loading = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.That(loading, Is.Not.Null);
            yield return loading;
            yield return null;
        }

        static IEnumerator EnterDoor(SceneTransitionDoor door, string target)
        {
            MoveViewerInto(door);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == target && !SceneTransitioner.IsRunning,
                $"Door did not take the player to {target}.");
        }

        static void MoveViewerInto(SceneTransitionDoor door) => Viewer().position = door.GetComponent<Collider>().bounds.center;
        static void MoveViewerToNpc() => Viewer().position = Find<NpcDialogue>().transform.position + Vector3.back;
        static Transform Viewer() => Find<XROrigin>().Camera.transform;
        static T Find<T>() where T : Component => PlayModeTestUtility.FindAllInScene<T>(SceneManager.GetActiveScene()).Single();
        static EnemyAI[] Wolves() => PlayModeTestUtility.FindAllInScene<EnemyAI>(SceneManager.GetActiveScene())
            .Where(wolf => !wolf.IsDead).ToArray();
        static string[] GearIds() => PlayModeTestUtility.FindAllInScene<QuestGearPickup>(SceneManager.GetActiveScene())
            .Select(gear => gear.Id).ToArray();

        static void FinishConversation()
        {
            MoveViewerToNpc();
            var npc = Find<NpcDialogue>();
            var panel = npc.GetComponentsInChildren<TMP_Text>(true).Single(text => text.name == "Dialogue Body").transform.parent.gameObject;
            var select = npc.GetComponent<XRSimpleInteractable>().selectEntered;
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeSelf, Is.True);
            for (var i = 0; i < 16 && panel.activeSelf; ++i)
                select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeSelf, Is.False);
        }

        static void AcquireSword() => AcquireGear("sword");

        static void AcquireGear(string id)
        {
            var gear = PlayModeTestUtility.FindAllInScene<QuestGearPickup>(SceneManager.GetActiveScene()).Single(pickup => pickup.Id == id);
            var hand = new GameObject("Test hand");
            hand.AddComponent<SphereCollider>().isTrigger = true;
            var interactor = hand.AddComponent<XRDirectInteractor>();
            var grab = (IXRSelectInteractable)gear.GetComponent<XRGrabInteractable>();
            Assert.That(interactor.interactionManager.IsRegistered(grab) &&
                interactor.interactionManager.IsSelectPossible(interactor, grab), Is.True, $"{id} must be selectable after acceptance.");
            interactor.StartManualInteraction(grab);
            Assert.That(grab.isSelected, Is.True);
            interactor.EndManualInteraction();
            UnityEngine.Object.Destroy(hand);
        }

        static IEnumerator WaitFor(Func<bool> condition, string failure)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(condition(), Is.True, failure);
        }
    }
}
