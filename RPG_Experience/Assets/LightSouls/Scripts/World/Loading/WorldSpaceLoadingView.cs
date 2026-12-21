using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – The fallback panel: a world-space UGUI card the eye camera draws on its own layer
    /// (<see cref="LoadingViewFactory.Layer"/>) on black. It ignores depth and sorts after the fade sphere, so it stays
    /// visible while the camera renders the hidden world during the readiness phase. Used in the Editor, with the XR Device
    /// Simulator, and on runtimes without composition layers.
    /// </summary>
    public sealed class WorldSpaceLoadingView : LoadingViewBase
    {
        int m_Layer;

        public override string Kind => "world-space";

        public override int CameraLayerMask => 1 << m_Layer;

        protected override Transform Placed => Panel?.Canvas.transform;

        public static WorldSpaceLoadingView Create(Transform parent, LoadingScreenSettings settings, int layer)
        {
            var go = new GameObject("Loading Panel (world-space)");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<WorldSpaceLoadingView>();
            view.m_Layer = layer;
            view.Initialize(LoadingPanel.Build(go.transform, settings, layer, drawOnTop: true), settings);
            return view;
        }
    }
}
