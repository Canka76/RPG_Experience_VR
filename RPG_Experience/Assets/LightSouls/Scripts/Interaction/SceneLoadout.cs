using LightSouls.Quest;
using UnityEngine;

namespace LightSouls.Interaction
{
    [DisallowMultipleComponent]
    public sealed class SceneLoadout : MonoBehaviour
    {
        [SerializeField] QuestGearPickup[] m_Prefabs;
        [SerializeField] Transform[] m_Anchors;

        void Start()
        {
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
