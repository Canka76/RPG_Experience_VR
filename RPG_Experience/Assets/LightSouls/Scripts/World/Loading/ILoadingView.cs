using System.Collections;
using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – The panel the player looks at while a scene loads. Two implementations: <see cref="WorldSpaceLoadingView"/>
    /// (UGUI drawn by the eye camera) and <see cref="CompositorLoadingView"/> (an OpenXR quad layer drawn by the compositor,
    /// smooth even while the main thread hitches). <see cref="LoadingViewFactory"/> picks one.
    /// </summary>
    public interface ILoadingView
    {
        /// <summary>Short name for the log ("compositor", "world-space").</summary>
        string Kind { get; }

        /// <summary>The layers the eye camera must draw so this view shows (0 when the compositor draws it).</summary>
        int CameraLayerMask { get; }

        /// <summary>Fills in the text and starts fading the panel in, in front of <paramref name="head"/>.</summary>
        void Show(Transform head, LoadingHint hint, float fadeSeconds);

        /// <summary>Follows a new camera (the next scene's), keeping the panel where it was in tracking space.</summary>
        void Attach(Transform head);

        /// <summary>Target fill of the progress bar, 0–1. The bar eases towards it and never goes back.</summary>
        void SetProgress(float progress);

        /// <summary>Fades the panel out; then it can be destroyed.</summary>
        IEnumerator Hide(float fadeSeconds);

        /// <summary>Destroys the panel and everything it created.</summary>
        void Dispose();
    }
}
