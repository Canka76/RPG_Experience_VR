using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – What the loading panel says on the way to one scene: the place's name and a short hint or story line.
    /// Kept in <see cref="LoadingScreenSettings"/>, keyed by scene name.
    /// </summary>
    [Serializable]
    public sealed class LoadingHint
    {
        [SerializeField, Tooltip("Scene name as in the build list (a path such as 'Assets/Scenes/Hub.unity' works too).")]
        string m_Scene;

        [SerializeField, Tooltip("Name of the place, shown under 'Yükleniyor'. Empty = no place line.")]
        string m_Place;

        [SerializeField, TextArea(2, 4), Tooltip("Short hint or story line shown under the progress bar.")]
        string m_Line;

        public LoadingHint()
        {
        }

        public LoadingHint(string scene, string place, string line)
        {
            m_Scene = scene;
            m_Place = place;
            m_Line = line;
        }

        public string Scene => m_Scene ?? string.Empty;

        public string Place => m_Place ?? string.Empty;

        public string Line => m_Line ?? string.Empty;

        /// <summary>
        /// The hint for <paramref name="sceneNameOrPath"/> (matched on the file name, ignoring case), else
        /// <paramref name="fallback"/>. Never null: an empty hint when neither exists.
        /// </summary>
        public static LoadingHint Find(IReadOnlyList<LoadingHint> hints, LoadingHint fallback, string sceneNameOrPath)
        {
            var key = Normalize(sceneNameOrPath);
            if (hints != null && key.Length > 0)
            {
                foreach (var hint in hints)
                    if (hint != null && string.Equals(Normalize(hint.Scene), key, StringComparison.OrdinalIgnoreCase))
                        return hint;
            }
            return fallback ?? new LoadingHint(string.Empty, string.Empty, string.Empty);
        }

        /// <summary>"Assets/Scenes/Dungeon.unity" → "Dungeon"; trims whitespace; null → "".</summary>
        public static string Normalize(string sceneNameOrPath)
        {
            if (string.IsNullOrWhiteSpace(sceneNameOrPath))
                return string.Empty;
            var trimmed = sceneNameOrPath.Trim().Replace('\\', '/');
            var slash = trimmed.LastIndexOf('/');
            if (slash >= 0)
                trimmed = trimmed.Substring(slash + 1);
            return trimmed.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(trimmed)
                : trimmed;
        }
    }
}
