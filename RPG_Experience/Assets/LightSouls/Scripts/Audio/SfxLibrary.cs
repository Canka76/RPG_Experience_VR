using System;
using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Audio
{
    /// <summary>
    /// The game's sound effects by <see cref="SfxCue"/>. Loaded from Resources by <see cref="SfxPlayer"/>, so any scene
    /// can play them. Rebuilt from Assets/LightSouls/Audio/Sfx/&lt;Cue&gt;/ by LightSouls/Audio/Rebuild Sfx Library.
    /// </summary>
    [CreateAssetMenu(menuName = "LightSouls/Audio/Sfx Library", fileName = "SfxLibrary")]
    public sealed class SfxLibrary : ScriptableObject
    {
        public const string ResourcePath = "SfxLibrary";

        [SerializeField] SfxCueSettings[] m_Cues = Array.Empty<SfxCueSettings>();

        public IReadOnlyList<SfxCueSettings> Cues => m_Cues;

        public bool TryGet(SfxCue cue, out SfxCueSettings settings)
        {
            if (m_Cues != null)
            {
                foreach (var entry in m_Cues)
                {
                    if (entry != null && entry.Cue == cue && entry.ClipCount > 0)
                    {
                        settings = entry;
                        return true;
                    }
                }
            }

            settings = null;
            return false;
        }

        /// <summary>Replaces every cue (tests and the editor builder).</summary>
        public void SetCues(SfxCueSettings[] cues) => m_Cues = cues ?? Array.Empty<SfxCueSettings>();
    }
}
