using LightSouls.Quest;
using LightSouls.World;
using UnityEngine;
using UnityEngine.UI;

namespace LightSouls.Menu
{
    /// <summary>
    /// Menu – The VR main menu (MainMenu scene, build index 0): Başla starts a fresh run in the village, Ayarlar and
    /// Emeği Geçenler open their panels (one panel shows at a time), Çıkış quits. Buttons are pointed at with the
    /// controller rays and pressed with the trigger.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] GameObject m_MainPanel;
        [SerializeField] GameObject m_SettingsPanel;
        [SerializeField] GameObject m_CreditsPanel;

        [Header("Buttons")]
        [SerializeField] Button m_StartButton;
        [SerializeField] Button m_SettingsButton;
        [SerializeField] Button m_CreditsButton;
        [SerializeField] Button m_QuitButton;
        [SerializeField, Tooltip("The Geri buttons of the sub-panels: back to the main panel.")] Button[] m_BackButtons = System.Array.Empty<Button>();

        [Header("New run")]
        [SerializeField, Tooltip("The story's first scene.")] string m_FirstScene = "AnaScene";
        [SerializeField, Tooltip("Where the player starts in it.")] string m_FirstSpawnPoint = "village-start";
        [SerializeField] FadeSettings m_Fade = new FadeSettings();

        /// <summary>Wires the panels and buttons (used by <see cref="MainMenuLayout"/> when the builder lays out the menu).</summary>
        internal void Configure(GameObject mainPanel, GameObject settingsPanel, GameObject creditsPanel, Button start, Button settings,
            Button credits, Button quit, Button[] backButtons, string firstScene, string firstSpawnPoint)
        {
            m_MainPanel = mainPanel;
            m_SettingsPanel = settingsPanel;
            m_CreditsPanel = creditsPanel;
            m_StartButton = start;
            m_SettingsButton = settings;
            m_CreditsButton = credits;
            m_QuitButton = quit;
            m_BackButtons = backButtons ?? System.Array.Empty<Button>();
            m_FirstScene = firstScene;
            m_FirstSpawnPoint = firstSpawnPoint;
        }

        void OnEnable()
        {
            AddListener(m_StartButton, StartGame);
            AddListener(m_SettingsButton, ShowSettings);
            AddListener(m_CreditsButton, ShowCredits);
            AddListener(m_QuitButton, Quit);
            foreach (var back in m_BackButtons)
                AddListener(back, ShowMain);
        }

        void OnDisable()
        {
            RemoveListener(m_StartButton, StartGame);
            RemoveListener(m_SettingsButton, ShowSettings);
            RemoveListener(m_CreditsButton, ShowCredits);
            RemoveListener(m_QuitButton, Quit);
            foreach (var back in m_BackButtons)
                RemoveListener(back, ShowMain);
        }

        void Start() => ShowMain();

        public void ShowMain() => Show(m_MainPanel);

        public void ShowSettings() => Show(m_SettingsPanel);

        public void ShowCredits() => Show(m_CreditsPanel);

        /// <summary>Forgets the last run and walks into the village.</summary>
        public void StartGame()
        {
            if (SceneTransitioner.IsRunning)
                return;
            StoryRun.StartFresh();
            if (!SceneTransitioner.TryStart(m_FirstScene, m_FirstSpawnPoint, m_Fade, this))
                Debug.LogError($"[MainMenu] Cannot start: '{m_FirstScene}' is not in the build scene list.", this);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Show(GameObject panel)
        {
            foreach (var p in new[] { m_MainPanel, m_SettingsPanel, m_CreditsPanel })
                if (p != null)
                    p.SetActive(p == panel);
        }

        static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
                button.onClick.AddListener(action);
        }

        static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
                button.onClick.RemoveListener(action);
        }
    }
}
