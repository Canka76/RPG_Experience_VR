using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace LightSouls.UI
{
    /// <summary>
    /// Menu – Builds the pieces of world-space UGUI screens for VR: canvases the controller rays can press (XRI tracked
    /// device raycaster), panels, text, buttons, sliders and a scrolling credits window. Used by the editor builders to lay
    /// out the main menu and the ending; every size is in canvas pixels, the canvas scale turns them into metres.
    /// </summary>
    public static class WorldUi
    {
        /// <summary>A world-space canvas of <paramref name="size"/> pixels, <paramref name="metersPerPixel"/> metres each.</summary>
        public static Canvas CreateCanvas(string name, Transform parent, Vector2 size, float metersPerPixel, bool interactive)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            if (interactive)
                go.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * metersPerPixel;
            return canvas;
        }

        /// <summary>One EventSystem with the XR UI input module (rays and pokes press the buttons). Returns its object.</summary>
        public static GameObject EnsureEventSystem()
        {
            var system = Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include);
            if (system == null)
                system = new GameObject("EventSystem").AddComponent<EventSystem>();
            if (system.GetComponent<XRUIInputModule>() == null)
                system.gameObject.AddComponent<XRUIInputModule>();
            foreach (var module in system.GetComponents<BaseInputModule>())
                if (!(module is XRUIInputModule))
                    Object.DestroyImmediate(module);
            return system.gameObject;
        }

        /// <summary>An empty rect centred at <paramref name="position"/> in its parent.</summary>
        public static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>A rect that fills its parent.</summary>
        public static RectTransform CreateFill(string name, Transform parent)
        {
            var rect = CreateRect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
        }

        public static Image CreatePanel(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite, Color color)
        {
            var image = CreateRect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, Vector2 position, Vector2 size,
            TMP_FontAsset font, float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = CreateRect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
                label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>A button with a centred label; it brightens when a ray points at it.</summary>
        public static Button CreateButton(string name, Transform parent, string label, Vector2 position, Vector2 size, WorldUiStyle style, float fontSize = 44f)
        {
            var image = CreatePanel(name, parent, position, size, style.ButtonSprite, style.Button);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.colorMultiplier = 2f;   // halves below are the graphic's own colour; brighter above
            colors.normalColor = new Color(0.5f, 0.5f, 0.5f, 1f);
            colors.highlightedColor = new Color(0.82f, 0.74f, 0.6f, 1f);
            colors.selectedColor = new Color(0.5f, 0.5f, 0.5f, 1f);
            colors.pressedColor = new Color(1f, 0.85f, 0.6f, 1f);
            colors.disabledColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);
            button.colors = colors;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            var text = CreateText("Label", image.transform, label, Vector2.zero, Vector2.zero, style.BodyFont, fontSize, style.Body);
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return button;
        }

        /// <summary>A horizontal slider (track, fill and knob) from <paramref name="min"/> to <paramref name="max"/>.</summary>
        public static Slider CreateSlider(string name, Transform parent, Vector2 position, Vector2 size, float min, float max, bool wholeNumbers, WorldUiStyle style)
        {
            var root = CreateRect(name, parent, position, size);
            var track = CreatePanel("Background", root, Vector2.zero, Vector2.zero, style.PanelSprite, style.SliderTrack);
            track.rectTransform.anchorMin = new Vector2(0f, 0.3f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.7f);
            track.raycastTarget = true;   // pointing anywhere on the track moves the knob there

            var fillArea = CreateFill("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0.3f);
            fillArea.anchorMax = new Vector2(1f, 0.7f);
            fillArea.offsetMin = new Vector2(size.y * 0.25f, 0f);
            fillArea.offsetMax = new Vector2(-size.y * 0.25f, 0f);
            var fill = CreatePanel("Fill", fillArea, Vector2.zero, new Vector2(size.y * 0.5f, 0f), style.PanelSprite, style.ButtonSelected);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);

            var handleArea = CreateFill("Handle Slide Area", root);
            handleArea.offsetMin = new Vector2(size.y * 0.5f, 0f);
            handleArea.offsetMax = new Vector2(-size.y * 0.5f, 0f);
            var handle = CreatePanel("Handle", handleArea, Vector2.zero, new Vector2(size.y, 0f), style.KnobSprite, style.Title);
            handle.rectTransform.anchorMin = Vector2.zero;
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.raycastTarget = true;

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            var navigation = slider.navigation;
            navigation.mode = Navigation.Mode.None;
            slider.navigation = navigation;
            return slider;
        }

        /// <summary>A masked window the credits scroll through (soft top and bottom edges).</summary>
        public static CreditsRoll CreateCreditsRoll(string name, Transform parent, Vector2 position, Vector2 size, TextAsset credits,
            string header, string footer, float fontSize, float speed, bool loop, WorldUiStyle style)
        {
            var viewport = CreateRect(name, parent, position, size);
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, Mathf.RoundToInt(size.y * 0.12f));

            var text = CreateText("Credits Text", viewport, string.Empty, Vector2.zero, new Vector2(0f, size.y), style.BodyFont, fontSize, style.Body, TextAlignmentOptions.Top);
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, size.y);
            text.lineSpacing = 8f;

            var roll = viewport.gameObject.AddComponent<CreditsRoll>();
            roll.Configure(credits, text, viewport, header, footer, speed, loop);
            return roll;
        }
    }
}
