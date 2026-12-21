using Unity.XR.CompositionLayers.Services;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – Whether OpenXR composition layers really work right now: the OpenXR loader is the active XR loader, its
    /// display is running (a headset or Link, not the Editor alone or the XR Device Simulator), the "Composition Layers
    /// Support" OpenXR feature is enabled for this platform, and the OpenXR session has installed its layer provider.
    /// </summary>
    public static class CompositionLayerSupport
    {
        /// <summary>True when a quad composition layer will be drawn by the headset's compositor.</summary>
        public static bool IsActive => Explain() == null;

        /// <summary>Null when <see cref="IsActive"/>; otherwise why not (for the log).</summary>
        public static string Explain()
        {
            var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            var loader = manager != null ? manager.activeLoader as OpenXRLoader : null;
            if (loader == null)
                return "no active OpenXR loader";
            if (!FrameBudget.TryGetRefreshRate(out _))
                return "no running XR display";

            var feature = OpenXRSettings.Instance != null ? OpenXRSettings.Instance.GetFeature<OpenXRCompositionLayersFeature>() : null;
            if (feature == null || !feature.enabled)
                return "OpenXR feature 'Composition Layers Support' is not enabled";

            // Set in the feature's OnSessionBegin; only touched once OpenXR is running, so it never starts a manager in vain.
            var layers = CompositionLayerManager.Instance;
            if (layers == null || !(layers.LayerProvider is OpenXRLayerProvider))
                return "no OpenXR layer provider (session not begun)";
            return null;
        }
    }
}
