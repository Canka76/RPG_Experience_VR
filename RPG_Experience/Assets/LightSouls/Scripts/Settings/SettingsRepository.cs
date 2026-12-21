using System;
using LightSouls.Locomotion;

namespace LightSouls.Settings
{
    /// <summary>
    /// Menu – Reads and writes <see cref="GameSettings"/> in an <see cref="ISettingsStore"/>. Missing keys give the defaults.
    /// Plain C#, so it is unit-testable with an in-memory store.
    /// </summary>
    public sealed class SettingsRepository
    {
        public const string MasterVolumeKey = "LightSouls.Settings.MasterVolume";
        public const string TurnKey = "LightSouls.Settings.Turn";
        public const string StanceKey = "LightSouls.Settings.Stance";

        readonly ISettingsStore m_Store;

        public SettingsRepository(ISettingsStore store)
        {
            m_Store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public GameSettings Load()
        {
            var defaults = GameSettings.Default;
            return new GameSettings(
                m_Store.GetFloat(MasterVolumeKey, defaults.MasterVolume),
                (TurnStyle)m_Store.GetInt(TurnKey, (int)defaults.Turn),
                (PlayStance)m_Store.GetInt(StanceKey, (int)defaults.Stance));
        }

        public void Save(GameSettings settings)
        {
            m_Store.SetFloat(MasterVolumeKey, settings.MasterVolume);
            m_Store.SetInt(TurnKey, (int)settings.Turn);
            m_Store.SetInt(StanceKey, (int)settings.Stance);
            m_Store.Save();
        }
    }
}
