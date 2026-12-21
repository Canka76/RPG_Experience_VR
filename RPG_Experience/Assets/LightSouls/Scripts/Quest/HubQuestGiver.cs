using System;
using LightSouls.Dialogue;
using LightSouls.Interaction;
using LightSouls.World;
using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Quest
{
    [DisallowMultipleComponent]
    public sealed class HubQuestGiver : MonoBehaviour
    {
        [SerializeField] NpcDialogue m_Dialogue;
        [SerializeField] QuestGearPickup[] m_Gear = Array.Empty<QuestGearPickup>();
        [SerializeField, Tooltip("Optional gear on the rack kept back as the wolf quest's reward (hidden and locked until the turn-in). " +
                                 "Empty: everything on the rack (sword and staff) can be taken once the quest is accepted.")]
        string[] m_RewardGear = Array.Empty<string>();
        [SerializeField, Tooltip("Optional door opened once the quest is accepted and a weapon is taken. Empty: the forest is reached from the village gate.")]
        SceneTransitionDoor m_WolfDoor;
        [SerializeField, TextArea] string[] m_AwaitingGearLines =
        {
            "Raftan bir silah al. Sonra Kurt Arenası'na gidebilirsin."
        };
        [SerializeField, TextArea] string[] m_ActiveLines;
        [SerializeField, TextArea] string[] m_ClearedLines;
        [SerializeField, TextArea] string[] m_TurnedInLines;
        [Header("Dungeon quest (unlocked by the wolf turn-in)")]
        [SerializeField, TextArea] string[] m_DungeonActiveLines;
        [SerializeField, TextArea, Tooltip("The mine is open but the reward (staff) is still on the rack.")] string[] m_AwaitingRewardLines =
        {
            "Asayı raftan al. Kristali kılıç kırmaz, ancak ışık kırar."
        };
        [SerializeField, TextArea] string[] m_DungeonClearedLines;
        [SerializeField, TextArea] string[] m_FinishedLines;
        [Header("Rescue (said once, before the stage's lines, after the player fell)")]
        [SerializeField, TextArea] string[] m_RescuedFromForestLines =
        {
            "Seni ormanın kıyısında baygın buldum. Kurtlar az kalsın işini bitiriyordu.",
            "Yaraların sarıldı, gücün yerinde. Orman kapısı hâlâ açık: hazır olduğunda yeniden dene."
        };
        [SerializeField, TextArea] string[] m_RescuedFromMineLines =
        {
            "Seni madenin ağzından son anda çekip aldım. Gölge az kalsın seni de taşa çeviriyordu.",
            "Yaraların sarıldı, asan yanında. Maden kapısı açık: hazır olduğunda yeniden dene."
        };
        [SerializeField] UnityEvent m_Accepted = new UnityEvent();
        [SerializeField, Tooltip("The wolf quest is turned in (the mine opens).")] UnityEvent m_TurnedIn = new UnityEvent();
        [SerializeField, Tooltip("The dungeon quest is turned in: the end of the story.")] UnityEvent m_Finished = new UnityEvent();

        bool m_Started;

        public UnityEvent Accepted => m_Accepted;
        public UnityEvent TurnedIn => m_TurnedIn;
        public UnityEvent Finished => m_Finished;

        /// <summary>Raised after the giver's lines are refreshed (quest accepted, gear taken, quest cleared or turned in).</summary>
        public event Action StateChanged;

        /// <summary>True once the player holds at least one of the rack's quest weapons.</summary>
        public bool HasGear => HasAcquiredLinkedGear();

        void OnEnable()
        {
            m_Dialogue.Completed.AddListener(OnConversationCompleted);
            foreach (var gear in m_Gear)
                gear.Acquired += OnGearAcquired;
            if (m_Started)
                RefreshHub();
        }

        void OnDisable()
        {
            m_Dialogue.Completed.RemoveListener(OnConversationCompleted);
            foreach (var gear in m_Gear)
                gear.Acquired -= OnGearAcquired;
        }

        void Start()
        {
            m_Started = true;
            RefreshHub();
        }

        public void OnConversationCompleted()
        {
            // Usta has now said his rescue words (they came first in this conversation).
            var heardRescue = PlayerRescue.TryTakeUnheardRescue(out _);
            if (WolfQuestRun.TryAccept())
            {
                foreach (var gear in m_Gear)
                    if (gear != null && !IsReward(gear))
                        gear.Unlock();
                RefreshHub();
                m_Accepted.Invoke();
            }
            else if (WolfQuestRun.TryTurnIn())
            {
                DungeonQuestRun.TryAccept();   // Usta's story about the goblins ends with the mine gate opening
                GrantReward();
                m_TurnedIn.Invoke();
            }
            else if (DungeonQuestRun.TryTurnIn())
            {
                RefreshHub();
                m_Finished.Invoke();
            }
            else if (heardRescue)
                RefreshHub();
        }

        /// <summary>The wolf quest's reward: the staff appears on the rack and can be taken.</summary>
        public void GrantReward()
        {
            foreach (var gear in m_Gear)
            {
                if (gear == null || !IsReward(gear))
                    continue;
                gear.Unlock();
                gear.gameObject.SetActive(true);
            }
            RefreshHub();
        }

        bool IsReward(QuestGearPickup gear) => Array.IndexOf(m_RewardGear, gear.Id) >= 0;

        void OnGearAcquired()
        {
            if (WolfQuestRun.Stage == WolfQuestStage.Active || WolfQuestRun.Stage == WolfQuestStage.TurnedIn)
                RefreshHub();
        }

        void RefreshHub()
        {
            // The reward waits off the rack until it is earned (a carried copy has already removed the rack's one).
            foreach (var gear in m_Gear)
                if (gear != null && !gear.IsCarried && IsReward(gear))
                    gear.gameObject.SetActive(WolfQuestRun.IsGearUnlocked(gear.Id));
            ApplyStage();
            StateChanged?.Invoke();
        }

        void ApplyStage()
        {
            switch (WolfQuestRun.Stage)
            {
                case WolfQuestStage.Intro: return;
                case WolfQuestStage.Active:
                    if (!HasAcquiredLinkedGear())
                    {
                        SetLines(m_AwaitingGearLines);
                        return;
                    }
                    SetLines(m_ActiveLines);
                    break;
                case WolfQuestStage.Cleared: SetLines(m_ClearedLines); break;
                case WolfQuestStage.TurnedIn:
                    var lines = DungeonQuestRun.Stage switch
                    {
                        DungeonQuestStage.Active when !HasReward() => m_AwaitingRewardLines,
                        DungeonQuestStage.Active => m_DungeonActiveLines,
                        DungeonQuestStage.Cleared => m_DungeonClearedLines,
                        DungeonQuestStage.TurnedIn => m_FinishedLines,
                        _ => null
                    };
                    SetLines(lines != null && lines.Length > 0 ? lines : m_TurnedInLines);
                    break;
            }
            if (m_WolfDoor != null)
                m_WolfDoor.Open();
        }

        /// <summary>The stage's lines, with Usta's rescue words in front of them while he has not said them yet.</summary>
        void SetLines(string[] lines)
        {
            var rescue = PlayerRescue.UnheardRescue switch
            {
                RescueSite.Forest => m_RescuedFromForestLines,
                RescueSite.Mine => m_RescuedFromMineLines,
                _ => null
            };
            m_Dialogue.SetLines(PlayerRescue.WithRescueLines(rescue, lines));
        }

        bool HasReward()
        {
            foreach (var id in m_RewardGear)
                if (!WolfQuestRun.HasGear(id))
                    return false;
            return true;
        }

        bool HasAcquiredLinkedGear()
        {
            foreach (var gear in m_Gear)
            {
                if (WolfQuestRun.HasGear(gear.Id))
                    return true;
            }
            return false;
        }
    }
}
