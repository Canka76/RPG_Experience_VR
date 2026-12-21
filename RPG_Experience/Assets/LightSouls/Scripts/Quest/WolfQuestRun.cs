using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Quest
{
    public enum WolfQuestStage { Intro, Active, Cleared, TurnedIn }

    public static class WolfQuestRun
    {
        static readonly HashSet<string> s_Unlocked = new HashSet<string>(System.StringComparer.Ordinal);
        static readonly HashSet<string> s_Acquired = new HashSet<string>(System.StringComparer.Ordinal);

        public static WolfQuestStage Stage { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Stage = WolfQuestStage.Intro;
            s_Unlocked.Clear();
            s_Acquired.Clear();
        }

        /// <summary>Back to the very start: no quest, no gear (a new run from the main menu).</summary>
        public static void ResetRun() => Reset();

        public static bool TryAccept() => Advance(WolfQuestStage.Intro, WolfQuestStage.Active);
        public static bool TryClear() => Advance(WolfQuestStage.Active, WolfQuestStage.Cleared);
        public static bool TryTurnIn() => Advance(WolfQuestStage.Cleared, WolfQuestStage.TurnedIn);

        public static void UnlockGear(string id) => s_Unlocked.Add(id);
        public static bool IsGearUnlocked(string id) => s_Unlocked.Contains(id);
        public static bool TryAcquireGear(string id) => IsGearUnlocked(id) && s_Acquired.Add(id);
        public static bool HasGear(string id) => s_Acquired.Contains(id);
        public static bool HasAnyGear => s_Acquired.Count > 0;

        static bool Advance(WolfQuestStage from, WolfQuestStage to)
        {
            if (Stage != from)
                return false;
            Stage = to;
            return true;
        }
    }
}
