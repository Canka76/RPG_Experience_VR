using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Marks where the player arrives in a scene after a <see cref="SceneTransitionDoor"/>.
    /// Position = floor point under the player's head, blue arrow (forward) = view direction.
    /// Several spawn points can coexist; doors pick one by <see cref="Id"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class SpawnPoint : MonoBehaviour
    {
        const float k_GizmoRadius = 0.3f;
        const float k_GizmoArrowLength = 0.6f;

        [SerializeField, Tooltip("Doors choose a spawn point by this id. Leave empty for the scene's default arrival point.")]
        string m_Id = string.Empty;

        public string Id => m_Id;

        /// <summary>
        /// Finds the spawn point with <paramref name="id"/> in the loaded scenes. Falls back to one with an empty id,
        /// then to any spawn point. Returns null when the scene has none.
        /// </summary>
        public static SpawnPoint Find(string id)
        {
            var all = FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None);
            if (all.Length == 0)
                return null;

            var wanted = id ?? string.Empty;
            SpawnPoint fallback = null;

            foreach (var spawnPoint in all)
            {
                if (string.Equals(spawnPoint.m_Id, wanted, System.StringComparison.Ordinal))
                    return spawnPoint;

                if (fallback == null && string.IsNullOrEmpty(spawnPoint.m_Id))
                    fallback = spawnPoint;
            }

            if (!string.IsNullOrEmpty(wanted))
                Debug.LogWarning($"[SpawnPoint] No spawn point with id '{wanted}'; using '{(fallback != null ? fallback : all[0]).name}'.");

            return fallback != null ? fallback : all[0];
        }

        void OnDrawGizmos()
        {
            var position = transform.position;
            var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(position, k_GizmoRadius);
            Gizmos.DrawLine(position, position + forward * k_GizmoArrowLength);
            Gizmos.DrawWireSphere(position + forward * k_GizmoArrowLength, k_GizmoRadius * 0.15f);
        }
    }
}
