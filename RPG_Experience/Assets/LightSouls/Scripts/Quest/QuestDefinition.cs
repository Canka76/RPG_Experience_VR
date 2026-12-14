using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// K1.5 – Designer-authored quest text: a title, a description and a list of objectives.
    /// Pure data; <see cref="QuestScrollView"/> renders it and a quest system can read it later.
    /// </summary>
    [CreateAssetMenu(fileName = "Quest_New", menuName = "LightSouls/Quest Definition")]
    public class QuestDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Headline shown at the top of the scroll.")]
        string m_Title = "Yeni Görev";

        [SerializeField, TextArea(3, 8), Tooltip("Story text shown under the title.")]
        string m_Description = string.Empty;

        [SerializeField, Tooltip("One line per objective, shown as a bullet list.")]
        List<string> m_Objectives = new List<string>();

        public string Title => m_Title;

        public string Description => m_Description;

        public IReadOnlyList<string> Objectives => m_Objectives;
    }
}
