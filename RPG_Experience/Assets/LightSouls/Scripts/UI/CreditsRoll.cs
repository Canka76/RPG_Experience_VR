using System;
using TMPro;
using UnityEngine;

namespace LightSouls.UI
{
    /// <summary>
    /// Credits – Scrolls the credits (a <see cref="TextAsset"/> in the <see cref="CreditsParser"/> format) up through a
    /// masked viewport on a world-space canvas: from just below its bottom edge until the last line has left its top edge.
    /// The ending plays it once and waits for <see cref="Finished"/>; the main menu's Emeği Geçenler panel loops it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CreditsRoll : MonoBehaviour
    {
        [SerializeField, Tooltip("Assets/LightSouls/Data/Credits/Credits.txt")] TextAsset m_Credits;
        [SerializeField, Tooltip("The scrolling text: a TextMeshProUGUI anchored to the top of the viewport.")] TMP_Text m_Text;
        [SerializeField, Tooltip("The masked window the text scrolls through (has a RectMask2D).")] RectTransform m_Viewport;
        [SerializeField, TextArea, Tooltip("Shown above the credits (e.g. the game's title).")] string m_Header;
        [SerializeField, TextArea, Tooltip("Shown after the credits.")] string m_Footer;
        [SerializeField, Min(1f), Tooltip("Scroll speed in canvas units (pixels) per second.")] float m_Speed = 55f;
        [SerializeField, Tooltip("Start again from the bottom after the end (menu) instead of stopping (ending).")] bool m_Loop;

        float m_Offset;
        float m_ContentHeight;
        bool m_Playing;

        /// <summary>Raised once when a non-looping roll has scrolled to its end.</summary>
        public event Action Finished;

        public bool IsPlaying => m_Playing;

        void OnEnable()
        {
            Compose();
            Restart();
        }

        void OnDisable() => m_Playing = false;

        /// <summary>Sets the roll up (used by <see cref="WorldUi.CreateCreditsRoll"/> when a builder lays out a screen).</summary>
        internal void Configure(TextAsset credits, TMP_Text text, RectTransform viewport, string header, string footer, float speed, bool loop)
        {
            m_Credits = credits;
            m_Text = text;
            m_Viewport = viewport;
            m_Header = header;
            m_Footer = footer;
            m_Speed = Mathf.Max(1f, speed);
            m_Loop = loop;
        }

        /// <summary>Starts scrolling again from below the viewport.</summary>
        public void Restart()
        {
            m_Offset = 0f;
            m_Playing = m_Text != null && m_Viewport != null;
            Place();
        }

        void Update()
        {
            if (!m_Playing)
                return;

            m_Offset += m_Speed * Time.unscaledDeltaTime;
            if (m_Offset >= m_Viewport.rect.height + m_ContentHeight)
            {
                if (m_Loop)
                {
                    Restart();
                    return;
                }
                m_Playing = false;
                Finished?.Invoke();
            }
            Place();
        }

        void Compose()
        {
            if (m_Text == null)
                return;
            var body = m_Credits != null ? CreditsFormatter.ToRichText(CreditsParser.Parse(m_Credits.text)) : string.Empty;
            var parts = new System.Collections.Generic.List<string>(3);
            foreach (var part in new[] { m_Header, body, m_Footer })
                if (!string.IsNullOrWhiteSpace(part))
                    parts.Add(part.Trim());
            m_Text.text = string.Join("\n\n\n", parts);
            m_Text.ForceMeshUpdate();
            m_ContentHeight = m_Text.preferredHeight;
            var rect = m_Text.rectTransform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, m_ContentHeight);
        }

        void Place()
        {
            if (m_Text == null || m_Viewport == null)
                return;
            // The text hangs from the viewport's top edge: at -height its top line sits on the bottom edge.
            var rect = m_Text.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, m_Offset - m_Viewport.rect.height);
        }
    }
}
