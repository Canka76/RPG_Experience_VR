using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – The one place that decides which loading panel to build: the compositor quad layer when
    /// <see cref="CompositionLayerSupport"/> says OpenXR layers are live (and the settings allow it), else the world-space
    /// UGUI panel. Also owns the Unity layer the panel lives on.
    /// </summary>
    public static class LoadingViewFactory
    {
        /// <summary>Optional name of the panel's Unity layer in Tags &amp; Layers.</summary>
        public const string LayerName = "Loading";

        /// <summary>Unnamed layer used when no "Loading" layer exists (30 is the XR Simulation layer, 5 the UI layer).</summary>
        public const int FallbackLayer = 29;

        /// <summary>
        /// The layer the loading panel is drawn on. Its own layer, not "UI", so a menu or ending canvas still in the old
        /// scene does not show through the black next to it.
        /// </summary>
        public static int Layer
        {
            get
            {
                var layer = LayerMask.NameToLayer(LayerName);
                return layer >= 0 ? layer : FallbackLayer;
            }
        }

        /// <summary>Builds the panel under <paramref name="parent"/>; <paramref name="reason"/> says why the fallback was used.</summary>
        public static ILoadingView Create(Transform parent, LoadingScreenSettings settings, out string reason)
        {
            reason = settings.ViewMode == LoadingViewMode.WorldSpaceOnly ? "world-space forced in settings" : CompositionLayerSupport.Explain();
            if (reason == null)
            {
                try
                {
                    return CompositorLoadingView.Create(parent, settings, Layer);
                }
                catch (System.Exception exception)
                {
                    reason = "compositor layer failed: " + exception.Message;
                    Debug.LogWarning($"[Loading] Composition layer panel could not be created, using the world-space panel. {exception}");
                }
            }
            return WorldSpaceLoadingView.Create(parent, settings, Layer);
        }
    }
}
