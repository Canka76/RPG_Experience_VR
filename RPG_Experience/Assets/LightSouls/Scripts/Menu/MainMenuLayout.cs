using LightSouls.UI;
using TMPro;
using UnityEngine;

namespace LightSouls.Menu
{
    /// <summary>
    /// Menu – Lays out the main menu on one world-space canvas (1100 × 820 px at 1 mm per pixel: 1.1 × 0.82 m, read from
    /// about 1.7 m): the main panel (Başla, Ayarlar, Emeği Geçenler, Çıkış), the settings panel and the credits panel.
    /// Called by the editor's MainMenuBuilder; wires <see cref="MainMenuController"/> and <see cref="SettingsPanel"/>.
    /// </summary>
    public static class MainMenuLayout
    {
        public static readonly Vector2 CanvasSize = new Vector2(1100f, 820f);
        public const float MetersPerPixel = 0.001f;

        static readonly Vector2 k_MainButton = new Vector2(480f, 86f);
        static readonly Vector2 k_OptionButton = new Vector2(290f, 78f);
        const float k_LabelX = -330f;

        /// <summary>Builds the menu canvas under <paramref name="parent"/> and returns its controller.</summary>
        public static MainMenuController Build(Transform parent, WorldUiStyle style, TextAsset credits, string firstScene, string firstSpawnPoint)
        {
            var canvas = WorldUi.CreateCanvas("Menu Canvas", parent, CanvasSize, MetersPerPixel, interactive: true);
            var root = canvas.transform;
            WorldUi.CreatePanel("Backdrop", root, Vector2.zero, CanvasSize, style.PanelSprite, style.Panel);

            // ---- main
            var main = WorldUi.CreateFill("Main Panel", root);
            WorldUi.CreateText("Title", main, "LightSouls", new Vector2(0f, 300f), new Vector2(1000f, 130f), style.TitleFont, 96f, style.Title);
            WorldUi.CreateText("Subtitle", main, "Işıkköy'ün Son Işığı", new Vector2(0f, 210f), new Vector2(1000f, 60f), style.BodyFont, 44f, style.Body);
            var start = WorldUi.CreateButton("Başla", main, "Başla", new Vector2(0f, 90f), k_MainButton, style, 48f);
            var settings = WorldUi.CreateButton("Ayarlar", main, "Ayarlar", new Vector2(0f, -15f), k_MainButton, style);
            var creditsButton = WorldUi.CreateButton("Emeği Geçenler", main, "Emeği Geçenler", new Vector2(0f, -120f), k_MainButton, style);
            var quit = WorldUi.CreateButton("Çıkış", main, "Çıkış", new Vector2(0f, -225f), k_MainButton, style);
            WorldUi.CreateText("Hint", main, "Işınla işaret et, tetikle seç", new Vector2(0f, -340f), new Vector2(1000f, 44f), style.BodyFont, 28f, style.Dim);

            // ---- settings
            var settingsPanel = WorldUi.CreateFill("Settings Panel", root);
            WorldUi.CreateText("Title", settingsPanel, "Ayarlar", new Vector2(0f, 320f), new Vector2(1000f, 100f), style.TitleFont, 64f, style.Title);

            Label(settingsPanel, "Ses", 190f, style);
            var volume = WorldUi.CreateSlider("Ses Düzeyi", settingsPanel, new Vector2(40f, 190f), new Vector2(460f, 56f), 0f, 10f, true, style);
            var volumeValue = WorldUi.CreateText("Ses Değeri", settingsPanel, "%100", new Vector2(370f, 190f), new Vector2(140f, 60f), style.BodyFont, 40f, style.Body);

            Label(settingsPanel, "Dönüş", 60f, style);
            var snap = WorldUi.CreateButton("Adım Adım", settingsPanel, "Adım Adım", new Vector2(-20f, 60f), k_OptionButton, style, 38f);
            var continuous = WorldUi.CreateButton("Sürekli", settingsPanel, "Sürekli", new Vector2(290f, 60f), k_OptionButton, style, 38f);

            Label(settingsPanel, "Duruş", -70f, style);
            var standing = WorldUi.CreateButton("Ayakta", settingsPanel, "Ayakta", new Vector2(-20f, -70f), k_OptionButton, style, 38f);
            var seated = WorldUi.CreateButton("Oturarak", settingsPanel, "Oturarak", new Vector2(290f, -70f), k_OptionButton, style, 38f);
            WorldUi.CreateText("Not", settingsPanel, "Adım adım dönüş çoğu oyuncu için en rahatıdır. Oturarak oynarken görüş ayakta boyuna yükseltilir.",
                new Vector2(0f, -175f), new Vector2(900f, 90f), style.BodyFont, 28f, style.Dim);
            var settingsBack = WorldUi.CreateButton("Geri", settingsPanel, "Geri", new Vector2(0f, -310f), new Vector2(320f, 80f), style);

            var settingsView = settingsPanel.gameObject.AddComponent<SettingsPanel>();
            settingsView.Configure(volume, volumeValue, snap, continuous, standing, seated, style.ButtonSelected, style.Button);

            // ---- credits
            var creditsPanel = WorldUi.CreateFill("Credits Panel", root);
            WorldUi.CreateText("Title", creditsPanel, "Emeği Geçenler", new Vector2(0f, 330f), new Vector2(1000f, 100f), style.TitleFont, 60f, style.Title);
            WorldUi.CreateCreditsRoll("Credits", creditsPanel, new Vector2(0f, 10f), new Vector2(960f, 520f), credits, null, null, 34f, 45f, loop: true, style);
            var creditsBack = WorldUi.CreateButton("Geri", creditsPanel, "Geri", new Vector2(0f, -330f), new Vector2(320f, 80f), style);

            settingsPanel.gameObject.SetActive(false);
            creditsPanel.gameObject.SetActive(false);

            var controller = canvas.gameObject.AddComponent<MainMenuController>();
            controller.Configure(main.gameObject, settingsPanel.gameObject, creditsPanel.gameObject, start, settings, creditsButton, quit,
                new[] { settingsBack, creditsBack }, firstScene, firstSpawnPoint);
            return controller;
        }

        static void Label(Transform parent, string text, float y, WorldUiStyle style) =>
            WorldUi.CreateText(text, parent, text, new Vector2(k_LabelX, y), new Vector2(240f, 70f), style.BodyFont, 40f, style.Body, TextAlignmentOptions.Left);
    }
}
