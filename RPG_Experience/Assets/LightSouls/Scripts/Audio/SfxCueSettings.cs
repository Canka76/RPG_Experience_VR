using System;
using UnityEngine;

namespace LightSouls.Audio
{
    /// <summary>One cue in the <see cref="SfxLibrary"/>: its clip variants, loudness, random jitter and 3D falloff.</summary>
    [Serializable]
    public sealed class SfxCueSettings
    {
        [SerializeField] SfxCue m_Cue;
        [SerializeField, Tooltip("Variants; a different one than last time is picked when there are several.")]
        AudioClip[] m_Clips = Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1f)] float m_Volume = 1f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Random volume change, as a fraction of the volume (both ways).")]
        float m_VolumeJitter = 0.1f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Random pitch change around 1 (both ways).")]
        float m_PitchJitter = 0.05f;
        [SerializeField, Tooltip("Off: plays flat in the player's head (e.g. the player being hurt).")]
        bool m_Spatial = true;
        [SerializeField, Min(0.01f)] float m_MinDistance = 1f;
        [SerializeField, Min(0.1f)] float m_MaxDistance = 25f;
        [SerializeField, Min(0f), Tooltip("Seconds before the cue may play again; keeps rapid hits from stacking.")]
        float m_MinInterval;

        public SfxCueSettings() { }

        public SfxCueSettings(SfxCue cue, AudioClip[] clips, float volume = 1f, float volumeJitter = 0.1f,
            float pitchJitter = 0.05f, bool spatial = true, float minInterval = 0f, float minDistance = 1f,
            float maxDistance = 25f)
        {
            m_Cue = cue;
            m_Clips = clips ?? Array.Empty<AudioClip>();
            m_Volume = Mathf.Clamp01(volume);
            m_VolumeJitter = Mathf.Clamp(volumeJitter, 0f, 0.5f);
            m_PitchJitter = Mathf.Clamp(pitchJitter, 0f, 0.5f);
            m_Spatial = spatial;
            m_MinInterval = Mathf.Max(0f, minInterval);
            m_MinDistance = Mathf.Max(0.01f, minDistance);
            m_MaxDistance = Mathf.Max(m_MinDistance, maxDistance);
        }

        public SfxCue Cue => m_Cue;
        public AudioClip[] Clips => m_Clips;
        public bool Spatial => m_Spatial;
        public float MinDistance => m_MinDistance;
        public float MaxDistance => Mathf.Max(m_MinDistance, m_MaxDistance);
        public float MinInterval => m_MinInterval;
        public int ClipCount => m_Clips == null ? 0 : m_Clips.Length;

        /// <summary>The volume for one play; <paramref name="random01"/> in [0, 1] (0.5 = no jitter).</summary>
        public float SampleVolume(float random01) =>
            Mathf.Clamp01(m_Volume * (1f + m_VolumeJitter * Signed(random01)));

        /// <summary>The pitch for one play; <paramref name="random01"/> in [0, 1] (0.5 = pitch 1).</summary>
        public float SamplePitch(float random01) => 1f + m_PitchJitter * Signed(random01);

        /// <summary>Same settings with other clips (the editor builder refreshes clips, keeping the tuning).</summary>
        public SfxCueSettings WithClips(AudioClip[] clips) =>
            new SfxCueSettings(m_Cue, clips, m_Volume, m_VolumeJitter, m_PitchJitter, m_Spatial, m_MinInterval, m_MinDistance, m_MaxDistance);

        static float Signed(float random01) => Mathf.Clamp01(random01) * 2f - 1f;
    }
}
