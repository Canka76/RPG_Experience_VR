using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu "LightSouls/Story/Play From Main Menu" (on by default): Play in the editor always starts in the MainMenu
    /// scene, whatever scene is open, the way the built game starts. Switch it off to press Play in the forest or the
    /// mine directly (their editor shortcuts then start the story there). Build Full Story Pass switches it on.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMainMenu
    {
        const string k_Menu = "LightSouls/Story/Play From Main Menu";
        const string k_Pref = "LightSouls.PlayFromMainMenu";

        static PlayFromMainMenu() => EditorApplication.delayCall += Apply;

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(k_Pref, true);
            set
            {
                EditorPrefs.SetBool(k_Pref, value);
                Apply();
            }
        }

        [MenuItem(k_Menu, false, 100)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Debug.Log(Enabled
                ? "[Story] Play now starts in the main menu (MainMenu)."
                : "[Story] Play now starts in the open scene.");
        }

        [MenuItem(k_Menu, true)]
        static bool ToggleValidate()
        {
            UnityEditor.Menu.SetChecked(k_Menu, Enabled);
            return true;
        }

        static void Apply()
        {
            var menu = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuBuilder.ScenePath) : null;
            if (Enabled && menu == null)
                Debug.LogWarning($"[Story] {MainMenuBuilder.ScenePath} not found: Play starts in the open scene. Run Build Full Story Pass.");
            EditorSceneManager.playModeStartScene = menu;
        }
    }
}
