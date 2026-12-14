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

        [SerializeField, Tooltip("Renderer of the liquid inside the bottle (under 'Visual'). Empty = no tint.")]
        Renderer m_LiquidRenderer;

        PotionBottle m_Bottle;
        MaterialPropertyBlock m_PropertyBlock;

        void Awake() => m_Bottle = GetComponent<PotionBottle>();

        void Start() => Apply();

        /// <summary>Re-applies the tint (call after changing the bottle's definition at runtime).</summary>
        public void Apply()
        {
            if (m_LiquidRenderer == null || m_Bottle == null || m_Bottle.Definition == null)
                return;

            var color = m_Bottle.Definition.LiquidColor;
            m_PropertyBlock ??= new MaterialPropertyBlock();
            m_LiquidRenderer.GetPropertyBlock(m_PropertyBlock);
            m_PropertyBlock.SetColor(s_BaseColorId, color);
            m_PropertyBlock.SetColor(s_ColorId, color);
            m_LiquidRenderer.SetPropertyBlock(m_PropertyBlock);
        }
    }
}
