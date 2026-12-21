using System.Collections;
using LightSouls.Player;
using LightSouls.World.Loading;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.World
{
    /// <summary>
    /// K12.1 – Runs one scene change from start to end: fade out → show the <see cref="LoadingScreen"/> → remember player
    /// stats → load the scene → cover the new camera and move the panel onto it → restore stats → move the rig to its
    /// <see cref="SpawnPoint"/> → wait until the scene is really ready → hide the panel → fade in.
    /// Created on demand and kept alive across the load (the door that started it is destroyed by the load).
    /// Only one transition can run at a time.
    /// </summary>
    public class SceneTransitioner : MonoBehaviour
    {
        static SceneTransitioner s_Current;

        string m_SceneName;
        string m_SpawnPointId;
        FadeSettings m_Fade;
        PlayerStatsSnapshot? m_Stats;
        bool m_RestoreFull;
        ScreenFader m_Fader;
        LoadingScreen m_Loading;

        /// <summary>True while a transition is running.</summary>
        public static bool IsRunning => s_Current != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Current = null; // supports "Enter Play Mode" without domain reload

        /// <summary>True when <paramref name="sceneName"/> is set and listed (enabled) in the build's scene list.</summary>
        public static bool CanLoad(string sceneName) =>
            !string.IsNullOrWhiteSpace(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);

        /// <summary>
        /// Starts a transition to <paramref name="sceneName"/>. Returns false (and logs why) when another transition is
        /// running or the scene cannot be loaded; in that case nothing fades.
        /// </summary>
        public static bool TryStart(string sceneName, string spawnPointId, FadeSettings fade, Object context = null)
            => TryBegin(sceneName, spawnPointId, fade, false, context);

        public static bool TryRestart(string sceneName, string spawnPointId, FadeSettings fade, Object context = null)
            => TryBegin(sceneName, spawnPointId, fade, true, context);

        static bool TryBegin(string sceneName, string spawnPointId, FadeSettings fade, bool restoreFull, Object context)
        {
            if (IsRunning)
            {
                Debug.LogWarning(
                    $"[SceneTransition] Ignoring transition to '{sceneName}': a transition to '{s_Current.m_SceneName}' is already running.",
                    context);
                return false;
            }

            if (!CanLoad(sceneName))
            {
                Debug.LogError(
                    $"[SceneTransition] Cannot load scene '{sceneName}': it is not in the build scene list. " +
                    "Add it under File > Build Profiles > Scene List (or fix the scene name on the door).", context);
                return false;
            }

            var runner = new GameObject($"[SceneTransition → {sceneName}]").AddComponent<SceneTransitioner>();
            DontDestroyOnLoad(runner.gameObject);
            runner.m_SceneName = sceneName;
            runner.m_SpawnPointId = spawnPointId;
            runner.m_Fade = fade ?? new FadeSettings();
            runner.m_RestoreFull = restoreFull;
            s_Current = runner;
            runner.StartCoroutine(runner.Run());
            return true;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            m_Loading?.Close();   // a transition destroyed half-way must not leave game time frozen
            m_Loading = null;
            if (s_Current == this)
                s_Current = null;
        }

        IEnumerator Run()
        {
            m_Fader = ScreenFader.GetOrCreate(FindPlayerCamera(null), m_Fade.FadeMaterial);
            if (m_Fader != null)
            {
                m_Fader.Color = m_Fade.Color;
                yield return m_Fader.FadeOut(m_Fade.FadeOutDuration);
            }

            m_Loading = new LoadingScreen(transform, m_SceneName);
            m_Loading.Show(FindPlayerCamera(null));

            m_Stats = CaptureStats(m_RestoreFull);

            SceneManager.sceneLoaded += OnSceneLoaded;
            var loading = SceneManager.LoadSceneAsync(m_SceneName, LoadSceneMode.Single);
            if (loading == null)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                Debug.LogError($"[SceneTransition] Loading '{m_SceneName}' failed to start.", this);
                yield return m_Loading.Hide();
                yield return FadeBackIn();
                Destroy(gameObject);
                yield break;
            }

            while (!loading.isDone)
            {
                m_Loading.ReportLoadProgress(loading.progress);
                yield return null;
            }

            SceneManager.sceneLoaded -= OnSceneLoaded;

            // Give XR tracking one frame to pose the new camera before the rig is aligned to it.
            yield return null;
            MoveRigToSpawnPoint();

            yield return m_Loading.WaitUntilReady();
            yield return m_Loading.Hide();
            m_Loading = null;
            yield return FadeBackIn();
            Destroy(gameObject);
        }

        // Runs before the new scene renders its first frame: cover the new camera (black, only the loading panel), move the
        // panel onto it and restore stats before any Start().
        // Subscribed only around our single-mode load, so the first callback is the target scene (the name on the door
        // may be a name or a path, so it is not compared).
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            var camera = FindPlayerCamera(scene);
            m_Fader = ScreenFader.GetOrCreate(camera, m_Fade.FadeMaterial);
            if (m_Fader != null)
            {
                m_Fader.Color = m_Fade.Color;
                m_Fader.SetAlpha(1f);
            }
            m_Loading?.Attach(camera);

            RestoreStats(scene);
        }

        IEnumerator FadeBackIn()
        {
            if (m_Fader != null)
                yield return m_Fader.FadeIn(m_Fade.FadeInDuration);
        }

        static PlayerStatsSnapshot? CaptureStats(bool refill)
        {
            var stats = PlayerStats.Instance;
            if (stats == null)
                return null;

            if (refill)
                return new PlayerStatsSnapshot(stats.MaxHealth, stats.MaxMana, stats.MaxHealth, stats.MaxMana);

            return PlayerStatsSnapshot.Capture(stats);
        }

        void RestoreStats(Scene scene)
        {
            if (!m_Stats.HasValue)
            {
                if (m_RestoreFull)
                    FindInScene<PlayerStats>(scene)?.Revive();
                return;
            }

            var stats = FindInScene<PlayerStats>(scene);
            if (stats == null)
                stats = PlayerStats.Instance;

            if (stats == null)
            {
                // A scene without a player (the main menu) is normal: nothing to carry the stats into.
                Debug.Log($"[SceneTransition] Scene '{scene.name}' has no {nameof(PlayerStats)}; stats ({m_Stats.Value}) were not carried over.", this);
                return;
            }

            m_Stats.Value.ApplyTo(stats);
        }

        void MoveRigToSpawnPoint()
        {
            var spawnPoint = SpawnPoint.Find(m_SpawnPointId);
            if (spawnPoint == null)
                return; // No spawn point: the rig stays where the level designer placed it.

            var origin = FindAnyObjectByType<XROrigin>();
            if (origin == null)
            {
                Debug.LogWarning($"[SceneTransition] No {nameof(XROrigin)} in '{m_SceneName}'; cannot move the player to '{spawnPoint.name}'.", this);
                return;
            }

            var spawnTransform = spawnPoint.transform;
            // Not on top of a fence or inside a wall beside the spawn: the nearest open ground at the spawn's height.
            var floor = XROriginPlacement.FindClearFloor(spawnTransform.position, spawnTransform.forward, origin.transform);
            XROriginPlacement.MoveTo(origin, floor, spawnTransform.forward);
        }

        /// <summary>Camera of the XR rig in <paramref name="scene"/> (any loaded rig when the scene is invalid), else the main camera.</summary>
        static Camera FindPlayerCamera(Scene? scene)
        {
            var origin = scene.HasValue ? FindInScene<XROrigin>(scene.Value) : null;
            if (origin == null)
                origin = FindAnyObjectByType<XROrigin>();

            if (origin != null && origin.Camera != null)
                return origin.Camera;

            return Camera.main;
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;

            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
