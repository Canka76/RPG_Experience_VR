using LightSouls.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – The panel itself, shared by both views: a dark card (1.0 × 0.42 m) with "Yükleniyor" and slowly pulsing
    /// dots, the destination's name, a thin progress bar and the hint line. Built at runtime with <see cref="WorldUi"/>;
    /// <see cref="Tick"/> eases the bar, pulses the dots and fades the card (unscaled time: game time may be paused).
    /// </summary>
    public sealed class LoadingPanel
    {
        public static readonly Vector2 CanvasSize = new Vector2(1000f, 420f);
        public const float MetersPerPixel = 0.001f;

        static readonly Color k_Backdrop = new Color(0.05f, 0.045f, 0.04f, 0.92f);
        static readonly Color k_Accent = new Color(0.78f, 0.58f, 0.26f, 0.8f);
        static readonly Color k_Track = new Color(0.16f, 0.14f, 0.13f, 1f);
        static readonly Vector2 k_BarSize = new Vector2(760f, 10f);

        const string k_Title = "Yükleniyor";
        const float k_DotSeconds = 0.45f;
        const float k_BarSpeed = 1.2f;   // bar fill per second at most: calm, never jumps
        const int k_OnTopSortingOrder = short.MaxValue;
        const string k_ZTestProperty = "unity_GUIZTestMode";

        readonly CanvasGroup m_Group;
        readonly TextMeshProUGUI m_Title;
        readonly RectTransform m_Fill;
        float m_TargetProgress;
        float m_ShownProgress;
        float m_TargetAlpha;
        float m_FadeSpeed = 1f;
        float m_Clock;
        int m_Dots = -1;

        LoadingPanel(Canvas canvas, CanvasGroup group, TextMeshProUGUI title, TextMeshProUGUI place, TextMeshProUGUI line, RectTransform fill)
        {
            Canvas = canvas;
            m_Group = group;
            m_Title = title;
            Place = place;
            Line = line;
            m_Fill = fill;
            m_Group.alpha = 0f;
            ApplyProgress();
            UpdateDots(true);
        }

        public Canvas Canvas { get; }
        public TextMeshProUGUI Place { get; }
        public TextMeshProUGUI Line { get; }
        public float Alpha => m_Group.alpha;
        public float ShownProgress => m_ShownProgress;

        /// <summary>Size of the card in metres.</summary>
        public static Vector2 SizeMeters => CanvasSize * MetersPerPixel;

        /// <summary>
        /// Builds the card under <paramref name="parent"/> on <paramref name="layer"/>. <paramref name="drawOnTop"/>: ignore
        /// depth and sort after everything (incl. the fade sphere), so the card stays visible while the eye camera draws the
        /// hidden world behind the black during the readiness phase.
        /// </summary>
        public static LoadingPanel Build(Transform parent, LoadingScreenSettings settings, int layer, bool drawOnTop)
        {
            var canvas = WorldUi.CreateCanvas("Loading Canvas", parent, CanvasSize, MetersPerPixel, interactive: false);
            var root = canvas.transform;
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var style = new WorldUiStyle { TitleFont = settings.TitleFont, BodyFont = settings.BodyFont };
            WorldUi.CreatePanel("Backdrop", root, Vector2.zero, CanvasSize, null, k_Backdrop);
            WorldUi.CreatePanel("Accent Top", root, new Vector2(0f, CanvasSize.y * 0.5f - 2f), new Vector2(CanvasSize.x, 3f), null, k_Accent);
            WorldUi.CreatePanel("Accent Bottom", root, new Vector2(0f, -CanvasSize.y * 0.5f + 2f), new Vector2(CanvasSize.x, 3f), null, k_Accent);

            var title = WorldUi.CreateText("Title", root, k_Title, new Vector2(0f, 128f), new Vector2(900f, 80f), style.TitleFont, 54f, style.Title);
            var place = WorldUi.CreateText("Place", root, string.Empty, new Vector2(0f, 58f), new Vector2(900f, 56f), style.BodyFont, 38f, style.Body);

            WorldUi.CreatePanel("Bar Track", root, new Vector2(0f, -8f), k_BarSize, null, k_Track);
            var fill = WorldUi.CreatePanel("Bar Fill", root, new Vector2(0f, -8f), k_BarSize, null, style.ButtonSelected).rectTransform;
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = new Vector2(-k_BarSize.x * 0.5f, -8f);

            var line = WorldUi.CreateText("Line", root, string.Empty, new Vector2(0f, -110f), new Vector2(880f, 120f), style.BodyFont, 30f, style.Dim);

            BlackoutView.MoveToLayer(canvas.gameObject, layer);
            if (drawOnTop)
                DrawOnTop(canvas);
            return new LoadingPanel(canvas, group, title, place, line, fill);
        }

        /// <summary>Puts the destination's lines on the card.</summary>
        public void SetHint(LoadingHint hint)
        {
            Place.text = hint != null ? hint.Place : string.Empty;
            Line.text = hint != null ? hint.Line : string.Empty;
        }

        public void SetProgress(float progress) => m_TargetProgress = Mathf.Max(m_TargetProgress, Mathf.Clamp01(progress));

        /// <summary>Starts fading the card to <paramref name="alpha"/> over <paramref name="seconds"/>.</summary>
        public void FadeTo(float alpha, float seconds)
        {
            m_TargetAlpha = Mathf.Clamp01(alpha);
            m_FadeSpeed = seconds > 0f ? 1f / seconds : float.PositiveInfinity;
        }

        public bool IsFading => !Mathf.Approximately(m_Group.alpha, m_TargetAlpha);

        public void Tick(float unscaledDeltaTime)
        {
            m_Clock += unscaledDeltaTime;
            m_Group.alpha = Mathf.MoveTowards(m_Group.alpha, m_TargetAlpha, m_FadeSpeed * unscaledDeltaTime);
            m_ShownProgress = Mathf.MoveTowards(m_ShownProgress, m_TargetProgress, k_BarSpeed * unscaledDeltaTime);
            ApplyProgress();
            UpdateDots(false);
        }

        void ApplyProgress() => m_Fill.sizeDelta = new Vector2(k_BarSize.x * m_ShownProgress, k_BarSize.y);

        void UpdateDots(bool force)
        {
            var dots = Mathf.FloorToInt(m_Clock / k_DotSeconds) % 4;
            if (!force && dots == m_Dots)
                return;
            m_Dots = dots;
            // Hidden dots keep their space, so the centred word does not shift.
            m_Title.text = k_Title + new string('.', dots) + (dots < 3 ? "<alpha=#00>" + new string('.', 3 - dots) : string.Empty);
        }

        static void DrawOnTop(Canvas canvas)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = k_OnTopSortingOrder;
            foreach (var graphic in canvas.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TMP_Text text)
                {
                    var source = text.fontSharedMaterial;
                    if (source == null)
                        continue;
                    var material = new Material(source) { name = source.name + " (on top)" };
                    MakeOnTop(material);
                    text.fontSharedMaterial = material;
                }
                else
                {
                    var material = new Material(Canvas.GetDefaultCanvasMaterial()) { name = "UI (on top)" };
                    MakeOnTop(material);
                    graphic.material = material;
                }
            }
        }

        static void MakeOnTop(Material material)
        {
            material.SetInt(k_ZTestProperty, (int)CompareFunction.Always);
            material.renderQueue = (int)RenderQueue.Overlay;   // same queue as the fade sphere; the sorting order puts it after
        }

        /// <summary>Destroys the materials <see cref="Build"/> made for a draw-on-top card.</summary>
        public void DestroyOwnedMaterials()
        {
            foreach (var graphic in Canvas.GetComponentsInChildren<Graphic>(true))
            {
                var material = graphic is TMP_Text text ? text.fontSharedMaterial : graphic.material;
                if (material != null && material.name.EndsWith("(on top)"))
                    Object.Destroy(material);
            }
        }
    }
}
