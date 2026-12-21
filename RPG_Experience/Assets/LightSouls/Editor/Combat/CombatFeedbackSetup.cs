using LightSouls.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Player-side combat feedback wiring shared by the builders: the <see cref="PlayerDamageFeedback"/> hurt sound on
    /// the player rig. Enemy hit feedback (flash, flinch, health bar, damage numbers) is added by EnemyAI and BossAI
    /// themselves through <see cref="LightSouls.Combat.EnemyHitFeedback"/>.
    /// </summary>
    public static class CombatFeedbackSetup
    {
        const string k_SceneMenu = "LightSouls/Combat/Add Player Damage Feedback To Open Scene";

        /// <summary>The hurt sound on the player rig; nothing is added when it is already there.</summary>
        public static void AddPlayerDamageFeedback(PlayerStats stats)
        {
            if (stats != null && stats.GetComponentInChildren<PlayerDamageFeedback>(true) == null)
                stats.gameObject.AddComponent<PlayerDamageFeedback>();
        }

        [MenuItem(k_SceneMenu)]
        static void AddToOpenScene()
        {
            var stats = Object.FindFirstObjectByType<PlayerStats>(FindObjectsInactive.Include);
            AddPlayerDamageFeedback(stats);
            EditorSceneManager.MarkAllScenesDirty();
            Debug.Log(stats != null
                ? "[Combat] Player damage feedback added. Save the scene."
                : "[Combat] No PlayerStats in the open scene.");
        }
    }
}
