using LightSouls.Dialogue;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// Swaps an NPC's lines for where the story stands when the scene loads (the lines set on the dialogue are the Intro ones).
    /// Every villager has a set: they cheer the player after the wolves, send them to the old mine, and thank them at the end.
    /// An empty set keeps the previous stage's lines.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestStageLines : MonoBehaviour
    {
        [SerializeField] NpcDialogue m_Dialogue;
        [Header("Wolf quest")]
        [SerializeField, TextArea] string[] m_ActiveLines;
        [SerializeField, TextArea, Tooltip("Back from the forest, before Usta's courtyard.")] string[] m_ClearedLines;
        [SerializeField, TextArea, Tooltip("Unused fallback for the dungeon stage.")] string[] m_TurnedInLines;
        [Header("Dungeon quest")]
        [SerializeField, TextArea, Tooltip("Usta has told the goblins' story: the mine is open.")] string[] m_DungeonActiveLines;
        [SerializeField, TextArea, Tooltip("The Shadow Heart is broken, before the courtyard.")] string[] m_DungeonClearedLines;
        [SerializeField, TextArea, Tooltip("The end.")] string[] m_FinishedLines;

        void Start()
        {
            if (m_Dialogue == null)
                return;

            var lines = StoryProgress.Beat switch
            {
                StoryBeat.WolfActive => m_ActiveLines,
                StoryBeat.WolfCleared => m_ClearedLines,
                StoryBeat.DungeonActive => First(m_DungeonActiveLines, m_TurnedInLines),
                StoryBeat.DungeonCleared => First(m_DungeonClearedLines, m_FinishedLines),
                StoryBeat.Finished => First(m_FinishedLines, m_DungeonClearedLines),
                _ => null
            };
            if (lines != null && lines.Length > 0)
                m_Dialogue.SetLines(lines);
        }

        static string[] First(string[] a, string[] b) => a != null && a.Length > 0 ? a : b;
    }
}
