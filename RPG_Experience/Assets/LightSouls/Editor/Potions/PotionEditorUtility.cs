using LightSouls.Potions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K5.4 – Shared layout conventions and helpers for the potion editor tools
    /// (<see cref="PotionAssetBuilder"/>, <see cref="PotionModelSwapper"/>):
    /// logic on the prefab root, the model under a child named "Visual", the bottle opening at "Spout".
    /// </summary>
    internal static class PotionEditorUtility
    {
        public const string DataFolder = "Assets/LightSouls/Data/Potions";
        public const string PrefabFolder = "Assets/LightSouls/Prefabs/Potions";
        public const string VisualName = "Visual";
        public const string SpoutName = "Spout";
        public const string LiquidKeyword = "liquid";

        const int k_CapsuleAxisY = 1;
        const string k_LitShader = "Universal Render Pipeline/Lit";
        const string k_FallbackLitShader = "Standard";
        const float k_LiquidAlpha = 0.8f;
        const float k_LiquidSmoothness = 0.95f;
        const float k_LiquidEmissionIntensity = 0.25f;

        /// <summary>
        /// Configures a plain, glossy, translucent, softly glowing URP/Lit liquid material (no base texture,
        /// rendered just before outer glass at queue 2999 so sorting inside the clear bottle stays clean).
        /// </summary>
        public static void ConfigureLiquidMaterial(Material material, Color color)
        {
            if (material == null)
                return;

            var shader = Shader.Find(k_LitShader) ?? Shader.Find(k_FallbackLitShader);
            if (shader != null)
                material.shader = shader;

            var baseColor = new Color(color.r, color.g, color.b, k_LiquidAlpha);
            material.SetTexture("_BaseMap", null);
            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_Color", baseColor);
            material.SetTexture("_BumpMap", null);
            material.SetTexture("_MetallicGlossMap", null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", k_LiquidSmoothness);

            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.renderQueue = (int)RenderQueue.Transparent - 1;

            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor("_EmissionColor", new Color(color.r, color.g, color.b, 1f) * k_LiquidEmissionIntensity);

            EditorUtility.SetDirty(material);
        }

        /// <summary>Assigns a private serialized object reference (e.g. "m_Spout") without Undo (asset editing).</summary>
        public static void SetReference(Object target, string propertyName, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[Potions] '{target.GetType().Name}' has no serialized field '{propertyName}'.", target);
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Sizes the root's CapsuleCollider (Y axis) around all renderers under <paramref name="visual"/>
        /// and moves the "Spout" child to the top centre of the model. Returns false if the visual has no renderers.
        /// </summary>
        public static bool FitToVisual(Transform root, Transform visual)
        {
            if (!RendererBoundsUtility.TryGetBounds(root, visual, out var bounds))
                return false;

            if (root.TryGetComponent<CapsuleCollider>(out var capsule))
            {
                capsule.direction = k_CapsuleAxisY;
                capsule.center = bounds.center;
                capsule.height = bounds.size.y;
                capsule.radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            }

            var spout = root.Find(SpoutName);
            if (spout != null)
                spout.localPosition = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);

            return true;
        }

        /// <summary>
        /// Hooks a new <paramref name="visual"/> up to the prefab root: points PotionLiquidTint at <paramref name="liquid"/>,
        /// sets XRGrabInteractable's predicted visuals (only if the visual has no colliders, an XRI requirement) and refits
        /// the collider and spout via <see cref="FitToVisual"/>.
        /// </summary>
        public static void BindVisual(Transform root, Transform visual, Renderer liquid)
        {
            if (root.TryGetComponent<PotionLiquidTint>(out var tint))
                SetReference(tint, "m_LiquidRenderer", liquid);

            var hasColliders = visual.GetComponentInChildren<Collider>(true) != null;
            if (root.TryGetComponent<XRGrabInteractable>(out var grab))
                grab.predictedVisualsTransform = hasColliders ? null : visual;

            FitToVisual(root, visual);
        }

        /// <summary>Destroys the root's "Visual" child (if any) and returns its sibling index, so a replacement can take its place.</summary>
        public static int RemoveVisual(Transform root)
        {
            var oldVisual = root.Find(VisualName);
            if (oldVisual == null)
                return 0;

            var siblingIndex = oldVisual.GetSiblingIndex();
            Object.DestroyImmediate(oldVisual.gameObject);
            return siblingIndex;
        }
    }
}
