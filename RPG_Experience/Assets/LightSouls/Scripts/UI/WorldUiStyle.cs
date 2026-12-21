using TMPro;
using UnityEngine;

namespace LightSouls.UI
{
    /// <summary>
    /// Menu – Fonts, sprites and colours of the game's world-space screens (main menu, ending, credits), so they all look
    /// alike. Filled in by the editor builders (the sprites are Unity's built-in UI skin).
    /// </summary>
    public sealed class WorldUiStyle
    {
        public TMP_FontAsset TitleFont { get; set; }
        public TMP_FontAsset BodyFont { get; set; }
        public Sprite PanelSprite { get; set; }
        public Sprite ButtonSprite { get; set; }
        public Sprite KnobSprite { get; set; }

        public Color Title { get; set; } = new Color(1f, 0.85f, 0.54f);
        public Color Body { get; set; } = new Color(0.94f, 0.91f, 0.86f);
        public Color Dim { get; set; } = new Color(0.72f, 0.69f, 0.64f);
        public Color Panel { get; set; } = new Color(0.05f, 0.045f, 0.04f, 0.84f);
        public Color Button { get; set; } = new Color(0.16f, 0.14f, 0.13f, 0.92f);
        public Color ButtonSelected { get; set; } = new Color(0.78f, 0.58f, 0.26f, 1f);
        public Color SliderTrack { get; set; } = new Color(0.1f, 0.09f, 0.08f, 1f);
    }
}
