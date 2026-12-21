using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace LightSouls.Locomotion
{
    /// <summary>How the left thumbstick moves the player.</summary>
    public enum LocomotionMode
    {
        /// <summary>Left stick aims a teleport arc; needs Teleportation Areas/Anchors.</summary>
        Teleport,
        /// <summary>Left stick walks continuously in the head's facing direction.</summary>
        SmoothMove,
    }

    /// <summary>
    /// K1.3 + K1.4 – Applies the LIGHTSOULS comfort locomotion scheme to the XR rig at startup:
    /// <list type="bullet">
    /// <item>Left thumbstick: teleport, or smooth walking when <see cref="m_Mode"/> is <see cref="LocomotionMode.SmoothMove"/>.</item>
    /// <item>Right thumbstick: snap turn by <see cref="m_SnapTurnDegrees"/>, or a smooth turn when <see cref="TurnStyle"/> is
    /// <see cref="Locomotion.TurnStyle.Continuous"/> (left hand turn input ignored). Can be switched while playing (Ayarlar).</item>
    /// <item>Movement and snap turn fade in the tunneling vignette to reduce motion sickness.</item>
    /// </list>
    /// Which hand's stick starts teleport is decided by the ControllerInputActionManagers;
    /// the editor menu "LightSouls/Setup/Configure Comfort Locomotion" sets those up, and smooth mode
    /// switches the left hand's manager to smooth motion at runtime.
    /// Put this on the XR Origin root.
    /// </summary>
    [DisallowMultipleComponent]
    public class ComfortLocomotion : MonoBehaviour
    {
        const string k_LeftKeyword = "Left";

        [Header("Movement (left stick)")]
        [SerializeField, Tooltip("Teleport: aim and release to jump (needs Teleportation Areas). Smooth Move: walk with the stick.")]
        LocomotionMode m_Mode = LocomotionMode.SmoothMove;

        [SerializeField, Range(0.5f, 6f), Tooltip("Walking speed in metres per second (Smooth Move only).")]
        float m_MoveSpeed = 2f;

        [Header("Snap turn (right stick)")]
        [SerializeField, Range(15f, 90f), Tooltip("Degrees rotated per snap turn.")]
        float m_SnapTurnDegrees = 45f;

        [SerializeField, Tooltip("Allow pulling back on the right stick to snap turn 180 degrees.")]
        bool m_AllowTurnAround;

        [SerializeField, Min(0f), Tooltip("Small delay so the vignette fades in before the snap turn rotates.")]
        float m_SnapTurnDelay = 0.08f;

        [Header("Turn style (right stick)")]
        [SerializeField, Tooltip("Snap: turn in steps. Continuous: turn smoothly while the stick is held. Set by the settings at runtime.")]
        TurnStyle m_TurnStyle = TurnStyle.Snap;

        [SerializeField, Range(30f, 180f), Tooltip("Degrees per second while turning smoothly (Continuous only).")]
        float m_ContinuousTurnSpeed = 75f;

        [Header("Teleport (left stick)")]
        [SerializeField, Min(0f), Tooltip("Small delay so the vignette is visible before the view jumps.")]
        float m_TeleportDelay = 0.12f;

        [Header("Vignette")]
        [SerializeField, Tooltip("Optional. Found in children (under the Main Camera) when empty.")]
        TunnelingVignetteController m_Vignette;

        [SerializeField, Range(0.05f, 1f), Tooltip("Width of the black ring compared with the toolkit's default (0.2 = a fifth as wide).")]
        float m_VignetteRingScale = 0.2f;

        SnapTurnProvider m_SnapTurn;
        ContinuousTurnProvider m_ContinuousTurn;

        /// <summary>How the left stick moves the player (the story scenes walk smoothly).</summary>
        public LocomotionMode Mode => m_Mode;
        bool m_Started;

        /// <summary>How the right stick turns. Changing it while playing reconfigures the rig at once.</summary>
        public TurnStyle TurnStyle
        {
            get => m_TurnStyle;
            set
            {
                if (m_TurnStyle == value)
                    return;
                m_TurnStyle = value;
                if (m_Started)
                    ApplyTurnStyle();
            }
        }

        void Start()
        {
            m_SnapTurn = GetComponentInChildren<SnapTurnProvider>(true);
            m_ContinuousTurn = GetComponentInChildren<ContinuousTurnProvider>(true);
            var teleport = GetComponentInChildren<TeleportationProvider>(true);

            ConfigureSnapTurn(m_SnapTurn);

            if (m_Mode == LocomotionMode.SmoothMove)
            {
                DisableAll<GrabMoveProvider>();
                DisableAll<TwoHandedGrabMoveProvider>();
                var move = ConfigureSmoothMove();
                RegisterWithVignette(move, 0f, m_SnapTurn);
                DisableTeleportTargets();
            }
            else
            {
                ConfigureTeleport(teleport);
                DisableContinuousLocomotion();
                RegisterWithVignette(teleport, m_TeleportDelay, m_SnapTurn);
            }

            ApplyTurnStyle();
            NarrowVignette();
            m_Started = true;
        }

        /// <summary>Enables the snap or the continuous turn provider (never both) and the matching right-hand input actions.</summary>
        void ApplyTurnStyle()
        {
            var continuous = m_TurnStyle == TurnStyle.Continuous;
            if (continuous && m_ContinuousTurn == null)
            {
                Debug.LogWarning("[ComfortLocomotion] No ContinuousTurnProvider on the rig; keeping snap turn.", this);
                continuous = false;
            }

            if (m_SnapTurn != null)
                m_SnapTurn.enabled = !continuous;
            if (m_ContinuousTurn != null)
            {
                m_ContinuousTurn.enabled = continuous;
                if (continuous)
                    ConfigureContinuousTurn(m_ContinuousTurn);
            }

            // The Starter Assets managers enable either the snap turn or the smooth turn action per hand.
            foreach (var manager in GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                if (!IsLeftHand(manager.transform))
                    manager.smoothTurnEnabled = continuous;
            }
        }

        void ConfigureContinuousTurn(ContinuousTurnProvider turn)
        {
            turn.turnSpeed = m_ContinuousTurnSpeed;
            turn.leftHandTurnInput.DisableDirectActionIfModeUsed();
            turn.leftHandTurnInput.bypass = null;
            turn.leftHandTurnInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            if (m_Vignette != null)
                RegisterProvider(turn, 0f);
        }

        /// <summary>
        /// Shrinks the dark ring of the comfort vignette: the default left only a small porthole while moving. The ring is
        /// the part outside the aperture, so (1 - aperture) is scaled, for the defaults and every provider's own override.
        /// </summary>
        void NarrowVignette()
        {
            if (m_Vignette == null)
                m_Vignette = GetComponentInChildren<TunnelingVignetteController>(true);
            if (m_Vignette == null)
                return;

            Narrow(m_Vignette.defaultParameters);
            foreach (var entry in m_Vignette.locomotionVignetteProviders)
                if (entry.overrideDefaultParameters)
                    Narrow(entry.overrideParameters);
        }

        void Narrow(VignetteParameters parameters)
        {
            if (parameters == null)
                return;
            parameters.apertureSize = 1f - (1f - parameters.apertureSize) * m_VignetteRingScale;
            parameters.featheringEffect *= Mathf.Lerp(0.5f, 1f, m_VignetteRingScale);
        }

        ContinuousMoveProvider ConfigureSmoothMove()
        {
            var move = GetComponentInChildren<ContinuousMoveProvider>(true);
            if (move == null)
            {
                Debug.LogWarning("[ComfortLocomotion] No ContinuousMoveProvider found on the rig; smooth movement is unavailable.", this);
                return null;
            }

            move.enabled = true;
            move.moveSpeed = m_MoveSpeed;
            move.enableFly = false;

            // Only the left stick walks: the right stick is reserved for snap turn.
            move.rightHandMoveInput.DisableDirectActionIfModeUsed();
            move.rightHandMoveInput.bypass = null;
            move.rightHandMoveInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;

            // The Starter Assets managers enable either the move or the teleport actions per hand.
            foreach (var manager in GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                if (IsLeftHand(manager.transform))
                    manager.smoothMotionEnabled = true;
            }

            return move;
        }

        bool IsLeftHand(Transform start)
        {
            for (var current = start; current != null && current != transform; current = current.parent)
            {
                if (current.name.IndexOf(k_LeftKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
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
            DisableAll<GrabMoveProvider>();
            DisableAll<TwoHandedGrabMoveProvider>();
        }

        /// <summary>
        /// With joystick walking the scene's teleport areas only get in the way: the hand ray grabs them with the grip
        /// (the village's covers the whole village model, fountain included) before it can reach an NPC.
        /// </summary>
        static void DisableTeleportTargets()
        {
            foreach (var target in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                target.enabled = false;
        }

        void DisableAll<T>() where T : Behaviour
        {
            foreach (var provider in GetComponentsInChildren<T>(true))
                provider.enabled = false;
        }

        void RegisterWithVignette(LocomotionProvider movement, float movementDelay, SnapTurnProvider snapTurn)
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

            RegisterProvider(movement, movementDelay);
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
