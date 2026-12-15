using System.Collections;
using System.Linq;
using LightSouls.Player;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// K12.6 – Smoke tests for <c>InteractionTest.unity</c> (checklist sections 1–4 and 6): the scene loads cleanly,
    /// has one XR rig with a living player, one interaction manager, the K1.3/K1.4 comfort locomotion scheme
    /// applied by <c>ComfortLocomotion.Start</c>, and grabbable props.
    /// <para>
    /// The scene is loaded from its asset path (no build scene list needed). Without a headset OpenXR logs
    /// <c>XR_ERROR_RUNTIME_UNAVAILABLE</c>-style errors, so every test switches off LogAssert's "fail on any error"
    /// (<see cref="LogAssert.ignoreFailingMessages"/>, which only lasts for the current test / setup / teardown) and
    /// <see cref="Load_LogsNoUnexpectedMessages"/> judges the captured messages with <see cref="HeadsetlessLogPolicy"/>.
    /// </para>
    /// </summary>
    public class InteractionTestSceneSmokeTests
    {
        const string k_ScenePath = "Assets/LightSouls/Scenes/InteractionTest.unity";
        const string k_GrabbablePrefix = "Grabbable";

        // K1.4: the right stick snap turns 45 degrees (ComfortLocomotion's default).
        const float k_ExpectedSnapTurnDegrees = 45f;

        // Frame 1 runs Start (ComfortLocomotion configures the rig), the rest lets Update/LateUpdate settle.
        const int k_SettleFrames = 3;

        Scene m_Scene;
        LogCapture m_Log;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            LogAssert.ignoreFailingMessages = true; // headset-less XR errors while unloading
            m_Log?.Dispose();
            m_Log = null;

            yield return PlayModeTestUtility.UnloadScene(m_Scene);
            m_Scene = default;
        }

        [UnityTest]
        public IEnumerator Load_LogsNoUnexpectedMessages()
        {
            yield return LoadScene();

            var unexpected = m_Log.Entries.Where(HeadsetlessLogPolicy.IsUnexpected).ToList();
            Assert.IsEmpty(unexpected,
                "Unexpected console messages while loading the scene:\n" + string.Join("\n", unexpected));
        }

        [UnityTest]
        public IEnumerator Load_HasOneXROriginWithLivingFullHealthPlayer()
        {
            yield return LoadScene();

            var origins = PlayModeTestUtility.FindAllLoaded<XROrigin>();
            Assert.AreEqual(1, origins.Length, "Expected exactly one XR Origin.");

            var player = PlayerStats.Instance;
            Assert.IsTrue(player != null, "PlayerStats.Instance is not set.");
            Assert.IsTrue(player.GetComponentInParent<XROrigin>() == origins[0], "PlayerStats should live on the XR Origin.");
            Assert.IsFalse(player.IsDead, "Player starts dead.");
            Assert.Greater(player.MaxHealth, 0f);
            Assert.AreEqual(player.MaxHealth, player.Health, "Player should start with full health.");
        }

        [UnityTest]
        public IEnumerator Load_HasExactlyOneInteractionManager()
        {
            yield return LoadScene();

            Assert.AreEqual(1, PlayModeTestUtility.FindAllLoaded<XRInteractionManager>().Length,
                "Expected exactly one XRInteractionManager (a second one would split interactors and interactables).");
        }

        [UnityTest]
        public IEnumerator ComfortLocomotion_SnapTurnsWithRightStickOnly()
        {
            yield return LoadScene();

            var snapTurn = FindOnRig<SnapTurnProvider>();
            Assert.IsTrue(snapTurn != null, "The rig has no SnapTurnProvider.");
            Assert.IsTrue(snapTurn.enabled, "SnapTurnProvider is disabled.");
            Assert.AreEqual(k_ExpectedSnapTurnDegrees, snapTurn.turnAmount, 0.001f, "Snap turn angle.");
            Assert.AreEqual(XRInputValueReader.InputSourceMode.Unused, snapTurn.leftHandTurnInput.inputSourceMode,
                "The left stick must not snap turn (it teleports).");
            Assert.AreNotEqual(XRInputValueReader.InputSourceMode.Unused, snapTurn.rightHandTurnInput.inputSourceMode,
                "The right stick must snap turn.");
        }

        [UnityTest]
        public IEnumerator ComfortLocomotion_DisablesContinuousMoveAndTurn()
        {
            yield return LoadScene();

            var rig = FindRig();
            foreach (var provider in rig.GetComponentsInChildren<ContinuousMoveProvider>(true))
                Assert.IsFalse(provider.enabled, $"ContinuousMoveProvider on '{provider.name}' is still enabled.");

            foreach (var provider in rig.GetComponentsInChildren<ContinuousTurnProvider>(true))
                Assert.IsFalse(provider.enabled, $"ContinuousTurnProvider on '{provider.name}' is still enabled.");
        }

        [UnityTest]
        public IEnumerator ComfortLocomotion_RegistersTeleportAndSnapTurnWithVignette()
        {
            yield return LoadScene();

            var vignette = FindOnRig<TunnelingVignetteController>();
            Assert.IsTrue(vignette != null, "The rig has no TunnelingVignetteController (expected under the Main Camera).");
            Assert.IsTrue(vignette.isActiveAndEnabled, "The tunneling vignette is not active.");

            AssertHasEnabledVignetteEntry(vignette, FindOnRig<TeleportationProvider>(), nameof(TeleportationProvider));
            AssertHasEnabledVignetteEntry(vignette, FindOnRig<SnapTurnProvider>(), nameof(SnapTurnProvider));
        }

        [UnityTest]
        public IEnumerator GrabbableProps_HaveGrabInteractableAndRigidbody()
        {
            yield return LoadScene();

            var grabbables = PlayModeTestUtility.FindAllInScene<Transform>(m_Scene)
                .Where(t => t.name.StartsWith(k_GrabbablePrefix))
                .ToList();
            Assert.IsNotEmpty(grabbables, $"No objects named '{k_GrabbablePrefix}*' in the scene.");

            foreach (var grabbable in grabbables)
            {
                Assert.IsTrue(grabbable.TryGetComponent<XRGrabInteractable>(out _), $"'{grabbable.name}' has no XRGrabInteractable.");
                Assert.IsTrue(grabbable.TryGetComponent<Rigidbody>(out _), $"'{grabbable.name}' has no Rigidbody.");
            }
        }

        IEnumerator LoadScene()
        {
            LogAssert.ignoreFailingMessages = true; // see class summary
            m_Log = new LogCapture();

            yield return PlayModeTestUtility.LoadSceneAdditive(k_ScenePath);
            m_Scene = SceneManager.GetSceneByPath(k_ScenePath);
            yield return PlayModeTestUtility.WaitFrames(k_SettleFrames);
        }

        XROrigin FindRig()
        {
            var rig = PlayModeTestUtility.FindAllInScene<XROrigin>(m_Scene).FirstOrDefault();
            Assert.IsTrue(rig != null, "The scene has no XR Origin.");
            return rig;
        }

        T FindOnRig<T>() where T : Component => FindRig().GetComponentInChildren<T>(true);

        static void AssertHasEnabledVignetteEntry(TunnelingVignetteController vignette, LocomotionProvider provider, string providerName)
        {
            Assert.IsTrue(provider != null, $"The rig has no {providerName}.");

            var registered = vignette.locomotionVignetteProviders.Any(entry => entry != null && entry.enabled && entry.locomotionProvider == provider);
            Assert.IsTrue(registered, $"{providerName} is not registered (enabled) with the tunneling vignette.");
        }
    }
}
