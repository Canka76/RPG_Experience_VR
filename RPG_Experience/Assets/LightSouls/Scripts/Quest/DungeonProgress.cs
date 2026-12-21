using System.Collections;
using LightSouls.Combat;
using LightSouls.Player;
using LightSouls.World;
using TMPro;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// The old mine ("Eski Maden"). The crystal-bound goblins wake after a short preparation, room by room: each room
    /// (<see cref="m_Rooms"/>) ends in an iron gate that rises once every goblin in it is down, and the goblins of the next
    /// room wake then. After the last room the gate to the deep hall rises. Stepping into the hall wakes Grukk; when he falls the Shadow Heart
    /// shatters, the evil aura lifts, the quest is cleared and a trail of light leads back to the opened way out. Falling
    /// sends the player to Usta's courtyard (<see cref="PlayerRescue"/>); the mine starts fresh when they come back.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DungeonProgress : MonoBehaviour
    {
        [System.Serializable]
        public sealed class RoomStage
        {
            [Tooltip("Shown when the room's gate opens.")] public string Name;
            public EnemyAI[] Goblins = System.Array.Empty<EnemyAI>();
            [Tooltip("The gate at the room's far end: shut until its goblins are down. Empty: none.")] public GateLift Gate;
        }

        [SerializeField] EnemyAI[] m_Goblins = System.Array.Empty<EnemyAI>();
        [SerializeField, Tooltip("The rooms in walking order. Empty: every goblin wakes at once and only the deep hall has a gate.")]
        RoomStage[] m_Rooms = System.Array.Empty<RoomStage>();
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
        [SerializeField, Min(0f), Tooltip("How long the victory words stay before the view fades to the village.")]
        float m_VictorySeconds = 4f;
        const string k_VillageScene = "AnaScene";
        const string k_VillageSpawn = "village-from-dungeon";
        [SerializeField, Min(0f), Tooltip("Pause after the player falls before the view fades for Usta's rescue.")]
        float m_DefeatMessageSeconds = 2f;
        [SerializeField, Tooltip("The fade of the rescue (to Usta's courtyard).")] FadeSettings m_RetryFade = new FadeSettings();
        [SerializeField, Tooltip("Unused: the mine now ends with a fade to the village. Kept for old scenes (never lit).")] LightTrail m_ExitTrail;
        [Header("Once the heart is broken")]
        [SerializeField] Color m_ClearFogColor = new Color(0.16f, 0.15f, 0.14f);
        [SerializeField, Min(0f)] float m_ClearFogDensity = 0.02f;
        [SerializeField] Color m_ClearAmbient = new Color(0.32f, 0.29f, 0.25f);

        enum Phase { Waiting, Preparing, Goblins, GateOpen, Boss, Cleared, Failed }

        Phase m_Phase;
        int m_GoblinsLeft;
        int m_Room;
        int m_MessageId;

        // The mine is dark on purpose, but the player has to find the way: a faint, flickering torch glow follows the
        // head, like light carried in the hand rather than a spotlight.
        static readonly Color k_LanternColor = new Color(1f, 0.68f, 0.42f);
        const float k_LanternIntensity = 0.7f;
        const float k_LanternRange = 5f;
        const float k_LanternFlicker = 0.12f;
        Light m_Lantern;
        const float k_GoblinNoteSeconds = 4f;
        // When no goblin is this close any more, the next ones deeper in come for the player (two at a time).
        const float k_EngagedDistance = 10f;
        const int k_HuntersPerCall = 2;
        const float k_HuntRange = 200f;
        // A crystal thrower that sees the player brings the stone goblins standing near it: the throwers shoot from
        // afar (7 m) while the brutes, who see only 10 m and must walk, used to stay behind out of sight.
        const float k_PackRadius = 9f;
        const float k_RallyInterval = 0.5f;
        float m_NextRally;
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

            LightWithoutBake();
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
                foreach (var room in m_Rooms)
                    if (room != null && room.Gate != null)
                        room.Gate.OpenAtOnce();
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

            if (m_Phase == Phase.Goblins && Time.time >= m_NextRally)
            {
                m_NextRally = Time.time + k_RallyInterval;
                RallyBrutesToThrowers();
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
            ShowMessage("Eski Maden\nTaş adımlar yaklaşıyor · Asanı sağ kalçandan al");
            yield return new WaitForSecondsRealtime(m_PreparationSeconds);
            if (m_Phase != Phase.Preparing)
                yield break;
            HideMessage();

            m_GoblinsLeft = 0;
            m_Phase = Phase.Goblins;
            if (m_Rooms.Length > 0)
            {
                m_Room = -1;
                NextRoom();
                yield break;
            }
            foreach (var goblin in m_Goblins)
            {
                if (goblin == null)
                    continue;
                goblin.gameObject.SetActive(true);
                m_GoblinsLeft++;
            }
            if (m_GoblinsLeft == 0)
            {
                StartCoroutine(OpenBossGate());
                yield break;
            }
        }

        /// <summary>Every thrower that has the player in sight calls the melee goblins around it to charge.</summary>
        void RallyBrutesToThrowers()
        {
            var head = Head();
            if (head == null)
                return;
            var player = head.transform.position;
            foreach (var thrower in m_Goblins)
            {
                if (!IsAwake(thrower) || !IsRanged(thrower))
                    continue;
                var flat = thrower.transform.position - player;
                flat.y = 0f;
                if (flat.magnitude > thrower.DetectionRange)
                    continue;
                foreach (var brute in m_Goblins)
                {
                    if (!IsAwake(brute) || IsRanged(brute) || brute.DetectionRange >= k_HuntRange)
                        continue;
                    if ((brute.transform.position - thrower.transform.position).sqrMagnitude <= k_PackRadius * k_PackRadius)
                        brute.DetectionRange = k_HuntRange;
                }
            }
        }

        static bool IsAwake(EnemyAI goblin) => goblin != null && !goblin.IsDead && goblin.gameObject.activeInHierarchy;

        /// <summary>A crystal thrower (it attacks through <see cref="ProjectileAttack"/>); the others are melee brutes.</summary>
        static bool IsRanged(EnemyAI goblin) => goblin.GetComponent<ProjectileAttack>() != null;

        /// <summary>No goblin near the player any more: the nearest ones still waiting deeper in come hunting.</summary>
        void CallHuntersIfIdle()
        {
            var head = Head();
            if (head == null)
                return;
            var player = head.transform.position;
            var waiting = new System.Collections.Generic.List<EnemyAI>();
            foreach (var goblin in m_Goblins)
            {
                if (goblin == null || goblin.IsDead || !goblin.gameObject.activeInHierarchy)
                    continue;
                var flat = goblin.transform.position - player;
                flat.y = 0f;
                if (flat.magnitude < k_EngagedDistance || goblin.DetectionRange >= k_HuntRange)
                    return;   // someone is already on the player
                waiting.Add(goblin);
            }
            if (waiting.Count == 0)
                return;
            waiting.Sort((a, b) => (a.transform.position - player).sqrMagnitude.CompareTo((b.transform.position - player).sqrMagnitude));
            for (var i = 0; i < waiting.Count && i < k_HuntersPerCall; ++i)
                waiting[i].DetectionRange = k_HuntRange;
            StartCoroutine(ShowFor($"Derinlerden goblinler geliyor! · {m_GoblinsLeft} kaldı\n<size=60%>Ya da derinlere inip onları bul</size>",
                k_GoblinNoteSeconds));
        }

        /// <summary>
        /// The torches are baked lights: until the mine's lighting has been baked (Build Full Story Pass rebuilds the
        /// scene and drops the old bake) they light nothing, and the stone, the goblins and the crystals were all lit by
        /// the violet ambient alone, so everything looked pink. Without a bake the mine gets a warm torch-coloured
        /// ambient instead, lighter fog and a brighter lantern, so it stays readable.
        /// </summary>
        void LightWithoutBake()
        {
            if (LightmapSettings.lightmaps != null && LightmapSettings.lightmaps.Length > 0)
                return;
            Debug.Log("[Dungeon] The mine's lighting is not baked (LightSouls/Story/3b · Bake Dungeon Lighting): using the unbaked fallback light.", this);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.3f, 0.25f);
            RenderSettings.fogColor = new Color(0.06f, 0.05f, 0.05f);
            RenderSettings.fogDensity = Mathf.Min(RenderSettings.fogDensity, 0.03f);
            m_Unbaked = true;
        }

        bool m_Unbaked;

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
            lantern.range = m_Unbaked ? k_LanternRange * 1.6f : k_LanternRange;
            lantern.shadows = LightShadows.None;
            m_Lantern = lantern;
        }

        void LateUpdate()
        {
            if (m_Lantern == null)
                return;
            // Two slow waves: a living flame, never a strobe.
            var t = Time.time;
            var flicker = Mathf.Sin(t * 7.3f) * 0.6f + Mathf.Sin(t * 13.1f + 1.7f) * 0.4f;
            m_Lantern.intensity = k_LanternIntensity * (m_Unbaked ? 1.8f : 1f) * (1f + k_LanternFlicker * flicker);
        }

        /// <summary>Wakes the next room with goblins in it; past the last one, the deep hall's gate rises.</summary>
        void NextRoom()
        {
            while (++m_Room < m_Rooms.Length)
            {
                m_GoblinsLeft = 0;
                foreach (var goblin in RoomGoblins(m_Room))
                {
                    goblin.gameObject.SetActive(true);
                    m_GoblinsLeft++;
                }
                if (m_GoblinsLeft > 0)
                    return;
                OpenRoomGate(m_Room);   // nobody here: its gate is open from the start
            }
            StartCoroutine(OpenBossGate());
        }

        System.Collections.Generic.IEnumerable<EnemyAI> RoomGoblins(int room)
        {
            var stage = m_Rooms[room];
            if (stage == null || stage.Goblins == null)
                yield break;
            foreach (var goblin in stage.Goblins)
                if (goblin != null && !goblin.IsDead)
                    yield return goblin;
        }

        void OpenRoomGate(int room)
        {
            var gate = m_Rooms[room] != null ? m_Rooms[room].Gate : null;
            if (gate != null)
                gate.Open();
        }

        void OnGoblinDied()
        {
            if (m_Phase != Phase.Goblins)
                return;
            if (m_Rooms.Length > 0 && m_Room >= 0 && m_Room < m_Rooms.Length)
            {
                m_GoblinsLeft = 0;
                foreach (var _ in RoomGoblins(m_Room))
                    m_GoblinsLeft++;
                if (m_GoblinsLeft > 0)
                {
                    StartCoroutine(ShowFor($"Bir goblin düştü · bu salonda {m_GoblinsLeft} kaldı", k_GoblinNoteSeconds));
                    CallHuntersIfIdle();
                    return;
                }
                var cleared = m_Room;
                OpenRoomGate(cleared);
                NextRoom();
                if (m_Phase == Phase.Goblins)
                {
                    var name = m_Rooms[cleared] != null && !string.IsNullOrEmpty(m_Rooms[cleared].Name) ? m_Rooms[cleared].Name : "Salon";
                    StartCoroutine(ShowFor($"{name} temizlendi\n<size=60%>Demir kapı açılıyor · ilerle</size>", k_GoblinNoteSeconds));
                }
                return;
            }
            m_GoblinsLeft--;
            if (m_GoblinsLeft <= 0)
                StartCoroutine(OpenBossGate());
            else
            {
                StartCoroutine(ShowFor($"Bir goblin düştü · {m_GoblinsLeft} kaldı\n<size=60%>Derinlere ilerle</size>",
                    k_GoblinNoteSeconds));
                CallHuntersIfIdle();
            }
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

            // No walk back: the mine is won, the view fades and the player is home, at the village's mine gate.
            ShowMessage("Madeni temizledin, tebrikler!\n<size=60%>Gölge Kalbi paramparça · Işık köye dönüyor</size>");
            yield return new WaitForSecondsRealtime(m_VictorySeconds);
            var scene = m_Exit != null && !string.IsNullOrEmpty(m_Exit.TargetScene) ? m_Exit.TargetScene : k_VillageScene;
            var spawn = m_Exit != null && !string.IsNullOrEmpty(m_Exit.SpawnPointId) ? m_Exit.SpawnPointId : k_VillageSpawn;
            if (!SceneTransitioner.TryStart(scene, spawn, m_RetryFade, this))
                ShowVictory();   // a transition already running: at least open the way out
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

        /// <summary>Back in a cleared mine: the way out is open (no trail: the mine is not walked back any more).</summary>
        void ShowVictory()
        {
            ShowMessage("Maden temiz · Köye dön");
            if (m_ExitSign != null)
                m_ExitSign.text = "Köye Dön";
            if (m_ExitGate != null)
                m_ExitGate.Open();
            if (m_Exit != null)
                m_Exit.Open();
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
