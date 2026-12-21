using System.Collections;
using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// A trail of soft glowing motes on the floor that shows the way, e.g. out of the old mine once the Shadow Heart is
    /// broken. Hidden until <see cref="Ignite"/>; then the motes light up one after another from the first to the last, and
    /// a gentle swell keeps running along them in the same direction, so the trail reads as "this way" from any point on it.
    /// Cheap on Quest: unlit renderers and no lights; only transforms are animated.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LightTrail : MonoBehaviour
    {
        [SerializeField, Tooltip("The motes in walking order (first = where the trail starts). Each is shown, grown and swelled.")]
        Transform[] m_Motes = System.Array.Empty<Transform>();

        [SerializeField, Tooltip("Optional floor runes under the motes, same order: shown and grown with their mote, but they neither swell nor bob.")]
        Transform[] m_Marks = System.Array.Empty<Transform>();

        [SerializeField, Min(0.01f), Tooltip("Seconds between two motes lighting up.")]
        float m_IgniteInterval = 0.12f;

        [SerializeField, Min(0.05f), Tooltip("Seconds a mote takes to grow to its size.")]
        float m_GrowSeconds = 0.4f;

        [SerializeField, Min(0f), Tooltip("Seconds to wait before the first mote lights (e.g. while the heart shatters).")]
        float m_StartDelay = 0.5f;

        [SerializeField, Range(0f, 1f), Tooltip("How much a mote grows when the swell passes it.")]
        float m_SwellAmount = 0.45f;

        [SerializeField, Min(0.1f), Tooltip("Motes per second the swell travels along the trail.")]
        float m_SwellSpeed = 6f;

        [SerializeField, Min(2f), Tooltip("Motes between two swells.")]
        float m_SwellSpacing = 14f;

        [SerializeField, Min(0f), Tooltip("Height the motes float up and down, in metres.")]
        float m_BobHeight = 0.04f;

        Vector3[] m_BaseScales;
        Vector3[] m_BasePositions;
        Vector3[] m_MarkScales;
        float[] m_Lit;   // 0 = dark, 1 = fully grown
        bool m_Ignited;

        /// <summary>True once <see cref="Ignite"/> has been called.</summary>
        public bool IsLit => m_Ignited;

        void Awake()
        {
            m_BaseScales = new Vector3[m_Motes.Length];
            m_BasePositions = new Vector3[m_Motes.Length];
            m_Lit = new float[m_Motes.Length];
            for (var i = 0; i < m_Motes.Length; ++i)
            {
                if (m_Motes[i] == null)
                    continue;
                m_BaseScales[i] = m_Motes[i].localScale;
                m_BasePositions[i] = m_Motes[i].localPosition;
                m_Motes[i].gameObject.SetActive(false);
            }
            m_MarkScales = new Vector3[m_Marks.Length];
            for (var i = 0; i < m_Marks.Length; ++i)
            {
                if (m_Marks[i] == null)
                    continue;
                m_MarkScales[i] = m_Marks[i].localScale;
                m_Marks[i].gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Turns the trail around: it lights and swells from its last mote toward its first (e.g. into the mine instead
        /// of out of it). Can be called again, also while lit, to point it back.
        /// </summary>
        public void Reverse()
        {
            if (m_Lit == null)
                return;   // before Awake
            System.Array.Reverse(m_Motes);
            System.Array.Reverse(m_BaseScales);
            System.Array.Reverse(m_BasePositions);
            System.Array.Reverse(m_Lit);
            if (m_Marks.Length == m_Motes.Length)
            {
                System.Array.Reverse(m_Marks);
                System.Array.Reverse(m_MarkScales);
            }
        }

        /// <summary>Lights the trail from its first mote to its last. Calling it again does nothing.</summary>
        public void Ignite()
        {
            if (m_Ignited || !isActiveAndEnabled)
                return;
            m_Ignited = true;
            StartCoroutine(LightInSequence());
        }

        IEnumerator LightInSequence()
        {
            yield return new WaitForSecondsRealtime(m_StartDelay);
            for (var i = 0; i < m_Motes.Length; ++i)
            {
                if (m_Motes[i] != null)
                    m_Motes[i].gameObject.SetActive(true);
                if (i < m_Marks.Length && m_Marks[i] != null)
                    m_Marks[i].gameObject.SetActive(true);
                yield return new WaitForSecondsRealtime(m_IgniteInterval);
            }
        }

        void Update()
        {
            if (!m_Ignited)
                return;

            var time = Time.time;
            var head = time * m_SwellSpeed;
            for (var i = 0; i < m_Motes.Length; ++i)
            {
                var mote = m_Motes[i];
                if (mote == null || !mote.gameObject.activeSelf)
                    continue;

                m_Lit[i] = Mathf.Min(1f, m_Lit[i] + Time.deltaTime / m_GrowSeconds);
                // A swell every m_SwellSpacing motes, running from the first mote toward the last.
                var phase = Mathf.Repeat(head - i, m_SwellSpacing) / m_SwellSpacing;
                var swell = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(phase * Mathf.PI * 2f)), 8f);
                var grow = Mathf.SmoothStep(0f, 1f, m_Lit[i]);
                mote.localScale = m_BaseScales[i] * (grow * (1f + m_SwellAmount * swell));
                mote.localPosition = m_BasePositions[i] + Vector3.up * (Mathf.Sin(time * 1.7f + i * 0.9f) * m_BobHeight);
                if (i < m_Marks.Length && m_Marks[i] != null)
                    m_Marks[i].localScale = m_MarkScales[i] * grow;
            }
        }
    }
}
