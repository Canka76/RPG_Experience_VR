using UnityEngine;
using UnityEngine.AI;

namespace LightSouls.Combat
{
    /// <summary>Registers the editor-baked wolf arena navigation data while its scene is active.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class WolfArenaNavigation : MonoBehaviour
    {
        [SerializeField] NavMeshData m_Data;
        NavMeshDataInstance m_Instance;

        void OnEnable()
        {
            if (m_Data != null)
                m_Instance = NavMesh.AddNavMeshData(m_Data);
        }

        void OnDisable()
        {
            if (m_Instance.valid)
                m_Instance.Remove();
        }
    }
}
