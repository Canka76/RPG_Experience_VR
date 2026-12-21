using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Audio
{
    /// <summary>
    /// The one place gameplay sounds are played: a small pool of one-shot AudioSources that survives scene loads.
    /// Created on the first <see cref="Play"/> with the <see cref="SfxLibrary"/> from Resources; does nothing (one
    /// warning) when the library is missing. Volume follows <see cref="AudioListener.volume"/> like every other source.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SfxPlayer : MonoBehaviour
    {
        const int k_PoolSize = 12;

        static SfxPlayer s_Instance;
        static bool s_MissingLibraryReported;

        [SerializeField] SfxLibrary m_Library;
        [SerializeField, Min(1)] int m_PoolSize = k_PoolSize;

        readonly Dictionary<SfxCue, int> m_LastVariant = new Dictionary<SfxCue, int>();
        readonly Dictionary<SfxCue, float> m_LastPlayTime = new Dictionary<SfxCue, float>();
        AudioSource[] m_Sources;
        float[] m_StartTimes;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            s_MissingLibraryReported = false;
        }

        /// <summary>
        /// Plays <paramref name="cue"/> at <paramref name="position"/> (ignored by non-spatial cues).
        /// <paramref name="volumeScale"/> scales the cue's own volume, e.g. by swing speed.
        /// </summary>
        public static void Play(SfxCue cue, Vector3 position, float volumeScale = 1f)
        {
            if (cue == SfxCue.None || !Application.isPlaying)
                return;

            var player = Resolve();
            if (player != null)
                player.PlayCue(cue, position, volumeScale);
        }

        static SfxPlayer Resolve()
        {
            if (s_Instance != null)
                return s_Instance;

            var library = Resources.Load<SfxLibrary>(SfxLibrary.ResourcePath);
            if (library == null)
            {
                if (!s_MissingLibraryReported)
                    Debug.LogWarning($"[Sfx] No SfxLibrary at Resources/{SfxLibrary.ResourcePath}: sound effects are off.");
                s_MissingLibraryReported = true;
                return null;
            }

            var host = new GameObject("SFX Player");
            DontDestroyOnLoad(host);
            s_Instance = host.AddComponent<SfxPlayer>();
            s_Instance.m_Library = library;
            return s_Instance;
        }

        void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            BuildPool();
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        void BuildPool()
        {
            m_Sources = new AudioSource[m_PoolSize];
            m_StartTimes = new float[m_PoolSize];
            for (int i = 0; i < m_PoolSize; i++)
            {
                var voice = new GameObject($"Voice {i + 1}");
                voice.transform.SetParent(transform, false);
                var source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.dopplerLevel = 0f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                m_Sources[i] = source;
            }
        }

        void PlayCue(SfxCue cue, Vector3 position, float volumeScale)
        {
            if (m_Library == null || !m_Library.TryGet(cue, out var settings))
                return;

            float now = Time.unscaledTime;
            if (settings.MinInterval > 0f && m_LastPlayTime.TryGetValue(cue, out float last) && now - last < settings.MinInterval)
                return;

            int previous = m_LastVariant.TryGetValue(cue, out int index) ? index : -1;
            int variant = SfxVariantPicker.Pick(settings.ClipCount, previous, Random.value);
            var clip = variant >= 0 ? settings.Clips[variant] : null;
            if (clip == null)
                return;

            m_LastVariant[cue] = variant;
            m_LastPlayTime[cue] = now;

            int voice = FreeVoice();
            var source = m_Sources[voice];
            source.transform.position = position;
            source.clip = clip;
            source.volume = settings.SampleVolume(Random.value) * Mathf.Clamp01(volumeScale);
            source.pitch = settings.SamplePitch(Random.value);
            source.spatialBlend = settings.Spatial ? 1f : 0f;
            source.minDistance = settings.MinDistance;
            source.maxDistance = settings.MaxDistance;
            source.Play();
            m_StartTimes[voice] = now;
        }

        /// <summary>An idle voice, or the one that started longest ago.</summary>
        int FreeVoice()
        {
            int oldest = 0;
            for (int i = 0; i < m_Sources.Length; i++)
            {
                if (!m_Sources[i].isPlaying)
                    return i;
                if (m_StartTimes[i] < m_StartTimes[oldest])
                    oldest = i;
            }
            return oldest;
        }
    }
}
