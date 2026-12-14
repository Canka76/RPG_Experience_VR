using TMPro;
using UnityEngine;

namespace LightSouls.Performance
{
    /// <summary>
    /// K12.5 – Optional world-space TextMeshPro HUD that follows the active camera at ~1 m
    /// and color-codes current performance against <see cref="FrameRateMonitor.TargetFps"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class FrameRateHud : MonoBehaviour
    {
        [Header("References")]
        [SerializeField, Tooltip("Monitor providing FPS metrics. Auto-resolved if left unassigned.")]
        FrameRateMonitor m_Monitor;

        [SerializeField, Tooltip("Camera transform to follow. Falls back to Camera.main if unassigned.")]
        Transform m_TargetCamera;

        [SerializeField, Tooltip("World-space TextMeshPro label. A child TextMeshPro is created automatically if null.")]
        TMP_Text m_Label;

        [Header("Placement")]
        [SerializeField, Tooltip("Whether the HUD starts visible.")]
        bool m_Visible = true;

        [SerializeField, Min(0.2f), Tooltip("Distance in meters in front of the camera.")]
        float m_DistanceMeters = 1.0f;

        [SerializeField, Tooltip("Local offset in camera space (meters) at the target distance.")]
        Vector3 m_LocalOffset = new Vector3(-0.2f, 0.18f, 0f);

        [SerializeField, Min(0f), Tooltip("Follow smoothing speed. 0 snaps immediately.")]
        float m_FollowSharpness = 10f;

        [Header("Display & Thresholds")]
        [SerializeField, Min(0.05f), Tooltip("Seconds between HUD text refreshes.")]
        float m_RefreshIntervalSeconds = 0.25f;

        [SerializeField, Range(0.5f, 1f), Tooltip("Fraction of target FPS required for green status.")]
        float m_GoodRatio = 0.95f;

        [SerializeField, Range(0.3f, 0.95f), Tooltip("Fraction of target FPS required for yellow status; below is red.")]
        float m_WarningRatio = 0.75f;

        [SerializeField] Color m_GoodColor = new Color(0.3f, 0.95f, 0.45f, 1f);
        [SerializeField] Color m_WarningColor = new Color(1f, 0.85f, 0.25f, 1f);
        [SerializeField] Color m_CriticalColor = new Color(1f, 0.32f, 0.32f, 1f);

        float m_RefreshTimer;
        bool m_HasSnapped;

        public bool IsVisible => m_Visible;

        void Awake()
        {
            if (m_Monitor == null)
                m_Monitor = GetComponent<FrameRateMonitor>() ?? FindFirstObjectByType<FrameRateMonitor>();

            EnsureLabel();
        }

        void OnEnable()
        {
            ApplyVisibility();
            m_RefreshTimer = m_RefreshIntervalSeconds;
        }

        void OnDisable()
        {
            if (m_Label != null)
                m_Label.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!m_Visible || m_Label == null)
                return;

            UpdatePlacement();

            m_RefreshTimer += Time.unscaledDeltaTime;
            if (m_RefreshTimer < m_RefreshIntervalSeconds)
                return;

            m_RefreshTimer = 0f;
            UpdateLabel();
        }

        /// <summary>Shows or hides the HUD label.</summary>
        public void SetVisible(bool visible)
        {
            m_Visible = visible;
            if (!visible)
                m_HasSnapped = false;

            ApplyVisibility();
        }

        /// <summary>Toggles HUD visibility on or off.</summary>
        public void ToggleVisibility() => SetVisible(!m_Visible);

        /// <summary>Returns green, yellow, or red by comparing <paramref name="currentFps"/> to <paramref name="targetFps"/>.</summary>
        public Color EvaluateStatusColor(float currentFps, float targetFps)
        {
            if (targetFps <= 0f)
                return m_GoodColor;

            var ratio = currentFps / targetFps;
            if (ratio >= m_GoodRatio)
                return m_GoodColor;
            if (ratio >= m_WarningRatio)
                return m_WarningColor;

            return m_CriticalColor;
        }

        void UpdatePlacement()
        {
            var cam = ResolveCamera();
            if (cam == null)
                return;

            var desiredPosition = cam.position
                + cam.forward * m_DistanceMeters
                + cam.right * m_LocalOffset.x
                + cam.up * m_LocalOffset.y
                + cam.forward * m_LocalOffset.z;

            var desiredRotation = Quaternion.LookRotation(desiredPosition - cam.position, cam.up);

            if (!m_HasSnapped || m_FollowSharpness <= 0f)
            {
                m_Label.transform.SetPositionAndRotation(desiredPosition, desiredRotation);
                m_HasSnapped = true;
                return;
            }

            var blend = 1f - Mathf.Exp(-m_FollowSharpness * Time.unscaledDeltaTime);
            m_Label.transform.position = Vector3.Lerp(m_Label.transform.position, desiredPosition, blend);
            m_Label.transform.rotation = Quaternion.Slerp(m_Label.transform.rotation, desiredRotation, blend);
        }

        void UpdateLabel()
        {
            if (m_Monitor == null)
            {
                m_Label.text = "FPS: -- (No FrameRateMonitor)";
                m_Label.color = m_WarningColor;
                return;
            }

            if (!m_Monitor.HasSamples)
            {
                m_Label.text = "FPS: sampling...";
                m_Label.color = m_WarningColor;
                return;
            }

            var avg = m_Monitor.AverageFps;
            var low = m_Monitor.OnePercentLowFps;
            var maxMs = m_Monitor.MaxFrameTimeMs;
            var target = m_Monitor.TargetFps;

            m_Label.text = $"FPS {avg:F0} / {target:F0}\n1% Low {low:F0}\nMax {maxMs:F1} ms";
            m_Label.color = EvaluateStatusColor(avg, target);
        }

        Transform ResolveCamera()
        {
            if (m_TargetCamera != null)
                return m_TargetCamera;

            var mainCamera = Camera.main;
            if (mainCamera != null)
                m_TargetCamera = mainCamera.transform;

            return m_TargetCamera;
        }

        void EnsureLabel()
        {
            if (m_Label != null)
                return;

            var labelObject = new GameObject("FrameRateHudLabel");
            labelObject.transform.SetParent(transform, false);

            var tmp = labelObject.AddComponent<TextMeshPro>();
            tmp.fontSize = 0.45f;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(0.6f, 0.25f);
            tmp.text = "FPS: --";

            m_Label = tmp;
        }

        void ApplyVisibility()
        {
            if (m_Label != null)
                m_Label.gameObject.SetActive(isActiveAndEnabled && m_Visible);
        }
    }
}
