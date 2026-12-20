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
        [SerializeField] SceneTransitionDoor m_WolfDoor;
        [SerializeField, TextArea] string[] m_AwaitingGearLines =
        {
            "Raftan bir silah al. Sonra Kurt Arenası'na gidebilirsin."
        };
        [SerializeField, TextArea] string[] m_ActiveLines;
        [SerializeField, TextArea] string[] m_ClearedLines;
        [SerializeField, TextArea] string[] m_TurnedInLines;
        [SerializeField] UnityEvent m_Accepted = new UnityEvent();
        [SerializeField] UnityEvent m_TurnedIn = new UnityEvent();

        bool m_Started;

        public UnityEvent Accepted => m_Accepted;
        public UnityEvent TurnedIn => m_TurnedIn;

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
            if (WolfQuestRun.TryAccept())
            {
                foreach (var gear in m_Gear)
                    gear.Unlock();
                RefreshHub();
                m_Accepted.Invoke();
            }
            else if (WolfQuestRun.TryTurnIn())
            {
                RefreshHub();
                m_TurnedIn.Invoke();
            }
        }

        void OnGearAcquired()
        {
            if (WolfQuestRun.Stage == WolfQuestStage.Active && (m_WolfDoor == null || !m_WolfDoor.IsOpen))
                RefreshHub();
        }

        void RefreshHub()
        {
            switch (WolfQuestRun.Stage)
            {
                case WolfQuestStage.Intro: return;
                case WolfQuestStage.Active:
                    if (!HasAcquiredLinkedGear())
                    {
                        m_Dialogue.SetLines(m_AwaitingGearLines);
                        return;
                    }
                    m_Dialogue.SetLines(m_ActiveLines);
                    break;
                case WolfQuestStage.Cleared: m_Dialogue.SetLines(m_ClearedLines); break;
                case WolfQuestStage.TurnedIn: m_Dialogue.SetLines(m_TurnedInLines); break;
            }
            if (m_WolfDoor != null)
                m_WolfDoor.Open();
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
