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
        [SerializeField, TextArea] string[] m_ActiveLines;
        [SerializeField, TextArea] string[] m_ClearedLines;
        [SerializeField, TextArea] string[] m_TurnedInLines;
        [SerializeField] UnityEvent m_Accepted = new UnityEvent();
        [SerializeField] UnityEvent m_TurnedIn = new UnityEvent();

        public UnityEvent TurnedIn => m_TurnedIn;

        void OnEnable() => m_Dialogue.Completed.AddListener(OnConversationCompleted);
        void OnDisable() => m_Dialogue.Completed.RemoveListener(OnConversationCompleted);

        void Start() => RefreshHub();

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

        void RefreshHub()
        {
            switch (WolfQuestRun.Stage)
            {
                case WolfQuestStage.Intro: return;
                case WolfQuestStage.Active: m_Dialogue.SetLines(m_ActiveLines); break;
                case WolfQuestStage.Cleared: m_Dialogue.SetLines(m_ClearedLines); break;
                case WolfQuestStage.TurnedIn: m_Dialogue.SetLines(m_TurnedInLines); break;
            }
            if (m_WolfDoor != null)
                m_WolfDoor.Open();
        }
    }
}
