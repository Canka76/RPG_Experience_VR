using System.Collections;
using LightSouls.UI;
using LightSouls.World;
using TMPro;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// The end of "Işıkköy'ün Son Işığı", played when the Shadow Heart quest is turned in to Bilge Usta (who has just taken
    /// the player on as his apprentice): the view fades to black, a few closing lines appear one after another in front of
    /// the player, the credits scroll, and the game fades back to the main menu. The text lives on a world-space canvas
    /// (<see cref="m_Stage"/>) that stays at a comfortable distance in front of the player and is the only thing drawn in
    /// the dark (<see cref="BlackoutView"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StoryEnding : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Pause after Usta's last words before the view fades.")]
        float m_StartDelay = 1.5f;
        [SerializeField, Tooltip("Fade to black at the start, and the fade into the main menu at the end.")]
        FadeSettings m_Fade = new FadeSettings();

        [Header("Stage (world-space canvas, hidden until the ending)")]
        [SerializeField] Transform m_Stage;
        [SerializeField, Min(0.5f), Tooltip("Distance of the text in front of the player's eyes, in metres.")]
        float m_StageDistance = 2.4f;

        [Header("Closing words")]
        [SerializeField] CanvasGroup m_ClosingGroup;
        [SerializeField] TMP_Text m_ClosingText;
        [SerializeField, TextArea] string[] m_ClosingLines =
        {
            "Gölge Kalbi kırıldı. Işıkköy yeniden güneşe uyandı.",
            "Goblinler madenlerine döndü; kurtlar ormanda yine sessizce dolaşıyor.",
            "Ve Bilge Usta'nın avlusunda, yeni bir çırak ilk dersini bekliyor."
        };
        [SerializeField, Min(0.1f)] float m_LineFadeSeconds = 1.2f;
        [SerializeField, Min(0.5f)] float m_LineHoldSeconds = 3.6f;

        [Header("Credits")]
        [SerializeField] CanvasGroup m_CreditsGroup;
        [SerializeField] CreditsRoll m_Credits;
        [SerializeField, Min(0f), Tooltip("Pause on the black screen after the credits, before the menu loads.")]
        float m_EndPause = 1.5f;

        [Header("Afterwards")]
        [SerializeField, Tooltip("Loaded when the credits are over.")] string m_MenuScene = "MainMenu";

        Transform m_Head;
        Quaternion m_StageRotation;
        bool m_Playing;

        public bool IsPlaying => m_Playing;

        /// <summary>Wires the stage (used by <see cref="StoryEndingLayout"/> when the builder lays out the ending).</summary>
        internal void Configure(Transform stage, CanvasGroup closingGroup, TMP_Text closingText, CanvasGroup creditsGroup, CreditsRoll credits)
        {
            m_Stage = stage;
            m_ClosingGroup = closingGroup;
            m_ClosingText = closingText;
            m_CreditsGroup = creditsGroup;
            m_Credits = credits;
        }

        void Awake()
        {
            if (m_Stage != null)
                m_Stage.gameObject.SetActive(false);
        }

        /// <summary>Plays the ending once. Wired to <see cref="HubQuestGiver.Finished"/>.</summary>
        public void Play()
        {
            if (m_Playing || !isActiveAndEnabled)
                return;
            m_Playing = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(m_StartDelay);
            while (SceneTransitioner.IsRunning)
                yield return null;

            var camera = Camera.main;
            m_Head = camera != null ? camera.transform : null;
            yield return BlackoutView.HideWorld(camera, m_Fade);

            if (m_Stage != null)
            {
                BlackoutView.MoveToLayer(m_Stage.gameObject);
                SetAlpha(m_ClosingGroup, 0f);
                SetAlpha(m_CreditsGroup, 0f);
                if (m_Credits != null)
                    m_Credits.gameObject.SetActive(false);
                BlackoutView.PlaceInView(m_Stage, m_Head, m_StageDistance);
                m_StageRotation = m_Stage.rotation;
                m_Stage.gameObject.SetActive(true);
            }

            yield return ShowClosingLines();
            yield return RollCredits();
            yield return new WaitForSecondsRealtime(m_EndPause);

            if (!SceneTransitioner.TryStart(m_MenuScene, string.Empty, m_Fade, this))
                Debug.LogWarning($"[Ending] '{m_MenuScene}' is not in the build: the game stays on the credits' black screen.", this);
        }

        IEnumerator ShowClosingLines()
        {
            if (m_ClosingGroup == null || m_ClosingText == null)
                yield break;
            foreach (var line in m_ClosingLines)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                m_ClosingText.text = line;
                yield return BlackoutView.FadeGroup(m_ClosingGroup, 1f, m_LineFadeSeconds);
                yield return new WaitForSecondsRealtime(m_LineHoldSeconds);
                yield return BlackoutView.FadeGroup(m_ClosingGroup, 0f, m_LineFadeSeconds);
            }
        }

        IEnumerator RollCredits()
        {
            if (m_Credits == null)
                yield break;
            m_Credits.gameObject.SetActive(true);   // starts the roll from the bottom
            if (m_CreditsGroup != null)
                yield return BlackoutView.FadeGroup(m_CreditsGroup, 1f, m_LineFadeSeconds);
            while (m_Credits.IsPlaying)
                yield return null;
            if (m_CreditsGroup != null)
                yield return BlackoutView.FadeGroup(m_CreditsGroup, 0f, m_LineFadeSeconds);
        }

        void LateUpdate()
        {
            // The text keeps its distance when the player walks or leans (its direction stays where it appeared).
            if (!m_Playing || m_Stage == null || m_Head == null || !m_Stage.gameObject.activeSelf)
                return;
            var forward = m_StageRotation * Vector3.forward;
            m_Stage.SetPositionAndRotation(m_Head.position + forward * m_StageDistance, m_StageRotation);
        }

        static void SetAlpha(CanvasGroup group, float alpha)
        {
            if (group != null)
                group.alpha = alpha;
        }
    }
}
