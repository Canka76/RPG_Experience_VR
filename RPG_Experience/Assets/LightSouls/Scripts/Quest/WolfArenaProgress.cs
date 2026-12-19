using System.Collections;
using LightSouls.Combat;
using LightSouls.Player;
using LightSouls.World;
using UnityEngine;

namespace LightSouls.Quest
{
    [DisallowMultipleComponent]
    public sealed class WolfArenaProgress : MonoBehaviour
    {
        [SerializeField] WaveEncounter m_Encounter;
        [SerializeField] SceneTransitionDoor m_Exit;
        [SerializeField] GameObject m_Victory;
        [SerializeField] PlayerStats m_Player;
        [SerializeField] SpawnPoint m_Entry;
        [SerializeField] FadeSettings m_RetryFade = new FadeSettings();

        bool m_AttemptActive;

        void OnEnable()
        {
            m_Encounter.Completed.AddListener(OnEncounterCompleted);
            m_Player.Died.AddListener(OnPlayerDied);
        }

        void OnDisable()
        {
            m_Encounter.Completed.RemoveListener(OnEncounterCompleted);
            m_Player.Died.RemoveListener(OnPlayerDied);
        }

        void Start()
        {
            switch (WolfQuestRun.Stage)
            {
                case WolfQuestStage.Active:
                    m_AttemptActive = true;
                    m_Encounter.Begin();
                    break;
                case WolfQuestStage.Cleared:
                case WolfQuestStage.TurnedIn:
                    ShowVictory();
                    break;
            }
        }

        public void OnEncounterCompleted()
        {
            if (!m_AttemptActive || m_Player.IsDead || !WolfQuestRun.TryClear())
                return;
            m_AttemptActive = false;
            ShowVictory();
        }

        void ShowVictory()
        {
            m_Victory.SetActive(true);
            m_Exit.Open();
        }

        public void OnPlayerDied()
        {
            if (!m_AttemptActive)
                return;
            m_AttemptActive = false;
            StartCoroutine(RestartWhenReady());
        }

        IEnumerator RestartWhenReady()
        {
            while (SceneTransitioner.IsRunning)
                yield return null;
            SceneTransitioner.TryRestart(gameObject.scene.name, m_Entry.Id, m_RetryFade, this);
        }
    }
}
