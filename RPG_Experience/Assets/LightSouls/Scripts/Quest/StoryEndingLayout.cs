using LightSouls.UI;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// Lays out the ending's stage: one world-space canvas (1200 × 900 px at 1.5 mm per pixel: 1.8 × 1.35 m, shown 2.4 m
    /// away) holding the closing words and the scrolling credits, each under its own CanvasGroup so they fade separately.
    /// Called by the editor's story builder in the Hub; wires <see cref="StoryEnding"/>.
    /// </summary>
    public static class StoryEndingLayout
    {
        static readonly Vector2 k_CanvasSize = new Vector2(1200f, 900f);
        const float k_MetersPerPixel = 0.0015f;

        public const string CreditsHeader =
            "<size=170%><color=" + CreditsFormatter.HeadingColor + ">LightSouls</color></size>\n<size=120%>Işıkköy'ün Son Işığı</size>";
        public const string CreditsFooter = "<size=110%>Bilge Usta'nın çırağı olarak yolun daha yeni başlıyor.</size>";

        public static void Build(StoryEnding ending, WorldUiStyle style, TextAsset credits)
        {
            var canvas = WorldUi.CreateCanvas("Ending Stage", ending.transform, k_CanvasSize, k_MetersPerPixel, interactive: false);
            var stage = canvas.transform;

            var closing = WorldUi.CreateFill("Closing Words", stage);
            var closingGroup = closing.gameObject.AddComponent<CanvasGroup>();
            var closingText = WorldUi.CreateText("Line", closing, string.Empty, Vector2.zero, new Vector2(1100f, 400f), style.BodyFont, 56f, style.Body);

            var creditsRoot = WorldUi.CreateFill("Credits", stage);
            var creditsGroup = creditsRoot.gameObject.AddComponent<CanvasGroup>();
            var roll = WorldUi.CreateCreditsRoll("Credits Roll", creditsRoot, Vector2.zero, new Vector2(1000f, 860f), credits,
                CreditsHeader, CreditsFooter, 40f, 60f, loop: false, style);

            closingGroup.alpha = 0f;
            creditsGroup.alpha = 0f;
            ending.Configure(stage, closingGroup, closingText, creditsGroup, roll);
        }
    }
}
