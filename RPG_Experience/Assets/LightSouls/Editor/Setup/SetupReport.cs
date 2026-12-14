using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.1 – Collects what a setup menu did and prints it as one Console entry at the end,
    /// so the designer sees a single readable summary instead of many scattered logs.
    /// Warnings are also logged immediately (with a clickable context object).
    /// </summary>
    public class SetupReport
    {
        const string k_LogPrefix = "[LightSouls Setup]";

        readonly string m_Title;
        readonly List<string> m_Lines = new List<string>();

        public SetupReport(string title) => m_Title = title;

        public void Add(string line) => m_Lines.Add(line);

        public void Warn(string line, Object context = null)
        {
            m_Lines.Add("WARNING: " + line);
            Debug.LogWarning($"{k_LogPrefix} {line}", context);
        }

        public void Log()
        {
            var body = m_Lines.Count == 0 ? "Nothing to do." : "- " + string.Join("\n- ", m_Lines);
            Debug.Log($"{k_LogPrefix} {m_Title}\n{body}");
        }
    }
}
