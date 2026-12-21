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
        [SerializeField, Min(0f), Tooltip("Pause after the player falls before the view fades for Usta's rescue.")]
        float m_DefeatMessageSeconds = 2f;
        [SerializeField, Tooltip("The fade of the rescue (to Usta's courtyard).")] FadeSettings m_RetryFade = new FadeSettings();
        [Header("Boss (optional)")]
        [SerializeField, Tooltip("Inactive in the scene; woken after the last wave. Empty = the arena clears with the waves.")]
        BossAI m_Boss;
        [SerializeField, Min(0f)] float m_BossIntroSeconds = 3f;

        /// <summary>
        /// TEMPORARY (until the forest fight can be tested in VR): entering the forest counts as winning it. The player
        /// arrives, sees the victory line and is taken back to the village with the quest cleared, so the story after
        /// the forest can be played. Set to false to fight again (the PlayMode tests do).
        /// </summary>
        public static bool SkipFight = true;
        const float k_SkipMessageSeconds = 2.5f;

        bool m_AttemptActive;
        bool m_CombatStarted;
        bool m_BossStarted;

#if UNITY_EDITOR
        /// <summary>
        /// Editor only: pressing Play in WolfArena itself (not coming from the workshop) would show an empty arena, since
        /// the waves start only for an accepted quest and only gear picked up in the workshop appears on the rack.
        /// Start as if the quest were accepted and the sword taken (the staff is the wolves' reward). Runs before any Start().
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartQuestWhenPlayedDirectly()
        {
            if (WolfQuestRun.Stage != WolfQuestStage.Intro || FindFirstObjectByType<WolfArenaProgress>() == null)
                return;
            WolfQuestRun.TryAccept();
            var catalog = LightSouls.Interaction.GearCatalog.Instance;
            if (catalog != null)
            {
                foreach (var prefab in catalog.Prefabs)
                {
                    if (prefab == null || prefab.Id == "staff")
                        continue;
                    WolfQuestRun.UnlockGear(prefab.Id);
                    WolfQuestRun.TryAcquireGear(prefab.Id);
                }
            }
            Debug.Log("[WolfArena] Played directly in the editor: quest started with the sword, as if coming from the courtyard.");
        }
#endif

        void OnEnable()
        {
            m_Encounter.Completed.AddListener(OnEncounterCompleted);
            m_Player.Died.AddListener(OnPlayerDied);
            if (m_Boss != null)
                m_Boss.Died.AddListener(OnBossDied);
        }

        void OnDisable()
        {
            m_Encounter.Completed.RemoveListener(OnEncounterCompleted);
            m_Player.Died.RemoveListener(OnPlayerDied);
            if (m_Boss != null)
                m_Boss.Died.RemoveListener(OnBossDied);
        }

        void Start()
        {
            if (m_Boss != null)
                m_Boss.gameObject.SetActive(false);
            switch (WolfQuestRun.Stage)
            {
                case WolfQuestStage.Active when SkipFight:
                    StartCoroutine(SkipToExit());
                    break;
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
            if (!m_AttemptActive || !m_CombatStarted || m_Player.IsDead)
                return;
            if (m_Boss != null && !m_BossStarted)
            {
                m_BossStarted = true;
                StartCoroutine(WakeBoss());
                return;
            }
            if (m_Boss == null)
                Clear();
        }

        public void OnBossDied()
        {
            if (m_BossStarted && m_AttemptActive && !m_Player.IsDead)
                Clear();
        }

        void Clear()
        {
            if (!WolfQuestRun.TryClear())
                return;
            PlayerRescue.Forget();   // Usta now talks about the victory, not about the last fall
            m_AttemptActive = false;
            ShowVictory();
        }

        IEnumerator WakeBoss()
        {
            // A breather between the pack and the Alpha: the player starts the boss fight at full health.
            if (m_Player != null && !m_Player.IsDead)
                m_Player.Heal(m_Player.MaxHealth);
            ShowMessage("Uluma yankılanıyor...\nAlfa Kurt geliyor!\n<size=60%>Canın tazelendi</size>");
            yield return new WaitForSecondsRealtime(m_BossIntroSeconds);
            if (!m_AttemptActive)
                yield break;
            if (m_StatusMessage != null)
                m_StatusMessage.gameObject.SetActive(false);
            m_Boss.gameObject.SetActive(true);
        }

        IEnumerator PrepareAttempt()
        {
            // Give the player the full preparation time after the arrival fade.
            while (SceneTransitioner.IsRunning)
                yield return null;

            if (!m_AttemptActive)
                yield break;

            ShowMessage("Hazırlan\nKılıcını sol kalçandan çek");
            yield return new WaitForSecondsRealtime(m_PreparationSeconds);
            if (!m_AttemptActive)
                yield break;

            if (m_StatusMessage != null)
                m_StatusMessage.gameObject.SetActive(false);
            m_CombatStarted = true;
            m_Encounter.Begin();
        }

        IEnumerator SkipToExit()
        {
            while (SceneTransitioner.IsRunning)
                yield return null;
            Debug.Log("[WolfArena] SkipFight is on: the forest counts as won (temporary, for testing the later story).");
            Clear();
            yield return new WaitForSecondsRealtime(k_SkipMessageSeconds);
            if (m_Exit != null && !SceneTransitioner.IsRunning)
                SceneTransitioner.TryStart(m_Exit.TargetScene, m_Exit.SpawnPointId, null, this);
        }

        void ShowVictory()
        {
            ShowMessage(m_Boss != null ? "Alfa Kurt yenildi!\nAma gökyüzü hâlâ karanlık · Köye dön" : "Kurtlar yenildi\nKöye dön");
            if (m_ExitSign != null)
                m_ExitSign.text = "Köye dön";
            m_Exit.Open();
        }

        void ShowMessage(string text)
        {
            if (m_StatusMessage == null)
                return;

            m_StatusMessage.text = text;
            m_StatusMessage.gameObject.SetActive(true);
        }

        /// <summary>The player fell: Bilge Usta carries them back to his courtyard. The quest stays active; coming back restarts the arena.</summary>
        public void OnPlayerDied()
        {
            if (!m_AttemptActive)
                return;
            m_AttemptActive = false;
            if (m_StatusMessage != null)
                m_StatusMessage.gameObject.SetActive(false);
            PlayerRescue.Begin(this, RescueSite.Forest, m_StatusMessage, m_RetryFade, m_DefeatMessageSeconds, m_Entry != null ? m_Entry.Id : string.Empty);
        }
    }
}
