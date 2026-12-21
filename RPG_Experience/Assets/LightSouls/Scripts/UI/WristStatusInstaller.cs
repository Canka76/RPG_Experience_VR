using LightSouls.Interaction;
using LightSouls.Player;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.UI
{
    /// <summary>
    /// Health and mana over the left controller in every scene: only the village was built with it, so the forest and
    /// the mine showed nothing. When a scene loads and its rig has no wrist status, the prefab from the gear catalog is put
    /// on the Left Controller and bound to the scene's PlayerStats. Every wrist status (the village's too) floats a little
    /// above the controller and turns to face the player: the old pose sat almost flat inside the controller model.
    /// </summary>
    public static class WristStatusInstaller
    {
        static readonly Vector3 k_LocalPosition = new Vector3(0f, 0.075f, -0.02f);
        const float k_Scale = 0.0009f;   // 18 x 7 cm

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
                var existing = origin.GetComponentInChildren<WristStatusView>(true);
                if (existing != null)
                {
                    Place(existing.transform);
                    continue;
                }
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
                Place(wrist.transform);
                Object.Destroy(holder);
            }
        }

        static void Place(Transform wrist)
        {
            wrist.localPosition = k_LocalPosition;
            wrist.localScale = Vector3.one * k_Scale;
            if (wrist.GetComponent<FaceViewer>() == null)
                wrist.gameObject.AddComponent<FaceViewer>();
        }
    }
}
