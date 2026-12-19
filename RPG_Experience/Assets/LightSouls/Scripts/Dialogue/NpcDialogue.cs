using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Dialogue
{
    public sealed class NpcDialogue : MonoBehaviour
    {
        const float k_TalkRangeSquared = 3f * 3f;
        const double k_WordInterval = 0.14;

        [SerializeField] Transform m_Viewer;
        [SerializeField] GameObject m_Panel;
        [SerializeField] TMP_Text m_Body;
        [SerializeField] AudioSource m_WordAudio;
        [SerializeField, TextArea] string[] m_Lines = Array.Empty<string>();
        [SerializeField] UnityEvent m_Completed = new UnityEvent();

        int m_LineIndex = -1;
        int m_VisibleWords;
        int m_WordCount;
        double m_NextReveal;

        bool InRange => m_Viewer != null &&
            (m_Viewer.position - transform.position).sqrMagnitude <= k_TalkRangeSquared;

        public UnityEvent Completed => m_Completed;

        public void SetLines(string[] lines)
        {
            Close();
            m_Lines = lines ?? Array.Empty<string>();
        }

        public void Interact()
        {
            if (!isActiveAndEnabled || !InRange)
                return;

            if (m_LineIndex < 0)
            {
                if (m_Lines.Length == 0)
                    return;

                m_Panel.SetActive(true);
                StartLine(0);
            }
            else if (m_VisibleWords < m_WordCount)
            {
                m_VisibleWords = m_WordCount;
                m_Body.maxVisibleCharacters = int.MaxValue;
            }
            else if (m_LineIndex + 1 < m_Lines.Length)
            {
                StartLine(m_LineIndex + 1);
            }
            else
            {
                Close();
                m_Completed.Invoke();
            }
        }

        void Update()
        {
            if (m_LineIndex < 0)
                return;

            if (!InRange)
            {
                Close();
                return;
            }

            if (m_VisibleWords < m_WordCount)
            {
                var now = Time.unscaledTimeAsDouble;
                if (now >= m_NextReveal)
                    RevealWord(now);
            }
        }

        void OnDisable() => Close();

        void StartLine(int index)
        {
            m_LineIndex = index;
            var line = m_Lines[index];
            m_Body.text = line;
            m_Body.maxVisibleCharacters = 0;
            m_Body.ForceMeshUpdate();
            m_WordCount = string.IsNullOrWhiteSpace(line) ? 0 : m_Body.textInfo.wordCount;
            m_VisibleWords = 0;

            if (m_WordCount > 0)
                RevealWord(Time.unscaledTimeAsDouble);
        }

        void RevealWord(double now)
        {
            // Include punctuation after this word, up to (but not including) the next word.
            ++m_VisibleWords;
            m_Body.maxVisibleCharacters = m_VisibleWords < m_WordCount
                ? m_Body.textInfo.wordInfo[m_VisibleWords].firstCharacterIndex
                : int.MaxValue;
            m_WordAudio.Play();

            // Schedule from this reveal, not from the old deadline: no catch-up after a hitch.
            m_NextReveal = now + k_WordInterval;
        }

        void Close()
        {
            if (m_LineIndex < 0)
                return;

            m_LineIndex = -1;
            m_WordAudio.Stop();
            m_Panel.SetActive(false);
        }
    }
}
