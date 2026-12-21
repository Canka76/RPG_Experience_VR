using UnityEngine;

namespace LightSouls.Rendering
{
    /// <summary>
    /// Swaps a renderer's material for a cheaper variant on mobile (Quest standalone) at load. Used where a surface's PC
    /// material is too expensive full-screen on a mobile GPU, e.g. the village ground's three-layer blend, which is
    /// swapped for a two-layer copy. Editor and PC keep the original. Only the shared material reference changes; no
    /// material is instanced.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    [DisallowMultipleComponent]
    public sealed class MobileMaterialSwap : MonoBehaviour
    {
        [SerializeField, Tooltip("Material used instead of the first material on mobile platforms.")]
        Material m_MobileMaterial;

        public Material MobileMaterial
        {
            get => m_MobileMaterial;
            set => m_MobileMaterial = value;
        }

        void Awake()
        {
            if (!Application.isMobilePlatform || m_MobileMaterial == null)
                return;
            var target = GetComponent<Renderer>();
            var materials = target.sharedMaterials;
            if (materials.Length == 0)
                return;
            materials[0] = m_MobileMaterial;
            target.sharedMaterials = materials;
        }
    }
}
