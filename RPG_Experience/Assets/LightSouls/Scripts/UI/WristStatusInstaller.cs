using LightSouls.Interaction;
using LightSouls.Player;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.UI
{
    /// <summary>
    /// Health and mana on the left wrist in every scene: only the village was built with it, so the forest and the mine
    /// showed nothing. When a scene loads and its rig has no wrist status, the prefab from the gear catalog is put on the
    /// Left Controller at the same pose the village uses and bound to the scene's PlayerStats.
    /// </summary>
    public static class WristStatusInstaller
    {
        static readonly Vector3 k_LocalPosition = new Vector3(0f, 0.0165f, -0.055f);
        static readonly Quaternion k_LocalRotation = new Quaternion(0.57357645f, 0f, 0f, 0.81915206f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AddMissing();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddMissing();

        static void AddMissing()
        {
            var prefab = GearCatalog.Instance != null ? GearCatalog.Instance.WristStatusPrefab : null;
            if (prefab == null)
                return;

            foreach (var origin in Object.FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
            {
                if (origin.GetComponentInChildren<WristStatusView>(true) != null)
                    continue;
                Transform left = null;
                foreach (var t in origin.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Left Controller")
                    {
                        left = t;
                        break;
                    }
                var stats = origin.GetComponentInChildren<PlayerStats>(true);
                if (stats == null)
                    stats = Object.FindFirstObjectByType<PlayerStats>();
                if (left == null || stats == null)
                    continue;

                // Built under an inactive holder, so the view is bound before its OnEnable checks for the stats.
                var holder = new GameObject("Wrist Status Holder");
                holder.SetActive(false);
                var wrist = Object.Instantiate(prefab, holder.transform);
                wrist.name = "WristStatus";
                foreach (var view in wrist.GetComponentsInChildren<WristStatusView>(true))
                    view.Bind(stats);
                wrist.transform.SetParent(left, false);
                wrist.transform.SetLocalPositionAndRotation(k_LocalPosition, k_LocalRotation);
                Object.Destroy(holder);
            }
        }
    }
}
