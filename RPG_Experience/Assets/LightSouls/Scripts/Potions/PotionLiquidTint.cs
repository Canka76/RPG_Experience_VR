using UnityEngine;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.4 – Colours the bottle's liquid renderer with the potion's <see cref="PotionDefinition.LiquidColor"/>
    /// via a MaterialPropertyBlock, so any bottle model (placeholder or the artist's FBX) can share one
    /// material and still show red/blue liquid. Model-agnostic: only needs a reference to the liquid renderer.
    /// </summary>
    [RequireComponent(typeof(PotionBottle))]
    public class PotionLiquidTint : MonoBehaviour
    {
        static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit / Unlit
        static readonly int s_ColorId = Shader.PropertyToID("_Color");         // Built-in / legacy shaders
        static readonly int s_EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField, Tooltip("Renderer of the liquid inside the bottle (under 'Visual'). Empty = no tint.")]
        Renderer m_LiquidRenderer;

        [SerializeField, Min(0f), Tooltip("Emission intensity multiplier applied to the liquid colour for a subtle magical glow.")]
        float m_EmissionIntensity = 0.25f;

        PotionBottle m_Bottle;
        MaterialPropertyBlock m_PropertyBlock;

        void Awake() => m_Bottle = GetComponent<PotionBottle>();

        void Start() => Apply();

        /// <summary>Re-applies the tint (call after changing the bottle's definition at runtime).</summary>
        public void Apply()
        {
            if (m_LiquidRenderer == null || m_Bottle == null || m_Bottle.Definition == null)
                return;

            var liquidColor = m_Bottle.Definition.LiquidColor;
            var baseColor = new Color(liquidColor.r, liquidColor.g, liquidColor.b, GetMaterialAlpha());
            var emissionColor = new Color(liquidColor.r, liquidColor.g, liquidColor.b, 1f) * m_EmissionIntensity;

            m_PropertyBlock ??= new MaterialPropertyBlock();
            m_LiquidRenderer.GetPropertyBlock(m_PropertyBlock);
            m_PropertyBlock.SetColor(s_BaseColorId, baseColor);
            m_PropertyBlock.SetColor(s_ColorId, baseColor);
            m_PropertyBlock.SetColor(s_EmissionColorId, emissionColor);
            m_LiquidRenderer.SetPropertyBlock(m_PropertyBlock);
        }

        float GetMaterialAlpha()
        {
            var material = m_LiquidRenderer.sharedMaterial;
            return material != null && material.HasProperty(s_BaseColorId)
                ? material.GetColor(s_BaseColorId).a
                : 1f;
        }
    }
}
