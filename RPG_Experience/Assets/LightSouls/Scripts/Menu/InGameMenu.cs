using LightSouls.Interaction;
using LightSouls.UI;
using LightSouls.World;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LightSouls.Menu
{
    /// <summary>
    /// Menu – The pause menu of the story scenes: the left controller's menu button (P in the editor) opens a small
    /// panel in front of the player and stops the game (time stands still). Devam Et closes it; Ana Menü fades to the
    /// main menu, where Başla starts a new run. Built at runtime, so every story scene has it without a rebuild. Not in
    /// the main menu itself. Installed on every XR Origin at scene load.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InGameMenu : MonoBehaviour
    {
        const string k_MenuScene = "MainMenu";
        static readonly Vector2 k_Size = new Vector2(700f, 470f);   // px at 1 mm: 0.7 × 0.47 m
        const float k_Distance = 1.2f;

        InputAction m_Toggle;
        Canvas m_Canvas;
        XROrigin m_Origin;
        bool m_Open;
        float m_TimeScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AttachToScene();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToScene();

        static void AttachToScene()
        {
            if (FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include) != null)
                return;   // the main menu has its own
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
                if (origin.GetComponent<InGameMenu>() == null)
                    origin.gameObject.AddComponent<InGameMenu>();
        }

        public bool IsOpen => m_Open;

        void Awake()
        {
            m_Origin = GetComponent<XROrigin>();
            m_Toggle = new InputAction("Pause Menu", InputActionType.Button);
            m_Toggle.AddBinding("<XRController>{LeftHand}/{MenuButton}");
            m_Toggle.AddBinding("<XRController>{LeftHand}/menuButton");
#if UNITY_EDITOR
            m_Toggle.AddBinding("<Keyboard>/p");   // Esc is taken by the XR simulator (cursor)
#endif
        }

        void OnEnable()
        {
            m_Toggle.performed += OnToggle;
            m_Toggle.Enable();
        }

        void OnDisable()
        {
            m_Toggle.performed -= OnToggle;
            m_Toggle.Disable();
            if (m_Open)
                Close();
        }

        void OnDestroy() => m_Toggle?.Dispose();

        void OnToggle(InputAction.CallbackContext context)
        {
            if (m_Open)
                Close();
            else
                Open();
        }

        public void Open()
        {
            if (m_Open || SceneTransitioner.IsRunning)
                return;
            var head = m_Origin != null && m_Origin.Camera != null ? m_Origin.Camera.transform : null;
            if (head == null)
                return;
            if (m_Canvas == null)
                m_Canvas = Build();

            // In front of the eyes, upright, facing the player.
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();
            m_Canvas.transform.SetPositionAndRotation(head.position + forward * k_Distance - Vector3.up * 0.1f,
                Quaternion.LookRotation(forward, Vector3.up));
            m_Canvas.gameObject.SetActive(true);
            WorldUi.EnsureEventSystem();

            m_TimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            m_Open = true;
        }

        public void Close()
        {
            if (!m_Open)
                return;
            m_Open = false;
            Time.timeScale = m_TimeScale;
            if (m_Canvas != null)
                m_Canvas.gameObject.SetActive(false);
        }

        void GoToMainMenu()
        {
            Close();   // time runs again before the fade
            if (!SceneTransitioner.TryStart(k_MenuScene, string.Empty, new FadeSettings(), this))
                Debug.LogError($"[Menu] Cannot open the main menu: '{k_MenuScene}' is not in the build scene list.", this);
        }

        Canvas Build()
        {
            var catalog = GearCatalog.Instance;
            var style = new WorldUiStyle
            {
                TitleFont = catalog != null && catalog.MenuTitleFont != null ? catalog.MenuTitleFont : catalog != null ? catalog.MenuBodyFont : null,
                BodyFont = catalog != null ? catalog.MenuBodyFont : null,
            };

            var canvas = WorldUi.CreateCanvas("Pause Menu", null, k_Size, 0.001f, interactive: true);
            SceneManager.MoveGameObjectToScene(canvas.gameObject, gameObject.scene);
            var root = canvas.transform;
            WorldUi.CreatePanel("Backdrop", root, Vector2.zero, k_Size, null, style.Panel);
            WorldUi.CreateText("Title", root, "Duraklatıldı", new Vector2(0f, 170f), new Vector2(640f, 90f), style.TitleFont, 62f, style.Title);
            var resume = WorldUi.CreateButton("Devam Et", root, "Devam Et", new Vector2(0f, 50f), new Vector2(420f, 84f), style, 44f);
            var menu = WorldUi.CreateButton("Ana Menü", root, "Ana Menü", new Vector2(0f, -55f), new Vector2(420f, 84f), style, 44f);
            WorldUi.CreateText("Hint", root, "Işınla işaret et, yan tuşla seç · Sol menü tuşu: kapat\nAna menüde Başla yeni bir oyun açar.",
                new Vector2(0f, -170f), new Vector2(640f, 80f), style.BodyFont, 26f, style.Dim);
            resume.onClick.AddListener(Close);
            menu.onClick.AddListener(GoToMainMenu);
            canvas.gameObject.SetActive(false);
            return canvas;
        }
    }
}
