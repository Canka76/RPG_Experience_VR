using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Fades the VR view to a colour and back. Lives on the camera and draws a small
    /// unlit sphere around the eyes (both eyes see it, unlike a screen-space overlay).
    /// Create it on demand with <see cref="GetOrCreate"/>; run <see cref="FadeOut"/> / <see cref="FadeIn"/> as coroutines.
    /// </summary>
    [DisallowMultipleComponent]
    public class ScreenFader : MonoBehaviour
    {
        // "Universal Render Pipeline/Unlit" supports GPU instancing (required for Single-Pass Instanced VR stereo).
        // URP 17's Unlit.shader has no _ZTest property, so we draw the interior of a tight eye-centred sphere
        // (CullMode.Front) at overlay queue 5000 to cover everything in both eyes without depth clipping.
        public const string DefaultShaderName = "Universal Render Pipeline/Unlit";
        const int k_OverlayRenderQueue = 5000;
        const float k_MinRadiusOverNearClip = 1.5f;

        static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int s_SurfaceId = Shader.PropertyToID("_Surface");
        static readonly int s_BlendId = Shader.PropertyToID("_Blend");
        static readonly int s_CullId = Shader.PropertyToID("_Cull");
        static readonly int s_SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int s_DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int s_SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
        static readonly int s_DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
        static readonly int s_ZWriteId = Shader.PropertyToID("_ZWrite");

        [SerializeField, Tooltip("Optional URP transparent fade material (Cull Front, alpha from _BaseColor). Empty = runtime URP/Unlit fallback.")]
        Material m_Material;

        [SerializeField, Min(0.01f), Tooltip("Radius of the fade sphere around the camera in metres. Anything closer than this stays visible.")]
        float m_Radius = 0.05f;

        [SerializeField, Tooltip("Colour the view fades to. Alpha is ignored.")]
        Color m_Color = Color.black;

        Renderer m_Renderer;
        Material m_RuntimeMaterial;
        bool m_SetupFailed;
        float m_Alpha;
        int m_FadeVersion;

        /// <summary>0 = fully visible scene, 1 = fully covered.</summary>
        public float Alpha => m_Alpha;

        public Color Color
        {
            get => m_Color;
            set
            {
                m_Color = value;
                ApplyAlpha();
            }
        }

        /// <summary>
        /// Returns the fader on <paramref name="targetCamera"/>, adding one if needed. Null when no camera is given.
        /// When <paramref name="fadeMaterial"/> is non-null, assigns it to the fader.
        /// </summary>
        public static ScreenFader GetOrCreate(Camera targetCamera, Material fadeMaterial = null)
        {
            if (targetCamera == null)
                return null;

            var fader = targetCamera.TryGetComponent(out ScreenFader existing)
                ? existing
                : targetCamera.gameObject.AddComponent<ScreenFader>();

            if (fadeMaterial != null)
                fader.SetMaterial(fadeMaterial);

            return fader;
        }

        /// <summary>Configures a URP Unlit material for single-pass instanced inside-sphere screen fading.</summary>
        public static void ConfigureFadeMaterial(Material material)
        {
            if (material == null)
                return;

            material.SetFloat(s_SurfaceId, 1f);
            material.SetFloat(s_BlendId, 0f);
            material.SetFloat(s_CullId, (float)CullMode.Front);
            material.SetFloat(s_SrcBlendId, (float)BlendMode.SrcAlpha);
            material.SetFloat(s_DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat(s_SrcBlendAlphaId, (float)BlendMode.One);
            material.SetFloat(s_DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat(s_ZWriteId, 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = k_OverlayRenderQueue;
            material.enableInstancing = true;
        }

        /// <summary>Replaces the template fade material, rebuilding the runtime material if already created.</summary>
        public void SetMaterial(Material material)
        {
            if (m_Material == material && m_RuntimeMaterial != null)
                return;

            m_Material = material;
            if (m_Renderer == null)
                return;

            if (m_RuntimeMaterial != null)
            {
                Destroy(m_RuntimeMaterial);
                m_RuntimeMaterial = null;
            }

            m_SetupFailed = false;
            m_RuntimeMaterial = CreateMaterial();
            if (m_RuntimeMaterial == null)
            {
                m_SetupFailed = true;
                m_Renderer.enabled = false;
                return;
            }

            m_Renderer.sharedMaterial = m_RuntimeMaterial;
            ApplyAlpha();
        }

        void OnDestroy()
        {
            if (m_Renderer != null)
                Destroy(m_Renderer.gameObject);

            if (m_RuntimeMaterial != null)
                Destroy(m_RuntimeMaterial);
        }

        /// <summary>Fades to fully covered.</summary>
        public IEnumerator FadeOut(float duration) => FadeTo(1f, duration);

        /// <summary>Fades back to the clear scene.</summary>
        public IEnumerator FadeIn(float duration) => FadeTo(0f, duration);

        /// <summary>Fades to <paramref name="targetAlpha"/>. A newer fade call cancels a running one. Uses unscaled time.</summary>
        public IEnumerator FadeTo(float targetAlpha, float duration)
        {
            var version = ++m_FadeVersion;
            var startAlpha = m_Alpha;
            targetAlpha = Mathf.Clamp01(targetAlpha);

            for (var elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                if (version != m_FadeVersion)
                    yield break;

                SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration));
                yield return null;
            }

            if (version == m_FadeVersion)
                SetAlpha(targetAlpha);
        }

        /// <summary>Sets the cover instantly (e.g. start fully black after a scene load).</summary>
        public void SetAlpha(float alpha)
        {
            m_Alpha = Mathf.Clamp01(alpha);
            ApplyAlpha();
        }

        void ApplyAlpha()
        {
            EnsureOverlay();
            if (m_Renderer == null || m_RuntimeMaterial == null)
                return;

            var color = m_Color;
            color.a = m_Alpha;
            if (m_RuntimeMaterial.HasProperty(s_BaseColorId))
                m_RuntimeMaterial.SetColor(s_BaseColorId, color);
            else
                m_RuntimeMaterial.color = color;

            m_Renderer.enabled = m_Alpha > 0f;
        }

        void EnsureOverlay()
        {
            if (m_Renderer != null || m_SetupFailed)
                return;

            m_RuntimeMaterial = CreateMaterial();
            if (m_RuntimeMaterial == null)
            {
                m_SetupFailed = true; // logged once in CreateMaterial; fades become no-ops
                return;
            }

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "ScreenFadeSphere";
            // The fade sphere must never block rays, triggers or the character controller.
            if (sphere.TryGetComponent<Collider>(out var sphereCollider))
            {
                sphereCollider.enabled = false;
                Destroy(sphereCollider);
            }

            var nearClip = TryGetComponent(out Camera ownCamera) ? ownCamera.nearClipPlane : 0f;
            var radius = Mathf.Max(m_Radius, nearClip * k_MinRadiusOverNearClip);

            var sphereTransform = sphere.transform;
            sphereTransform.SetParent(transform, false);
            sphereTransform.localPosition = Vector3.zero;
            sphereTransform.localRotation = Quaternion.identity;
            sphereTransform.localScale = Vector3.one * (radius * 2f); // primitive sphere has a 0.5 m radius at scale 1

            m_Renderer = sphere.GetComponent<Renderer>();
            m_Renderer.sharedMaterial = m_RuntimeMaterial;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.lightProbeUsage = LightProbeUsage.Off;
            m_Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            m_Renderer.enabled = m_Alpha > 0f;
        }

        Material CreateMaterial()
        {
            // Never mutate an assigned material asset; always work on an owned runtime copy
            // (destroyed in OnDestroy) so entering Play mode never dirties shared project assets.
            if (m_Material != null)
            {
                return new Material(m_Material)
                {
                    name = "ScreenFade (runtime)"
                };
            }

            var shader = Shader.Find(DefaultShaderName);
            if (shader == null)
            {
                Debug.LogError($"[ScreenFader] Shader '{DefaultShaderName}' not found; assign a fade material on '{name}'.", this);
                return null;
            }

            var fallback = new Material(shader)
            {
                name = "ScreenFade (runtime)"
            };
            ConfigureFadeMaterial(fallback);
            return fallback;
        }
    }
}
