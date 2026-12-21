using System;
using System.Collections.Generic;
using System.Linq;
using LightSouls.Audio;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Fills Resources/SfxLibrary.asset from the clip folders: every clip in Assets/LightSouls/Audio/Sfx/&lt;Cue&gt;/ becomes
    /// a variant of that <see cref="SfxCue"/>. Existing tuning (volume, jitter, distances) is kept; new cues get the
    /// defaults below. Re-run after adding or removing clips.
    /// </summary>
    public static class SfxLibraryBuilder
    {
        const string k_Menu = "LightSouls/Audio/Rebuild Sfx Library";
        const string k_LibraryPath = "Assets/LightSouls/Resources/SfxLibrary.asset";

        /// <summary>Starting tuning per cue: loudness, variation, 3D falloff and the shortest repeat.</summary>
        static readonly Dictionary<SfxCue, SfxCueSettings> k_Defaults = new Dictionary<SfxCue, SfxCueSettings>
        {
            { SfxCue.SwordSwing, new SfxCueSettings(SfxCue.SwordSwing, null, 0.75f, 0.1f, 0.08f, true, 0f, 0.5f, 12f) },
            { SfxCue.SwordHit, new SfxCueSettings(SfxCue.SwordHit, null, 1f, 0.1f, 0.08f, true, 0.05f, 1f, 20f) },
            { SfxCue.RuneSuccess, new SfxCueSettings(SfxCue.RuneSuccess, null, 0.7f, 0.05f, 0.04f, true, 0f, 0.5f, 10f) },
            { SfxCue.FireballCast, new SfxCueSettings(SfxCue.FireballCast, null, 0.85f, 0.08f, 0.06f, true, 0f, 1f, 20f) },
            { SfxCue.FireballImpact, new SfxCueSettings(SfxCue.FireballImpact, null, 1f, 0.08f, 0.08f, true, 0f, 2f, 35f) },
            { SfxCue.PlayerHurt, new SfxCueSettings(SfxCue.PlayerHurt, null, 0.8f, 0.1f, 0.06f, false, 0.3f) },
        };

        [MenuItem(k_Menu)]
        public static void Build()
        {
            var library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(k_LibraryPath);
            if (library == null)
            {
                EditorAssetUtility.EnsureFolder("Assets/LightSouls/Resources");
                library = ScriptableObject.CreateInstance<SfxLibrary>();
                AssetDatabase.CreateAsset(library, k_LibraryPath);
            }

            var cues = new List<SfxCueSettings>();
            foreach (SfxCue cue in Enum.GetValues(typeof(SfxCue)))
            {
                if (cue == SfxCue.None)
                    continue;

                var clips = LoadClips(cue);
                if (clips.Length == 0)
                {
                    Debug.LogWarning($"[Sfx] No clips in {SfxImportSettings.SfxFolder}{cue}/: the cue stays silent.");
                    continue;
                }

                var tuning = library.Cues.FirstOrDefault(c => c != null && c.Cue == cue) ?? Default(cue);
                cues.Add(tuning.WithClips(clips));
            }

            library.SetCues(cues.ToArray());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Sfx] {k_LibraryPath}: {cues.Count} cues, {cues.Sum(c => c.ClipCount)} clips.");
        }

        static SfxCueSettings Default(SfxCue cue) =>
            k_Defaults.TryGetValue(cue, out var settings) ? settings : new SfxCueSettings(cue, null);

        static AudioClip[] LoadClips(SfxCue cue)
        {
            string folder = SfxImportSettings.SfxFolder + cue;
            if (!AssetDatabase.IsValidFolder(folder))
                return Array.Empty<AudioClip>();

            return AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                .Where(clip => clip != null)
                .ToArray();
        }
    }
}
