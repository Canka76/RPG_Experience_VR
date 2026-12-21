using UnityEngine;

namespace LightSouls.Quest
{
    public enum DungeonQuestStage { Locked, Active, Cleared, TurnedIn }

    /// <summary>
    /// The second quest, "Gölge Kalbi": unlocked when the wolf quest is turned in to Bilge Usta, cleared when Grukk falls
    /// and the Shadow Heart shatters in the old mine, turned in back in Usta's courtyard (the ending).
    /// </summary>
    public static class DungeonQuestRun
    {
        public static DungeonQuestStage Stage { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Stage = DungeonQuestStage.Locked;

        /// <summary>Back to the very start: the mine locked again (a new run from the main menu).</summary>
        public static void ResetRun() => Reset();

        public static bool TryAccept() => Advance(DungeonQuestStage.Locked, DungeonQuestStage.Active);
        public static bool TryClear() => Advance(DungeonQuestStage.Active, DungeonQuestStage.Cleared);
        public static bool TryTurnIn() => Advance(DungeonQuestStage.Cleared, DungeonQuestStage.TurnedIn);

        /// <summary>True once the Shadow Heart is broken: the light comes back (weather, ending).</summary>
        public static bool LightRestored => Stage >= DungeonQuestStage.Cleared;

        static bool Advance(DungeonQuestStage from, DungeonQuestStage to)
        {
            if (Stage != from)
                return false;
            Stage = to;
            return true;
        }
    }

    /// <summary>Where the whole story stands, over both quests (for NPC lines and signs).</summary>
    public enum StoryBeat { WolfIntro, WolfActive, WolfCleared, DungeonActive, DungeonCleared, Finished }

    public static class StoryProgress
    {
        public static StoryBeat Beat
        {
            get
            {
                switch (DungeonQuestRun.Stage)
                {
                    case DungeonQuestStage.Active: return StoryBeat.DungeonActive;
                    case DungeonQuestStage.Cleared: return StoryBeat.DungeonCleared;
                    case DungeonQuestStage.TurnedIn: return StoryBeat.Finished;
                }
                return WolfQuestRun.Stage switch
                {
                    WolfQuestStage.Active => StoryBeat.WolfActive,
                    WolfQuestStage.Cleared => StoryBeat.WolfCleared,
                    // Turned in without the dungeon unlocked cannot happen in play; treat it as the dungeon's start.
                    WolfQuestStage.TurnedIn => StoryBeat.DungeonActive,
                    _ => StoryBeat.WolfIntro
                };
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor shortcut for pressing Play in a later scene: plays the story forward to the dungeon's start.</summary>
        public static void SkipToDungeon()
        {
            WolfQuestRun.TryAccept();
            var catalog = LightSouls.Interaction.GearCatalog.Instance;
            if (catalog != null)
            {
                foreach (var prefab in catalog.Prefabs)
                {
                    if (prefab == null)
                        continue;
                    WolfQuestRun.UnlockGear(prefab.Id);
                    WolfQuestRun.TryAcquireGear(prefab.Id);
                }
            }
            WolfQuestRun.TryClear();
            WolfQuestRun.TryTurnIn();
            DungeonQuestRun.TryAccept();
        }
#endif
    }
}
