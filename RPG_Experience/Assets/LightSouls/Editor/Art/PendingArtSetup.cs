using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Applies the one-time art steps by itself after scripts load, so nobody has to remember the menus: the saber on
    /// the quest sword (with its grip attach), the ruby staff on the quest staff and the Hit state on the enemy animators.
    /// Each step runs only while its result is missing (no "Saber_Model" or "Grip Attach Upright" under QuestSword, no "Staff Model" under QuestStaff, no "Hit"
    /// trigger on the goblin controller), never in play mode. The menus stay for running a step again by hand.
    /// </summary>
    [InitializeOnLoad]
    static class PendingArtSetup
    {
        const string k_SwordPrefab = "Assets/LightSouls/Prefabs/Gear/QuestSword.prefab";
        const string k_StaffPrefab = "Assets/LightSouls/Prefabs/Gear/QuestStaff.prefab";
        const string k_SaberTextures = "Assets/ThirdParty/PolyHaven/WoodenHandleSaber/textures";
        const string k_MinionController = "Assets/_Project/Art/Minions/Animation/AC_Minion.controller";

        static PendingArtSetup()
        {
            if (Application.isBatchMode)
                return;
            EditorApplication.delayCall += RunWhenIdle;
        }

        static void RunWhenIdle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunWhenIdle;
                return;
            }

            if (!HasChild(k_SwordPrefab, "Saber_Model") || !HasChild(k_SwordPrefab, QuestSwordModel.GripAttachName))
            {
                // The textures were first imported while they were still being written: import them again.
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { k_SaberTextures }))
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
                Debug.Log("[Art] Putting the saber model on the quest sword (one time).");
                QuestSwordModel.Apply();
            }

            if (!HasChild(k_StaffPrefab, "Staff Model"))
            {
                Debug.Log("[Art] Putting the ruby staff model on the quest staff (one time).");
                QuestStaffModel.Apply();
            }

            var minion = AssetDatabase.LoadAssetAtPath<AnimatorController>(k_MinionController);
            if (minion != null && minion.parameters.All(p => p.name != HitReactionSetup.Trigger))
            {
                Debug.Log("[Combat] Adding the Hit reaction to the enemy animators (one time).");
                HitReactionSetup.AddToAll();
            }
        }

        static bool HasChild(string prefabPath, string childName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            return prefab == null || prefab.transform.Find(childName) != null;
        }
    }
}
