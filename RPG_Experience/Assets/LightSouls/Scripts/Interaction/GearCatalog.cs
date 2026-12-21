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
        [SerializeField, Tooltip("Health and mana on the left wrist; put on any rig that lacks one (see WristStatusInstaller).")]
        GameObject m_WristStatusPrefab;

        public QuestGearPickup[] Prefabs => m_Prefabs;
        public GameObject WristStatusPrefab => m_WristStatusPrefab;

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
