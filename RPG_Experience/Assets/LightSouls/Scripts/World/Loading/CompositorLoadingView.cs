using Unity.XR.CompositionLayers;
using Unity.XR.CompositionLayers.Extensions;
using Unity.XR.CompositionLayers.Layers;
using Unity.XR.CompositionLayers.Services;
using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – The panel as an OpenXR quad composition layer. The <see cref="LoadingPanel"/> card sits in a hidden
    /// "studio" far below the world, where a small orthographic camera renders it into a <see cref="RenderTexture"/>; a
    /// <see cref="CompositionLayer"/> (quad, in front of the eye layer) shows that texture. The headset's compositor draws
    /// the quad at its tracking-space pose every display frame, so the panel stays sharp and steady even when the main
    /// thread stalls during scene activation. The eye buffer behind it stays black (the eye camera draws nothing).
    /// Chosen by <see cref="LoadingViewFactory"/> only when <see cref="CompositionLayerSupport.IsActive"/>.
    /// </summary>
    public sealed class CompositorLoadingView : LoadingViewBase
    {
        const int k_TextureWidth = 1280;
        static readonly Vector3 k_StudioPosition = new Vector3(0f, -5000f, 0f);   // beyond any far clip plane

        Camera m_StudioCamera;
        RenderTexture m_Texture;
        CompositionLayer m_Layer;

        public override string Kind => "compositor";

        public override int CameraLayerMask => 0;

        protected override Transform Placed => m_Layer != null ? m_Layer.transform : null;

        public static CompositorLoadingView Create(Transform parent, LoadingScreenSettings settings, int layer)
        {
            var go = new GameObject("Loading Panel (compositor)");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<CompositorLoadingView>();
            view.Build(settings, layer);
            return view;
        }

        void Build(LoadingScreenSettings settings, int layer)
        {
            var size = LoadingPanel.SizeMeters;
            var height = Mathf.RoundToInt(k_TextureWidth * size.y / size.x);
            m_Texture = new RenderTexture(k_TextureWidth, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Loading Panel",
                useMipMap = false,
                antiAliasing = 1,
            };
            m_Texture.Create();

            var studio = new GameObject("Studio").transform;
            studio.SetParent(transform, false);
            studio.position = k_StudioPosition;
            var panel = LoadingPanel.Build(studio, settings, layer, drawOnTop: false);

            var cameraObject = new GameObject("Studio Camera");
            cameraObject.transform.SetParent(studio, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0f, -1f);
            m_StudioCamera = cameraObject.AddComponent<Camera>();
            m_StudioCamera.orthographic = true;
            m_StudioCamera.orthographicSize = size.y * 0.5f;
            m_StudioCamera.aspect = size.x / size.y;
            m_StudioCamera.nearClipPlane = 0.1f;
            m_StudioCamera.farClipPlane = 2f;
            m_StudioCamera.cullingMask = 1 << layer;
            m_StudioCamera.clearFlags = CameraClearFlags.SolidColor;
            m_StudioCamera.backgroundColor = Color.black;   // opaque: the eye layer behind the quad is black too
            m_StudioCamera.stereoTargetEye = StereoTargetEyeMask.None;
            m_StudioCamera.allowHDR = false;
            m_StudioCamera.allowMSAA = false;
            m_StudioCamera.useOcclusionCulling = false;
            m_StudioCamera.targetTexture = m_Texture;

            // Configure while inactive: the layer registers with the manager on enable, fully set up.
            var layerObject = new GameObject("Loading Quad Layer");
            layerObject.SetActive(false);
            layerObject.transform.SetParent(transform, false);
            m_Layer = layerObject.AddComponent<CompositionLayer>();
            var quad = (QuadLayerData)CompositionLayerUtils.CreateLayerData(typeof(QuadLayerData));
            quad.Size = size;
            quad.ApplyTransformScale = false;
            m_Layer.ChangeLayerDataType(quad);
            var textures = layerObject.AddComponent<TexturesExtension>();
            textures.sourceTexture = TexturesExtension.SourceTextureEnum.LocalTexture;
            textures.TargetEye = TexturesExtension.TargetEyeEnum.Both;
            textures.LeftTexture = m_Texture;
            layerObject.SetActive(true);

            Initialize(panel, settings);
        }

        public override void Dispose()
        {
            if (m_Layer != null)
                m_Layer.gameObject.SetActive(false);   // tell the compositor first: no frame with a released texture
            if (m_StudioCamera != null)
                m_StudioCamera.targetTexture = null;
            if (m_Texture != null)
            {
                m_Texture.Release();
                Destroy(m_Texture);
                m_Texture = null;
            }
            base.Dispose();
        }
    }
}
