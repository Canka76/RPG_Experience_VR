using System;
using System.Collections;
using System.Linq;
using LightSouls.Dialogue;
using NUnit.Framework;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Tests.PlayMode
{
    public class NpcDialogueSceneSmokeTests
    {
        const string k_ScenePath = "Assets/LightSouls/Scenes/NpcDialogueTest.unity";

        Scene m_Scene;
        LogCapture m_Log;

        [UnityTest]
        public IEnumerator Select_OpensAndProgressesWorkshopConversation()
        {
#if UNITY_EDITOR
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(k_ScenePath), Is.Not.Null,
                $"Missing or unimportable dialogue scene: {k_ScenePath}");
#endif
            LogAssert.ignoreFailingMessages = true;
            m_Log = new LogCapture();
            yield return PlayModeTestUtility.LoadSceneAdditive(k_ScenePath);
            m_Scene = SceneManager.GetActiveScene();

            var npc = PlayModeTestUtility.FindAllInScene<NpcDialogue>(m_Scene).Single();
            var select = npc.GetComponent<XRSimpleInteractable>().selectEntered;
            var viewer = PlayModeTestUtility.FindAllInScene<XROrigin>(m_Scene).Single().Camera.transform;
            var body = npc.GetComponentsInChildren<TMP_Text>(true).Single(text => text.name == "Dialogue Body");
            var panel = body.transform.parent.gameObject;
            var initialPosition = viewer.position;
            var outOfRange = npc.transform.position + Vector3.back * 3.1f;

            Assert.That(panel.activeInHierarchy, Is.False);
            viewer.position = outOfRange;
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeInHierarchy, Is.False, "Out-of-range select must not open dialogue.");

            viewer.position = initialPosition;
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeInHierarchy, Is.True);
            Assert.That(VisibleText(body), Is.EqualTo("İlk"));
            var originalTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return WaitFor(() => VisibleText(body) != "İlk", "The next word never appeared at zero time scale.");
                Assert.That(VisibleText(body), Is.EqualTo("İlk sınavdan"), "Natural reveal must advance exactly one word.");
            }
            finally
            {
                Time.timeScale = originalTimeScale;
            }

            select.Invoke(new SelectEnterEventArgs());
            AssertFullLine(body, "İlk sınavdan önce hazırlığını tamamla.");
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(VisibleText(body), Is.EqualTo("Asanı"));

            viewer.position = outOfRange;
            yield return WaitFor(() => !panel.activeInHierarchy, "Leaving range did not close dialogue.");
            viewer.position = initialPosition;
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(VisibleText(body), Is.EqualTo("İlk"), "Reopening must start a fresh reveal.");
            yield return WaitFor(() => VisibleText(body) != "İlk", "The reopened line did not reveal the next word.");
            Assert.That(VisibleText(body), Is.EqualTo("İlk sınavdan"), "The previous reveal must not resume.");

            select.Invoke(new SelectEnterEventArgs());
            AssertFullLine(body, "İlk sınavdan önce hazırlığını tamamla.");
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(VisibleText(body), Is.EqualTo("Asanı"));
            select.Invoke(new SelectEnterEventArgs());
            AssertFullLine(body, "Asanı al ve can iksirini iç.");
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(VisibleText(body), Is.EqualTo("Hazır"));
            yield return WaitFor(() => VisibleText(body) == "Hazır olduğunda zindana gir.",
                "Natural reveal must finish with the final word and punctuation.");
            AssertFullLine(body, "Hazır olduğunda zindana gir.");
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeInHierarchy, Is.False);

            select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeInHierarchy, Is.True);
            Assert.That(VisibleText(body), Is.EqualTo("İlk"));
            npc.enabled = false;
            Assert.That(panel.activeInHierarchy, Is.False, "Disabling the NPC dialogue must close the panel.");
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeInHierarchy, Is.False, "A select callback must not reopen a disabled dialogue.");
            npc.enabled = true;
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(VisibleText(body), Is.EqualTo("İlk"), "Disabling must reset the conversation.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                yield return PlayModeTestUtility.UnloadScene(m_Scene);
            }
            finally
            {
                m_Log?.Dispose();
            }

            if (m_Log != null)
                Assert.That(m_Log.Entries.Where(HeadsetlessLogPolicy.IsUnexpected), Is.Empty);
        }

        static IEnumerator WaitFor(Func<bool> condition, string failure)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 2;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(condition(), Is.True, failure);
        }

        static string VisibleText(TMP_Text body)
        {
            var count = Mathf.Min(body.maxVisibleCharacters, body.textInfo.characterCount);
            return new string(body.textInfo.characterInfo.Take(count).Select(info => info.character).ToArray()).TrimEnd();
        }

        static void AssertFullLine(TMP_Text body, string expected)
        {
            body.ForceMeshUpdate();
            Assert.That(VisibleText(body), Is.EqualTo(expected));
            Assert.That(body.isTextOverflowing, Is.False, "The complete line must fit in the dialogue panel.");
        }
    }
}
