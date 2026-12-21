using UnityEngine;

namespace LightSouls.Interaction
{
    /// <summary>
    /// Every quest weapon the player can carry between scenes, by id. Loaded from Resources so any scene can hand the
    /// carried gear back to the player (see <see cref="PlayerInventory"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "LightSouls/Gear Catalog", fileName = "GearCatalog")]
    public sealed class GearCatalog : ScriptableObject
    {
        public const string ResourcePath = "GearCatalog";

        [SerializeField] QuestGearPickup[] m_Prefabs = System.Array.Empty<QuestGearPickup>();
        [SerializeField, Tooltip("Potions the player can carry on the belt between scenes (PotionBelt), found by their PotionDefinition.")]
        LightSouls.Potions.PotionBottle[] m_PotionPrefabs = System.Array.Empty<LightSouls.Potions.PotionBottle>();
        [SerializeField, Tooltip("Fonts of the in-game pause menu (InGameMenu): titles and body text.")]
        TMPro.TMP_FontAsset m_MenuTitleFont;
        [SerializeField] TMPro.TMP_FontAsset m_MenuBodyFont;
        [SerializeField, Tooltip("Health and mana on the left wrist; put on any rig that lacks one (see WristStatusInstaller).")]
        GameObject m_WristStatusPrefab;

        public QuestGearPickup[] Prefabs => m_Prefabs;
        public GameObject WristStatusPrefab => m_WristStatusPrefab;
        public LightSouls.Potions.PotionBottle[] PotionPrefabs => m_PotionPrefabs;
        public TMPro.TMP_FontAsset MenuTitleFont => m_MenuTitleFont;
        public TMPro.TMP_FontAsset MenuBodyFont => m_MenuBodyFont;

        /// <summary>The potion prefab holding <paramref name="definition"/>, or null.</summary>
        public LightSouls.Potions.PotionBottle FindPotion(LightSouls.Potions.PotionDefinition definition)
        {
            if (definition == null)
                return null;
            foreach (var prefab in m_PotionPrefabs)
                if (prefab != null && prefab.Definition == definition)
                    return prefab;
            return null;
        }

        public QuestGearPickup Find(string id)
        {
            foreach (var prefab in m_Prefabs)
                if (prefab != null && prefab.Id == id)
                    return prefab;
            return null;
        }

        static GearCatalog s_Instance;

        public static GearCatalog Instance => s_Instance != null ? s_Instance : s_Instance = Resources.Load<GearCatalog>(ResourcePath);
    }
}
