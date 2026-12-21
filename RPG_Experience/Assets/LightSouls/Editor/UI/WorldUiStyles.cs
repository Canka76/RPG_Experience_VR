using LightSouls.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu – The look of the world-space screens the builders lay out (main menu, ending): the project's SDF fonts
    /// (Cinzel Decorative titles, Spectral body; both carry the Turkish letters) and Unity's built-in UI skin sprites.
    /// Also the path of the credits text both screens show.
    /// </summary>
    public static class WorldUiStyles
    {
        public const string CreditsPath = "Assets/LightSouls/Data/Credits/Credits.txt";

        public static WorldUiStyle Create()
        {
            var title = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetBuilder.TitleFontAssetPath);
            var body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetBuilder.BodyFontAssetPath);
            if (title == null || body == null)
                Debug.LogWarning("[UI] Project fonts missing: run 'LightSouls/Art/Create TMP Font Assets'. Using TextMesh Pro's default font.");
            return new WorldUiStyle
            {
                TitleFont = title != null ? title : body,
                BodyFont = body,
                PanelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                ButtonSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                KnobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
            };
        }

        public static TextAsset LoadCredits()
        {
            var credits = AssetDatabase.LoadAssetAtPath<TextAsset>(CreditsPath);
            if (credits == null)
                Debug.LogWarning($"[UI] {CreditsPath} missing: the credits will be empty.");
            return credits;
        }
    }
}
