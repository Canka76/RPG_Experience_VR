using System;
using UnityEngine;

namespace LightSouls.Settings
{
    /// <summary>
    /// Menu – The one place the game's settings live while it runs. Loaded from PlayerPrefs the first time they are read;
    /// <see cref="Apply"/> saves a change at once and raises <see cref="Changed"/>, so the open scene follows the menu live.
    /// <see cref="SettingsApplier"/> puts them into effect in every scene.
    /// </summary>
    public static class SettingsService
    {
        static SettingsRepository s_Repository;
        static GameSettings s_Current = GameSettings.Default;

        /// <summary>Raised after <see cref="Apply"/> changed the settings.</summary>
        public static event Action<GameSettings> Changed;

        public static GameSettings Current
        {
            get
            {
                EnsureLoaded();
                return s_Current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Repository = null;
            s_Current = GameSettings.Default;
            Changed = null;
        }

        /// <summary>Keeps the settings in <paramref name="store"/> from now on and loads them from it (tests use an in-memory store).</summary>
        public static void UseStore(ISettingsStore store)
        {
            s_Repository = new SettingsRepository(store);
            s_Current = s_Repository.Load();
        }

        /// <summary>Makes <paramref name="settings"/> current, saves them and tells the scene. Does nothing when nothing changed.</summary>
        public static void Apply(GameSettings settings)
        {
            EnsureLoaded();
            if (settings.Equals(s_Current))
                return;
            s_Current = settings;
            s_Repository.Save(settings);
            Changed?.Invoke(settings);
        }

        static void EnsureLoaded()
        {
            if (s_Repository == null)
                UseStore(new PlayerPrefsSettingsStore());
        }
    }
}
