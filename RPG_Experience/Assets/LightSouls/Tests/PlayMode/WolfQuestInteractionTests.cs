using System.Collections;
using System.Reflection;
using LightSouls.Dialogue;
using LightSouls.Interaction;
using LightSouls.Quest;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Tests.PlayMode
{
    public sealed class WolfQuestInteractionTests
    {
        Scene m_Scene;

        [UnityTest]
        public IEnumerator AbortAndSkipDoNotUnlockRack()
        {
            m_Scene = PlayModeTestUtility.CreateFreshScene(nameof(WolfQuestInteractionTests));
            var manager = new GameObject("Interaction Manager").AddComponent<XRInteractionManager>();
            var handObject = new GameObject("Hand");
            handObject.AddComponent<SphereCollider>().isTrigger = true;
            var hand = handObject.AddComponent<XRDirectInteractor>();
            hand.interactionManager = manager;

            var viewer = new GameObject("Viewer").transform;
            var npcObject = new GameObject("Quest Giver");
            npcObject.SetActive(false);
            var npc = npcObject.AddComponent<NpcDialogue>();
            var panel = new GameObject("Dialogue Panel");
            panel.transform.SetParent(npcObject.transform, false);
            var body = new GameObject("Body").AddComponent<TextMeshPro>();
            body.transform.SetParent(panel.transform, false);
            var audio = npcObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.clip = AudioClip.Create("Test cue", 64, 1, 8000, false);
            panel.SetActive(false);
            Set(npc, "m_Viewer", viewer);
            Set(npc, "m_Panel", panel);
            Set(npc, "m_Body", body);
            Set(npc, "m_WordAudio", audio);
            Set(npc, "m_Lines", new[] { "Take the sword." });

            var sword = CreateGear("test-sword", out var swordGate);
            var staff = CreateGear("test-staff", out _);
            var giver = npcObject.AddComponent<HubQuestGiver>();
            Set(giver, "m_Dialogue", npc);
            Set(giver, "m_Gear", new[] { swordGate });
            npcObject.SetActive(true);
            yield return null;

            bool CanGrab(IXRSelectInteractable gear) =>
                manager.IsRegistered(gear) && manager.IsSelectPossible(hand, gear);

            Assert.That(CanGrab(sword), Is.False,
                "The rack sword was selectable before quest acceptance.");
            npc.Interact();
            npc.Interact(); // Skip the reveal, but don't dismiss the last line.
            Assert.That(CanGrab(sword), Is.False);
            viewer.position = Vector3.forward * 4f;
            yield return null;
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(CanGrab(sword), Is.False);

            viewer.position = Vector3.zero;
            npc.Interact();
            npc.enabled = false;
            Assert.That(CanGrab(sword), Is.False);
            npc.enabled = true;
            npc.Interact();
            npc.Interact();
            npc.Interact();
            Assert.That(CanGrab(sword), Is.True,
                "Dismissing the final line did not unlock the sword.");
            Assert.That(CanGrab(staff), Is.False,
                "The conversation unlocked unrelated gear.");

            Assert.That(WolfQuestRun.HasGear("test-sword"), Is.False);
            hand.StartManualInteraction((IXRSelectInteractable)sword);
            Assert.That(sword.isSelected, Is.True);
            Assert.That(WolfQuestRun.HasGear("test-sword"), Is.True);
            hand.EndManualInteraction();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            typeof(WolfQuestRun).GetMethod("Reset", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            yield return PlayModeTestUtility.UnloadScene(m_Scene);
        }

        static XRGrabInteractable CreateGear(string id, out QuestGearPickup gate)
        {
            var gear = new GameObject(id);
            gear.SetActive(false);
            gear.transform.position = Vector3.up;
            gear.AddComponent<BoxCollider>();
            var grab = gear.AddComponent<XRGrabInteractable>();
            gate = gear.AddComponent<QuestGearPickup>();
            Set(gate, "m_Id", id);
            gear.SetActive(true);
            return grab;
        }

        static void Set(Component component, string field, object value) => component.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(component, value);
    }
}
