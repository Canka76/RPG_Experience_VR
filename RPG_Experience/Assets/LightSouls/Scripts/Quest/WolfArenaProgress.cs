using System.Collections;
using LightSouls.Combat;
using LightSouls.Player;
using LightSouls.World;
using TMPro;
using UnityEngine;

namespace LightSouls.Quest
{
    [DisallowMultipleComponent]
    public sealed class WolfArenaProgress : MonoBehaviour
    {
        [SerializeField] WaveEncounter m_Encounter;
        [SerializeField] SceneTransitionDoor m_Exit;
        [SerializeField] TMP_Text m_StatusMessage;
        [SerializeField] TMP_Text m_ExitSign;
        [SerializeField] PlayerStats m_Player;
        [SerializeField] SpawnPoint m_Entry;
        [SerializeField, Min(0f)] float m_PreparationSeconds = 5f;
        [SerializeField, Min(0f)] float m_DefeatMessageSeconds = 2f;
        [SerializeField] FadeSettings m_RetryFade = new FadeSettings();

        bool m_AttemptActive;
        bool m_CombatStarted;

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
                    StartCoroutine(PrepareAttempt());
                    break;
                case WolfQuestStage.Cleared:
                case WolfQuestStage.TurnedIn:
                    ShowVictory();
                    break;
            }
        }

        public void OnEncounterCompleted()
        {
            if (!m_AttemptActive || !m_CombatStarted || m_Player.IsDead || !WolfQuestRun.TryClear())
                return;
            m_AttemptActive = false;
            ShowVictory();
        }

        IEnumerator PrepareAttempt()
        {
            // Give the player the full preparation time after the arrival fade.
            while (SceneTransitioner.IsRunning)
                yield return null;

            if (!m_AttemptActive)
                yield break;

            ShowMessage("Hazırlan\nRaftaki silahını kavra");
            yield return new WaitForSecondsRealtime(m_PreparationSeconds);
            if (!m_AttemptActive)
                yield break;

            if (m_StatusMessage != null)
                m_StatusMessage.gameObject.SetActive(false);
            m_CombatStarted = true;
            m_Encounter.Begin();
        }

        void ShowVictory()
        {
            ShowMessage("Kurtlar yenildi\nAtölyeye dön");
            if (m_ExitSign != null)
                m_ExitSign.text = "Atölyeye dön";
            m_Exit.Open();
        }

        void ShowMessage(string text)
        {
            if (m_StatusMessage == null)
                return;

            m_StatusMessage.text = text;
            m_StatusMessage.gameObject.SetActive(true);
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

            ShowMessage("Yenildin\nArena yeniden başlıyor");
            yield return new WaitForSecondsRealtime(m_DefeatMessageSeconds);
            if (!SceneTransitioner.TryRestart(gameObject.scene.name, m_Entry.Id, m_RetryFade, this))
                ShowMessage("Arena yeniden açılamadı\nOyunu yeniden başlat");
        }
    }
}
