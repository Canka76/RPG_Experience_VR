using TMPro;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// K1.5 – Presentation of a quest scroll: writes a <see cref="QuestDefinition"/> onto world-space
    /// TextMeshPro texts and unrolls / rolls the paper by scaling its pivot on the local Y axis.
    /// Knows nothing about grabbing; <see cref="QuestScroll"/> (or anything else) calls <see cref="Open"/> / <see cref="Close"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class QuestScrollView : MonoBehaviour
    {
        [SerializeField, Tooltip("Quest shown on the scroll. Can be swapped at runtime with Show().")]
        QuestDefinition m_Quest;

        [Header("Parts")]
        [SerializeField, Tooltip("Pivot of the paper, placed at the handle. Its local Y scale is animated; the texts should be its children.")]
        Transform m_Paper;

        [SerializeField, Tooltip("Text that shows the quest title.")]
        TMP_Text m_TitleText;

        [SerializeField, Tooltip("Text that shows the description and the objectives.")]
        TMP_Text m_BodyText;

        [Header("Text")]
        [SerializeField, Tooltip("Bold header printed above the objective list.")]
        string m_ObjectivesHeader = "Hedefler";

        [SerializeField, Tooltip("Uppercase the quest title using Turkish rules (for caps-only display fonts such as Cinzel Decorative).")]
        bool m_UppercaseTitle = true;

        [Header("Animation")]
        [SerializeField, Range(0.01f, 1f), Tooltip("Local Y scale of the paper pivot while the scroll is rolled up.")]
        float m_RolledScale = 0.05f;

        [SerializeField, Min(0f), Tooltip("Seconds to fully open or close the paper. 0 = instant.")]
        float m_AnimationDuration = 0.35f;

        [SerializeField, Range(0f, 0.99f), Tooltip("Openness (0..1) at which the text starts to fade in. Text is hidden below it.")]
        float m_TextRevealStart = 0.8f;

        [SerializeField, Tooltip("Start unrolled instead of rolled.")]
        bool m_StartOpen;

        float m_Openness;
        float m_TargetOpenness;

        public QuestDefinition Quest => m_Quest;

        /// <summary>True once Open() was called and until Close() is called (also while the animation is still running).</summary>
        public bool IsOpen => m_TargetOpenness > 0f;

        /// <summary>0 = rolled up, 1 = fully unrolled.</summary>
        public float Openness => m_Openness;

        void Awake()
        {
            Refresh();
            m_TargetOpenness = m_StartOpen ? 1f : 0f;
            ApplyOpenness(m_TargetOpenness);
        }

        void Update()
        {
            if (Mathf.Approximately(m_Openness, m_TargetOpenness))
                return;

            var step = m_AnimationDuration > 0f ? Time.deltaTime / m_AnimationDuration : 1f;
            ApplyOpenness(Mathf.MoveTowards(m_Openness, m_TargetOpenness, step));
        }

        /// <summary>Starts unrolling the paper.</summary>
        public void Open() => m_TargetOpenness = 1f;

        /// <summary>Starts rolling the paper up.</summary>
        public void Close() => m_TargetOpenness = 0f;

        /// <summary>Replaces the displayed quest and rewrites the texts.</summary>
        public void Show(QuestDefinition quest)
        {
            m_Quest = quest;
            Refresh();
        }

        /// <summary>Rewrites the texts from the current quest (empty when no quest is assigned).</summary>
        public void Refresh()
        {
            if (m_TitleText != null)
            {
                m_TitleText.text = m_Quest != null
                    ? QuestTextFormatter.FormatTitle(m_Quest.Title, m_UppercaseTitle)
                    : string.Empty;
            }

            if (m_BodyText != null)
            {
                m_BodyText.text = m_Quest != null
                    ? QuestTextFormatter.BuildBody(m_Quest.Description, m_Quest.Objectives, m_ObjectivesHeader)
                    : string.Empty;
            }
        }

        void ApplyOpenness(float openness)
        {
            m_Openness = Mathf.Clamp01(openness);

            if (m_Paper != null)
            {
                var scale = m_Paper.localScale;
                scale.y = Mathf.Lerp(m_RolledScale, 1f, Mathf.SmoothStep(0f, 1f, m_Openness));
                m_Paper.localScale = scale;
            }

            var textAlpha = Mathf.InverseLerp(m_TextRevealStart, 1f, m_Openness);
            ApplyTextAlpha(m_TitleText, textAlpha);
            ApplyTextAlpha(m_BodyText, textAlpha);
        }

        static void ApplyTextAlpha(TMP_Text text, float alpha)
        {
            if (text == null)
                return;

            text.alpha = alpha;
            text.enabled = alpha > 0f;
        }
    }
}
