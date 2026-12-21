using UnityEngine;

namespace LightSouls.Settings
{
    /// <summary>Menu – <see cref="ISettingsStore"/> on Unity's <see cref="PlayerPrefs"/>: the settings survive a restart of the game.</summary>
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);

        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);

        public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);

        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);

        public void Save() => PlayerPrefs.Save();
    }
}
