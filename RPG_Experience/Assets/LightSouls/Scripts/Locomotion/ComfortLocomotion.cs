using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace LightSouls.Locomotion
{
    /// <summary>
    /// K1.3 + K1.4 – Applies the LIGHTSOULS comfort locomotion scheme to the XR rig at startup:
    /// <list type="bullet">
    /// <item>Left thumbstick: teleport (continuous movement providers are turned off).</item>
    /// <item>Right thumbstick: snap turn by <see cref="m_SnapTurnDegrees"/> (left hand turn input ignored).</item>
    /// <item>Teleport and snap turn both fade in the tunneling vignette to reduce motion sickness.</item>
    /// </list>
    /// Which hand's stick starts teleport is decided by the ControllerInputActionManagers;
    /// the editor menu "LightSouls/Setup/Configure Comfort Locomotion" sets those up.
    /// Put this on the XR Origin root.
    /// </summary>
    [DisallowMultipleComponent]
    public class ComfortLocomotion : MonoBehaviour
    {
        [Header("Snap turn (right stick)")]
        [SerializeField, Range(15f, 90f), Tooltip("Degrees rotated per snap turn.")]
        float m_SnapTurnDegrees = 45f;

        [SerializeField, Tooltip("Allow pulling back on the right stick to snap turn 180 degrees.")]
        bool m_AllowTurnAround;

        [SerializeField, Min(0f), Tooltip("Small delay so the vignette fades in before the snap turn rotates.")]
        float m_SnapTurnDelay = 0.08f;

        [Header("Teleport (left stick)")]
        [SerializeField, Min(0f), Tooltip("Small delay so the vignette is visible before the view jumps.")]
        float m_TeleportDelay = 0.12f;

        [Header("Vignette")]
        [SerializeField, Tooltip("Optional. Found in children (under the Main Camera) when empty.")]
        TunnelingVignetteController m_Vignette;

        void Start()
        {
            var snapTurn = GetComponentInChildren<SnapTurnProvider>(true);
            var teleport = GetComponentInChildren<TeleportationProvider>(true);

            ConfigureSnapTurn(snapTurn);
            ConfigureTeleport(teleport);
            DisableContinuousLocomotion();
            RegisterWithVignette(teleport, snapTurn);
        }

        void ConfigureSnapTurn(SnapTurnProvider snapTurn)
        {
            if (snapTurn == null)
            {
                Debug.LogWarning("[ComfortLocomotion] No SnapTurnProvider found on the rig.", this);
                return;
            }

            snapTurn.enabled = true;
            snapTurn.enableTurnLeftRight = true;
            snapTurn.turnAmount = m_SnapTurnDegrees;
            snapTurn.enableTurnAround = m_AllowTurnAround;
            snapTurn.delayTime = m_SnapTurnDelay;

            snapTurn.leftHandTurnInput.DisableDirectActionIfModeUsed();
            snapTurn.leftHandTurnInput.bypass = null;
            snapTurn.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
        }

        void ConfigureTeleport(TeleportationProvider teleport)
        {
            if (teleport == null)
            {
                Debug.LogWarning("[ComfortLocomotion] No TeleportationProvider found on the rig.", this);
                return;
            }

            teleport.enabled = true;
            teleport.delayTime = m_TeleportDelay;
        }

        void DisableContinuousLocomotion()
        {
            DisableAll<ContinuousMoveProvider>();
            DisableAll<ContinuousTurnProvider>();
            DisableAll<GrabMoveProvider>();
            DisableAll<TwoHandedGrabMoveProvider>();
        }

        void DisableAll<T>() where T : Behaviour
        {
            foreach (var provider in GetComponentsInChildren<T>(true))
                provider.enabled = false;
        }

        void RegisterWithVignette(TeleportationProvider teleport, SnapTurnProvider snapTurn)
        {
            if (m_Vignette == null)
                m_Vignette = GetComponentInChildren<TunnelingVignetteController>(true);

            if (m_Vignette == null)
            {
                Debug.LogWarning("[ComfortLocomotion] No TunnelingVignetteController under the rig; movement will have no vignette.", this);
                return;
            }

            if (!m_Vignette.gameObject.activeSelf)
                m_Vignette.gameObject.SetActive(true);
            m_Vignette.enabled = true;

            RegisterProvider(teleport, m_TeleportDelay);
            RegisterProvider(snapTurn, m_SnapTurnDelay);
        }

        void RegisterProvider(LocomotionProvider provider, float delay)
        {
            if (provider == null || IsRegistered(provider))
                return;

            var overrideParameters = new VignetteParameters();
            overrideParameters.CopyFrom(m_Vignette.defaultParameters);
            overrideParameters.easeInTimeLock = true;
            if (delay > 0f)
                overrideParameters.easeInTime = Mathf.Min(overrideParameters.easeInTime, delay);

            m_Vignette.locomotionVignetteProviders.Add(new LocomotionVignetteProvider
            {
                locomotionProvider = provider,
                enabled = true,
                overrideDefaultParameters = true,
                overrideParameters = overrideParameters
            });
        }

        bool IsRegistered(LocomotionProvider provider)
        {
            foreach (var entry in m_Vignette.locomotionVignetteProviders)
            {
                if (entry.locomotionProvider == provider)
                {
                    entry.enabled = true;
                    return true;
                }
            }

            return false;
        }
    }
}
