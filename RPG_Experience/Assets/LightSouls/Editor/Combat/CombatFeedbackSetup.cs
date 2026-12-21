using LightSouls.Combat;
using LightSouls.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Hit feel wiring shared by the builders: <see cref="HitReaction"/> (+ <see cref="EnemyHealthBar"/> on regular
    /// enemies) and the player's <see cref="PlayerDamageFeedback"/>. The menus add them to the enemy prefabs or to the
    /// open scene; only what is missing is added.
    /// </summary>
    public static class CombatFeedbackSetup
    {
        const string k_PrefabMenu = "LightSouls/Combat/Add Hit Feedback To Enemy Prefabs";
        const string k_SceneMenu = "LightSouls/Combat/Add Hit Feedback To Open Scene";

        public const string BarBackMaterialPath = "Assets/LightSouls/Data/Materials/Combat/M_EnemyHealthBar_Back.mat";
        public const string BarFillMaterialPath = "Assets/LightSouls/Data/Materials/Combat/M_EnemyHealthBar_Fill.mat";

        static readonly string[] k_EnemyPrefabs =
        {
            "Assets/LightSouls/Prefabs/Combat/ArenaWolf.prefab",
            "Assets/LightSouls/Prefabs/Minions/Minion_Brute_Blue.prefab",
            "Assets/LightSouls/Prefabs/Minions/Minion_Brute_Red.prefab",
            "Assets/LightSouls/Prefabs/Minions/Minion_Caster_Blue.prefab",
            "Assets/LightSouls/Prefabs/Minions/Minion_Caster_Red.prefab",
        };

        /// <summary>Adds the hit reaction, and for a regular enemy the floating health bar.</summary>
        public static void AddHitFeedback(GameObject enemy, bool healthBar)
        {
            if (enemy.GetComponent<HitReaction>() == null)
                enemy.AddComponent<HitReaction>();
            if (!healthBar || enemy.GetComponent<EnemyHealthBar>() != null)
                return;

            var bar = enemy.AddComponent<EnemyHealthBar>();
            var so = new SerializedObject(bar);
            so.FindProperty("m_BackMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(BarBackMaterialPath);
            so.FindProperty("m_FillMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(BarFillMaterialPath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The hurt sound on the player rig.</summary>
        public static void AddPlayerDamageFeedback(PlayerStats stats)
        {
            if (stats != null && stats.GetComponentInChildren<PlayerDamageFeedback>(true) == null)
                stats.gameObject.AddComponent<PlayerDamageFeedback>();
        }

        [MenuItem(k_PrefabMenu)]
        static void AddToEnemyPrefabs()
        {
            foreach (var path in k_EnemyPrefabs)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                {
                    Debug.LogWarning($"[Combat] Missing enemy prefab '{path}'.");
                    continue;
                }

                var root = PrefabUtility.LoadPrefabContents(path);
                AddHitFeedback(root, healthBar: true);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Combat] Hit feedback added to the wolf and minion prefabs.");
        }

        /// <summary>Scene-built bosses (Alpha Wolf, Grukk) and the player; prefab instances get it from their prefab.</summary>
        [MenuItem(k_SceneMenu)]
        static void AddToOpenScene()
        {
            int added = 0;
            foreach (var boss in Object.FindObjectsByType<BossAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (boss.GetComponent<HitReaction>() != null)
                    continue;
                Undo.AddComponent<HitReaction>(boss.gameObject);
                added++;
            }
            foreach (var enemy in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(enemy) || enemy.GetComponent<HitReaction>() != null)
                    continue;
                AddHitFeedback(enemy.gameObject, healthBar: true);
                added++;
            }

            var stats = Object.FindFirstObjectByType<PlayerStats>(FindObjectsInactive.Include);
            AddPlayerDamageFeedback(stats);
            EditorSceneManager.MarkAllScenesDirty();
            Debug.Log($"[Combat] Hit feedback added to {added} enemies{(stats != null ? " and the player" : string.Empty)}. Save the scene.");
        }
    }
}
