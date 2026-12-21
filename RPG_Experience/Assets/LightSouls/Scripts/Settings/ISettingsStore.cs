namespace LightSouls.Settings
{
    /// <summary>Key-value storage the settings are kept in (PlayerPrefs in the game, memory in tests).</summary>
    public interface ISettingsStore
    {
        float GetFloat(string key, float fallback);

        int GetInt(string key, int fallback);

        void SetFloat(string key, float value);

        void SetInt(string key, int value);

        /// <summary>Writes pending changes to disk (a no-op for stores that need none).</summary>
        void Save();
    }
}
