using LightSouls.Quest;
using UnityEngine;

namespace LightSouls.Interaction
{
    [DisallowMultipleComponent]
    public sealed class SceneLoadout : MonoBehaviour
    {
        [SerializeField] QuestGearPickup[] m_Prefabs;
        [SerializeField] Transform[] m_Anchors;

        /// <summary>Ids of the gear this scene can hand out.</summary>
        public System.Collections.Generic.IEnumerable<string> GearIds
        {
            get
            {
                foreach (var prefab in m_Prefabs)
                    if (prefab != null)
                        yield return prefab.Id;
            }
        }

        /// <summary>Superseded by <see cref="PlayerInventory"/>, which keeps carried gear on the left hand. Kept for old scenes.</summary>
        [SerializeField] bool m_SpawnAtAnchors;

        void Start()
        {
            if (!m_SpawnAtAnchors)
                return;
            for (var index = 0; index < m_Prefabs.Length; ++index)
            {
                var prefab = m_Prefabs[index];
                if (!WolfQuestRun.HasGear(prefab.Id))
                    continue;
                var anchor = m_Anchors[index];
                Instantiate(prefab, anchor.position, anchor.rotation);
            }
        }
    }
}
