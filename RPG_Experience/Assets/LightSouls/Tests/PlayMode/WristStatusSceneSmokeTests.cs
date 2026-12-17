#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using LightSouls.Player;
using LightSouls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LightSouls.Tests.PlayMode
{
    public class WristStatusSceneSmokeTests
    {
        const string k_ScenePath = "Assets/LightSouls/Scenes/WristStatusTest.unity";
        Scene m_Scene;
        LogCapture m_Log;

        [UnityTest]
        public IEnumerator WristBars_FollowLiveStatsAndResynchronizeAfterReactivation()
        {
            LogAssert.ignoreFailingMessages = true;
            m_Log = new LogCapture();
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(k_ScenePath), Is.Not.Null,
                "The dedicated wrist status scene must exist.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(k_ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            m_Scene = SceneManager.GetSceneByPath(k_ScenePath);
            yield return null;

            var player = PlayModeTestUtility.FindAllInScene<PlayerStats>(m_Scene).Single();
            var canvas = PlayModeTestUtility.FindAllInScene<Canvas>(m_Scene).Single(c => c.name == "WristStatus");
            var controller = canvas.transform.parent;
            // Without an XR runtime, the toolkit disables the controller hierarchy.
            // Activate it in this test so the real view can render and update.
            controller.gameObject.SetActive(true);
            var fills = canvas.GetComponentsInChildren<Image>();
            var health = fills.Single(i => i.name == "Health Fill");
            var mana = fills.Single(i => i.name == "Mana Fill");
            Assert.That(health.fillAmount, Is.EqualTo(0.75f));
            Assert.That(mana.fillAmount, Is.EqualTo(0.50f));

            // Batch mode can take longer than the default tween on its first frame.
            var viewSettings = new UnityEditor.SerializedObject(canvas.GetComponent<WristStatusView>());
            var duration = viewSettings.FindProperty("m_TweenDuration");
            var originalDuration = duration.floatValue;
            duration.floatValue = 5f;
            viewSettings.ApplyModifiedPropertiesWithoutUndo();

            var previousTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                player.TakeDamage(50f);
                Assert.That(health.fillAmount, Is.EqualTo(0.75f), "The first change must tween, not snap.");
                var deadline = Time.realtimeSinceStartupAsDouble + 1d;
                while (health.fillAmount == 0.75f && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                var displayed = health.fillAmount;
                Assert.That(displayed, Is.GreaterThan(0.25f).And.LessThan(0.75f), "Expected a visible intermediate fill while paused.");
                duration.floatValue = originalDuration;
                viewSettings.ApplyModifiedPropertiesWithoutUndo();
                player.Heal(15f);
                Assert.That(health.fillAmount, Is.EqualTo(displayed), "Retargeting must not jump to either endpoint.");
                yield return new WaitForSecondsRealtime(0.35f);
                Assert.That(health.fillAmount, Is.EqualTo(0.40f));
                Assert.That(mana.fillAmount, Is.EqualTo(0.50f));
            }
            finally
            {
                Time.timeScale = previousTimeScale;
            }

            player.Configure(100f, 100f, -20f, 130f);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(health.fillAmount, Is.Zero);
            Assert.That(mana.fillAmount, Is.EqualTo(1f));

            canvas.gameObject.SetActive(false);
            player.Configure(100f, 100f, 75f, 35f);
            canvas.gameObject.SetActive(true);
            Assert.That(health.fillAmount, Is.EqualTo(0.75f));
            Assert.That(mana.fillAmount, Is.EqualTo(0.35f));

            Assert.That(controller.name, Is.EqualTo("Left Controller"));
            var initialPosition = canvas.transform.position;
            controller.position += Vector3.right;
            Assert.That(Vector3.Distance(canvas.transform.position, initialPosition + Vector3.right), Is.LessThan(0.001f));
            var initialRotation = canvas.transform.rotation;
            controller.rotation = Quaternion.AngleAxis(30f, Vector3.up) * controller.rotation;
            Assert.That(Quaternion.Angle(initialRotation, canvas.transform.rotation), Is.EqualTo(30f).Within(0.1f));
            Assert.That(m_Log.Entries.Where(HeadsetlessLogPolicy.IsUnexpected), Is.Empty);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            LogAssert.ignoreFailingMessages = true;
            m_Log?.Dispose();
            yield return PlayModeTestUtility.UnloadScene(m_Scene);
        }
    }
}
#endif
