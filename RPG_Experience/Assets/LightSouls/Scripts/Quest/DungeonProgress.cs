using System.Collections;
using LightSouls.Combat;
using LightSouls.Player;
using LightSouls.World;
using TMPro;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// The old mine ("Eski Maden"). The crystal-bound goblins wake after a short preparation; once every one of them is
    /// down, the iron gate to the deep hall rises. Stepping into the hall wakes Grukk; when he falls the Shadow Heart
    /// shatters, the evil aura lifts, the quest is cleared and a trail of light leads back to the opened way out. Falling
    /// sends the player to Usta's courtyard (<see cref="PlayerRescue"/>); the mine starts fresh when they come back.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DungeonProgress : MonoBehaviour
    {
        [SerializeField] EnemyAI[] m_Goblins = System.Array.Empty<EnemyAI>();
        [SerializeField, Tooltip("Inactive in the scene; woken when the player steps into the deep hall.")] BossAI m_Boss;
        [SerializeField] GateLift m_BossGate;
        [SerializeField, Tooltip("The way out: lifted when the heart is broken (its door opens at the same time).")] GateLift m_ExitGate;
        [SerializeField] Transform m_BossHall;
        [SerializeField] Vector3 m_BossHallHalfSize = new Vector3(8f, 4f, 8f);
        [SerializeField] Transform m_Heart;
        [SerializeField] Light m_HeartLight;
        [SerializeField] SceneTransitionDoor m_Exit;
        [SerializeField] TMP_Text m_ExitSign;
        [SerializeField] TMP_Text m_StatusMessage;
        [SerializeField] PlayerStats m_Player;
        [SerializeField] SpawnPoint m_Entry;
        [SerializeField, Min(0f)] float m_PreparationSeconds = 5f;
        [SerializeField, Min(0f), Tooltip("Pause after the player falls before the view fades for Usta's rescue.")]
        float m_DefeatMessageSeconds = 2f;
        [SerializeField, Tooltip("The fade of the rescue (to Usta's courtyard).")] FadeSettings m_RetryFade = new FadeSettings();
        [SerializeField, Tooltip("Glowing motes from the heart's hall to the exit, lit once the heart is broken.")] LightTrail m_ExitTrail;
        [Header("Once the heart is broken")]
        [SerializeField] Color m_ClearFogColor = new Color(0.16f, 0.15f, 0.14f);
        [SerializeField, Min(0f)] float m_ClearFogDensity = 0.02f;
        [SerializeField] Color m_ClearAmbient = new Color(0.32f, 0.29f, 0.25f);

        enum Phase { Waiting, Preparing, Goblins, GateOpen, Boss, Cleared, Failed }

        Phase m_Phase;
        int m_GoblinsLeft;
        bool m_TrailPointsIn;
        int m_MessageId;

        // The mine is dark on purpose, but the player has to find the way: a soft lantern follows the head.
        static readonly Color k_LanternColor = new Color(1f, 0.82f, 0.6f);
        const float k_LanternIntensity = 1.6f;
        const float k_LanternRange = 7f;
        const float k_GoblinNoteSeconds = 4f;
        Vector3 m_HeartScale;
        Camera m_Head;

#if UNITY_EDITOR
        /// <summary>Editor only: pressing Play in the mine itself starts the story at the mine, with every weapon.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartQuestWhenPlayedDirectly()
        {
            if (DungeonQuestRun.Stage != DungeonQuestStage.Locked || FindFirstObjectByType<DungeonProgress>() == null)
                return;
            StoryProgress.SkipToDungeon();
            Debug.Log("[Dungeon] Played directly in the editor: story skipped to the mine, with all gear.");
        }
#endif

        void OnEnable()
        {
            if (m_Player != null)
                m_Player.Died.AddListener(OnPlayerDied);
            if (m_Boss != null)
                m_Boss.Died.AddListener(OnBossDied);
            foreach (var goblin in m_Goblins)
                if (goblin != null)
                    goblin.Died.AddListener(OnGoblinDied);
        }

        void OnDisable()
        {
            if (m_Player != null)
                m_Player.Died.RemoveListener(OnPlayerDied);
            if (m_Boss != null)
                m_Boss.Died.RemoveListener(OnBossDied);
            foreach (var goblin in m_Goblins)
                if (goblin != null)
                    goblin.Died.RemoveListener(OnGoblinDied);
        }

        void Start()
        {
            if (m_Heart != null)
                m_HeartScale = m_Heart.localScale;
            if (m_Boss != null)
                m_Boss.gameObject.SetActive(false);
            foreach (var goblin in m_Goblins)
                if (goblin != null)
                    goblin.gameObject.SetActive(false);

            AddLantern();
            if (DungeonQuestRun.Stage == DungeonQuestStage.Active)
            {
                m_Phase = Phase.Preparing;
                StartCoroutine(Prepare());
            }
            else if (DungeonQuestRun.LightRestored)
            {
                // Back in a cleared mine: the heart is gone, the gate is up, the way out is open.
                if (m_Heart != null)
                    m_Heart.gameObject.SetActive(false);
                if (m_HeartLight != null)
                    m_HeartLight.enabled = false;
                if (m_BossGate != null)
                    m_BossGate.OpenAtOnce();
                if (m_ExitGate != null)
                    m_ExitGate.OpenAtOnce();
                LiftAura(1f);
                m_Phase = Phase.Cleared;
                ShowVictory();
            }
        }

        void Update()
        {
            // The Shadow Heart breathes while it is whole.
            if (m_Heart != null && m_Phase != Phase.Cleared && m_Heart.gameObject.activeSelf)
            {
                var pulse = 1f + Mathf.Sin(Time.time * 2.2f) * 0.04f;
                m_Heart.localScale = m_HeartScale * pulse;
                m_Heart.Rotate(0f, 12f * Time.deltaTime, 0f, Space.World);
                if (m_HeartLight != null)
                    m_HeartLight.intensity = 2.2f + Mathf.Sin(Time.time * 2.2f) * 0.6f;
            }

            if (m_Phase == Phase.GateOpen && m_BossHall != null && Head() != null)
            {
                var local = m_BossHall.InverseTransformPoint(Head().transform.position);
                if (Mathf.Abs(local.x) < m_BossHallHalfSize.x && Mathf.Abs(local.z) < m_BossHallHalfSize.z)
                    StartCoroutine(WakeBoss());
            }
        }

        IEnumerator Prepare()
        {
            while (SceneTransitioner.IsRunning)
                yield return null;
            ShowMessage("Eski Maden\nTaş adımlar yaklaşıyor · Asanı sırtından al");
            yield return new WaitForSecondsRealtime(m_PreparationSeconds);
            if (m_Phase != Phase.Preparing)
                yield break;
            HideMessage();

            m_GoblinsLeft = 0;
            foreach (var goblin in m_Goblins)
            {
                if (goblin == null)
                    continue;
                goblin.gameObject.SetActive(true);
                m_GoblinsLeft++;
            }
            m_Phase = Phase.Goblins;
            if (m_GoblinsLeft == 0)
            {
                StartCoroutine(OpenBossGate());
                yield break;
            }
            // Only the first hall's goblins see the player from the entrance; the rest wait deeper in. The light trail
            // (the way out, later) shows the way in for now, flowing deeper into the mine.
            if (m_ExitTrail != null)
            {
                m_ExitTrail.Reverse();
                m_TrailPointsIn = true;
                m_ExitTrail.Ignite();
            }
        }

        void AddLantern()
        {
            var head = Head();
            if (head == null || head.transform.Find("Mine Lantern") != null)
                return;
            var lantern = new GameObject("Mine Lantern").AddComponent<Light>();
            lantern.transform.SetParent(head.transform, false);
            lantern.transform.localPosition = new Vector3(0f, 0.1f, 0.1f);
            lantern.type = LightType.Point;
            lantern.color = k_LanternColor;
            lantern.intensity = k_LanternIntensity;
            lantern.range = k_LanternRange;
            lantern.shadows = LightShadows.None;
        }

        void OnGoblinDied()
        {
            if (m_Phase != Phase.Goblins)
                return;
            m_GoblinsLeft--;
            if (m_GoblinsLeft <= 0)
                StartCoroutine(OpenBossGate());
            else
                StartCoroutine(ShowFor($"Bir goblin düştü · {m_GoblinsLeft} kaldı\n<size=60%>Işık yolunu izle, derinlere ilerle</size>",
                    k_GoblinNoteSeconds));
        }

        IEnumerator OpenBossGate()
        {
            m_Phase = Phase.GateOpen;
            ShowMessage("Derinlerde demir gıcırdıyor...\nGölge Kalbi'nin salonu açıldı");
            if (m_BossGate != null)
                m_BossGate.Open();
            yield return new WaitForSecondsRealtime(4.5f);
            if (m_Phase == Phase.GateOpen)
                HideMessage();
        }

        IEnumerator WakeBoss()
        {
            m_Phase = Phase.Boss;
            ShowMessage("Grukk uyandı!\nGölge Kalbi'nin bekçisi");
            yield return new WaitForSecondsRealtime(2.5f);
            if (m_Phase != Phase.Boss)
                yield break;
            HideMessage();
            if (m_Boss != null)
                m_Boss.gameObject.SetActive(true);
            else
                Clear();
        }

        void OnBossDied()
        {
            if (m_Phase == Phase.Boss && (m_Player == null || !m_Player.IsDead))
                Clear();
        }

        void Clear()
        {
            m_Phase = Phase.Cleared;
            DungeonQuestRun.TryClear();
            PlayerRescue.Forget();   // Usta now talks about the victory, not about the last fall
            StartCoroutine(ShatterHeart());
        }

        IEnumerator ShatterHeart()
        {
            ShowMessage("Grukk'un taş kabuğu çatlıyor...");
            yield return new WaitForSecondsRealtime(1.5f);
            if (m_Heart != null)
            {
                var start = m_Heart.localScale;
                for (var t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
                {
                    m_Heart.localScale = start * (1f + 0.35f * t);
                    if (m_HeartLight != null)
                        m_HeartLight.intensity = Mathf.Lerp(3f, 12f, t);
                    yield return null;
                }
                m_Heart.gameObject.SetActive(false);
            }
            for (var t = 0f; t < 1f; t += Time.deltaTime / 4f)
            {
                if (m_HeartLight != null)
                {
                    m_HeartLight.color = Color.Lerp(m_HeartLight.color, new Color(1f, 0.9f, 0.7f), t);
                    m_HeartLight.intensity = Mathf.Lerp(12f, 0f, t);
                }
                LiftAura(t);
                yield return null;
            }
            if (m_HeartLight != null)
                m_HeartLight.enabled = false;
            LiftAura(1f);
            ShowVictory();
        }

        Color m_DarkFog, m_DarkAmbient;
        float m_DarkDensity;
        bool m_HasDark;

        void LiftAura(float k)
        {
            if (!m_HasDark)
            {
                m_HasDark = true;
                m_DarkFog = RenderSettings.fogColor;
                m_DarkDensity = RenderSettings.fogDensity;
                m_DarkAmbient = RenderSettings.ambientLight;
            }
            RenderSettings.fogColor = Color.Lerp(m_DarkFog, m_ClearFogColor, k);
            RenderSettings.fogDensity = Mathf.Lerp(m_DarkDensity, m_ClearFogDensity, k);
            RenderSettings.ambientLight = Color.Lerp(m_DarkAmbient, m_ClearAmbient, k);
        }

        IEnumerator ShowFor(string text, float seconds)
        {
            ShowMessage(text);
            var id = m_MessageId;
            yield return new WaitForSecondsRealtime(seconds);
            if (id == m_MessageId && m_Phase == Phase.Goblins)
                HideMessage();
        }

        void ShowVictory()
        {
            if (m_TrailPointsIn && m_ExitTrail != null)
            {
                m_ExitTrail.Reverse();   // the trail now leads out again
                m_TrailPointsIn = false;
            }
            ShowMessage("Gölge Kalbi paramparça!\nKaranlık dağılıyor · Köye dön");
            if (m_ExitSign != null)
                m_ExitSign.text = "Köye Dön";
            if (m_ExitGate != null)
                m_ExitGate.Open();
            if (m_Exit != null)
                m_Exit.Open();
            if (m_ExitTrail != null)
                m_ExitTrail.Ignite();
        }

        /// <summary>The player fell: Bilge Usta carries them back to his courtyard. The quest stays active; coming back restarts the mine.</summary>
        void OnPlayerDied()
        {
            if (m_Phase == Phase.Cleared || m_Phase == Phase.Failed)
                return;
            m_Phase = Phase.Failed;
            HideMessage();
            PlayerRescue.Begin(this, RescueSite.Mine, m_StatusMessage, m_RetryFade, m_DefeatMessageSeconds, m_Entry != null ? m_Entry.Id : string.Empty);
        }

        Camera Head()
        {
            if (m_Head == null)
                m_Head = Camera.main;
            return m_Head;
        }

        /// <summary>Shows the message in front of the player, where they are looking (it then stays put in the world).</summary>
        void ShowMessage(string text)
        {
            if (m_StatusMessage == null)
                return;
            m_MessageId++;
            m_StatusMessage.text = text;
            var head = Head();
            if (head != null)
            {
                var forward = head.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f)
                    forward = head.transform.up;
                forward.y = 0f;
                forward.Normalize();
                m_StatusMessage.transform.SetPositionAndRotation(head.transform.position + forward * 2.4f + Vector3.up * 0.1f,
                    Quaternion.LookRotation(forward));
            }
            m_StatusMessage.gameObject.SetActive(true);
        }

        void HideMessage()
        {
            if (m_StatusMessage != null)
                m_StatusMessage.gameObject.SetActive(false);
        }
    }
}
