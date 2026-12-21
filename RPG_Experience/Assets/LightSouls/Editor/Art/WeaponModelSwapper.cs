using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu "LightSouls/Art/Swap Weapon Models (Sword + Staff)": replaces the primitive placeholder visuals of the quest
    /// weapons with realistic CC0 art (<see cref="SwordModelSwap"/>, <see cref="StaffModelSwap"/>). Prefab roots, their
    /// components and the children the scripts use (Handle, Blade, Blade Tip, Grip, Focus, Staff Tip) are kept; only
    /// visuals, collider sizes and tip positions change. Safe to run again: assets are updated in place.
    /// </summary>
    public static class WeaponModelSwapper
    {
        public const string MenuPath = "LightSouls/Art/Swap Weapon Models (Sword + Staff)";

        [MenuItem(MenuPath)]
        public static void SwapWeaponModels()
        {
            var sword = SwordModelSwap.Apply();
            var staff = StaffModelSwap.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Weapons] Sword: {(sword ? "swapped" : "FAILED")} ({SwordModelSwap.PrefabPath}). " +
                      $"Staff: {(staff ? "swapped" : "FAILED")} ({StaffModelSwap.PrefabPath}).");
        }
    }
}
