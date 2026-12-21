using LightSouls.Locomotion;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.Settings
{
    /// <summary>
    /// Menu – Puts the <see cref="SettingsService"/> settings into effect on the player rig: master volume
    /// (<see cref="AudioListener.volume"/>), turn style (<see cref="ComfortLocomotion"/>) and stance (seated: device-relative
    /// tracking with the view lifted to a standing eye height; standing: the rig's own tracking setup).
    /// Installed on every XR Origin at scene load, so no scene has to be rebuilt for it; follows changes live.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingsApplier : MonoBehaviour
    {
        [SerializeField, Range(1f, 2f), Tooltip("Seated: the eye height the view is lifted to, in metres.")]
        float m_SeatedEyeHeight = 1.6f;

        XROrigin m_Origin;
        ComfortLocomotion m_Locomotion;
        XROrigin.TrackingOriginMode m_AuthoredMode;
        float m_AuthoredYOffset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AttachToScene();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToScene();

        static void AttachToScene()
        {
            // Volume is global: right even in a scene without a rig.
            AudioListener.volume = SettingsService.Current.MasterVolume;
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
            {
                if (origin.GetComponent<SettingsApplier>() == null)
                    origin.gameObject.AddComponent<SettingsApplier>();
            }
        }

        void Awake()
        {
            m_Origin = GetComponent<XROrigin>();
            m_Locomotion = GetComponent<ComfortLocomotion>();
            if (m_Origin != null)
            {
                m_AuthoredMode = m_Origin.RequestedTrackingOriginMode;
                m_AuthoredYOffset = m_Origin.CameraYOffset;
            }
        }

        void OnEnable()
        {
            SettingsService.Changed += Apply;
            Apply(SettingsService.Current);
        }

        void OnDisable() => SettingsService.Changed -= Apply;

        void Apply(GameSettings settings)
        {
            AudioListener.volume = settings.MasterVolume;
            // Walking with the stick (every story scene) always turns smoothly too: the menu no longer offers snap turning.
            if (m_Locomotion != null)
                m_Locomotion.TurnStyle = m_Locomotion.Mode == LocomotionMode.SmoothMove ? TurnStyle.Continuous : settings.Turn;
            if (m_Origin == null)
                return;

            var seated = settings.Stance == PlayStance.Seated;
            var mode = seated ? XROrigin.TrackingOriginMode.Device : m_AuthoredMode;
            var yOffset = seated ? m_SeatedEyeHeight : m_AuthoredYOffset;
            if (m_Origin.RequestedTrackingOriginMode != mode)
                m_Origin.RequestedTrackingOriginMode = mode;
            if (!Mathf.Approximately(m_Origin.CameraYOffset, yOffset))
                m_Origin.CameraYOffset = yOffset;
        }
    }
}
