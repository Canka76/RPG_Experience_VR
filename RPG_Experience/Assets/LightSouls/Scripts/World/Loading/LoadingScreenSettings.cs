using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace LightSouls.World.Loading
{
    /// <summary>Which loading panel to use.</summary>
    public enum LoadingViewMode
    {
        /// <summary>An OpenXR quad composition layer when the runtime supports it, else the world-space panel.</summary>
        Auto,

        /// <summary>Always the world-space UGUI panel (debugging, or a runtime with broken layers).</summary>
        WorldSpaceOnly,
    }

    /// <summary>
    /// Loading – Everything the loading screen can be tuned with: the per-scene lines, how long it stays, what "ready"
    /// means (frame-time budget, warm-up), optional shader collections and the fonts. Read from
    /// <c>Resources/LoadingScreenSettings</c>; built-in defaults when the asset is missing, so loading never fails on it.
    /// </summary>
    [CreateAssetMenu(menuName = "LightSouls/Loading Screen Settings", fileName = k_ResourceName)]
    public sealed class LoadingScreenSettings : ScriptableObject
    {
        const string k_ResourceName = "LoadingScreenSettings";

        [Header("Text")]
        [SerializeField, Tooltip("Lines per destination scene.")]
        List<LoadingHint> m_Hints = DefaultHints();

        [SerializeField, Tooltip("Used for a scene that has no line of its own.")]
        LoadingHint m_DefaultHint = DefaultHint();

        [SerializeField, Tooltip("Font of 'Yükleniyor' and the place name. Empty = TextMesh Pro's default.")]
        TMP_FontAsset m_TitleFont;

        [SerializeField, Tooltip("Font of the hint line. Empty = the title font.")]
        TMP_FontAsset m_BodyFont;

        [Header("Timing")]
        [SerializeField, Min(0f), Tooltip("The panel stays at least this long, so it never flickers.")]
        float m_MinVisibleSeconds = 1f;

        [SerializeField, Min(1f), Tooltip("Reveal anyway this long after the scene became active, and warn what was not ready.")]
        float m_TimeoutSeconds = 15f;

        [SerializeField, Min(0f), Tooltip("Seconds the panel fades in and out.")]
        float m_PanelFadeSeconds = 0.35f;

        [SerializeField, Tooltip("Freeze game time while the new scene is hidden, so nothing attacks or falls before the player can see.")]
        bool m_PauseWhileHidden = true;

        [Header("Readiness")]
        [SerializeField, Min(1), Tooltip("Frames in a row that must stay under the frame-time limit.")]
        int m_StableFrames = 10;

        [SerializeField, Min(1f), Tooltip("A frame counts as stable up to this many times the display's frame time.")]
        float m_FrameTimeMultiplier = 1.5f;

        [SerializeField, Min(30f), Tooltip("Refresh rate assumed when no XR display reports one (Editor, simulator).")]
        float m_FallbackRefreshRate = 72f;

        [SerializeField, Min(1), Tooltip("Frames the hidden world is drawn when no shader collection is assigned.")]
        int m_HiddenWarmupFrames = 3;

        [SerializeField, Tooltip("Optional: shader variants to compile while loading.")]
        ShaderVariantCollection m_ShaderVariants;

        [SerializeField, Tooltip("Optional: Unity 6 graphics state collection (PSOs) to warm while loading.")]
        GraphicsStateCollection m_GraphicsStates;

        [SerializeField, Min(1), Tooltip("Variants / graphics states warmed per frame.")]
        int m_WarmupPerFrame = 8;

        [Header("Panel")]
        [SerializeField, Tooltip("Auto = compositor layer on a supporting OpenXR runtime, else the world-space panel.")]
        LoadingViewMode m_ViewMode = LoadingViewMode.Auto;

        [SerializeField, Min(0.5f), Tooltip("Metres between the eyes and the panel.")]
        float m_PanelDistance = 2f;

        [SerializeField, Range(10f, 90f), Tooltip("The panel re-centres in front of the head when the view turns further than this.")]
        float m_RecenterAngle = 35f;

        static LoadingScreenSettings s_Default;

        public IReadOnlyList<LoadingHint> Hints => m_Hints;
        public LoadingHint DefaultLine => m_DefaultHint;
        public TMP_FontAsset TitleFont => m_TitleFont;
        public TMP_FontAsset BodyFont => m_BodyFont != null ? m_BodyFont : m_TitleFont;
        public float MinVisibleSeconds => m_MinVisibleSeconds;
        public float TimeoutSeconds => m_TimeoutSeconds;
        public float PanelFadeSeconds => m_PanelFadeSeconds;
        public bool PauseWhileHidden => m_PauseWhileHidden;
        public int StableFrames => m_StableFrames;
        public float FrameTimeMultiplier => m_FrameTimeMultiplier;
        public float FallbackRefreshRate => m_FallbackRefreshRate;
        public int HiddenWarmupFrames => m_HiddenWarmupFrames;
        public ShaderVariantCollection ShaderVariants => m_ShaderVariants;
        public GraphicsStateCollection GraphicsStates => m_GraphicsStates;
        public int WarmupPerFrame => m_WarmupPerFrame;
        public LoadingViewMode ViewMode => m_ViewMode;
        public float PanelDistance => m_PanelDistance;
        public float RecenterAngle => m_RecenterAngle;

        /// <summary>The line for <paramref name="sceneNameOrPath"/>, else the default line.</summary>
        public LoadingHint FindHint(string sceneNameOrPath) => LoadingHint.Find(m_Hints, m_DefaultHint, sceneNameOrPath);

        /// <summary>The project's settings asset, or built-in defaults when it is missing.</summary>
        public static LoadingScreenSettings Load()
        {
            var asset = Resources.Load<LoadingScreenSettings>(k_ResourceName);
            if (asset != null)
                return asset;
            if (s_Default == null)
            {
                s_Default = CreateInstance<LoadingScreenSettings>();
                s_Default.name = k_ResourceName + " (defaults)";
                s_Default.hideFlags = HideFlags.DontSave;
            }
            return s_Default;
        }

        /// <summary>The story's places and their lines, in the order the player meets them.</summary>
        public static List<LoadingHint> DefaultHints() => new List<LoadingHint>
        {
            new LoadingHint("MainMenu", "Ana Menü", "Işıkköy'ün hikâyesi seni yine bekleyecek."),
            new LoadingHint("AnaScene", "Işıkköy", "Köylülerle konuş. Kapalı kapıların tabelaları neden açılmadıklarını söyler."),
            new LoadingHint("Hub", "Usta'nın Avlusu", "Görevi de ödülü de Usta verir. Takıldığında önce ona danış."),
            new LoadingHint("WolfArena", "Karanlık Orman", "Kurtlar sürüyle gelir. Kılıcını hazır tut, arkanı kolla."),
            new LoadingHint("Dungeon", "Eski Maden", "Grukk'un gücü Gölge Kalbi'nden geliyor. Kalp kırılırsa madenin karanlığı dağılır."),
        };

        /// <summary>Said on the way to a scene without its own line.</summary>
        public static LoadingHint DefaultHint() => new LoadingHint(string.Empty, string.Empty, "Işık, karanlıkta da yolunu bulur.");
    }
}
