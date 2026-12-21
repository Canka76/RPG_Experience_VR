using System.Collections.Generic;
using LightSouls.Locomotion;
using LightSouls.Settings;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>Menu – Settings values, their persistence through a store, and the live settings service.</summary>
    public class GameSettingsTests
    {
        sealed class MemoryStore : ISettingsStore
        {
            public readonly Dictionary<string, float> Floats = new Dictionary<string, float>();
            public readonly Dictionary<string, int> Ints = new Dictionary<string, int>();
            public int Saves;

            public float GetFloat(string key, float fallback) => Floats.TryGetValue(key, out var v) ? v : fallback;
            public int GetInt(string key, int fallback) => Ints.TryGetValue(key, out var v) ? v : fallback;
            public void SetFloat(string key, float value) => Floats[key] = value;
            public void SetInt(string key, int value) => Ints[key] = value;
            public void Save() => Saves++;
        }

        [TearDown]
        public void TearDown() => SettingsService.UseStore(new MemoryStore());   // never leave the tests' values behind

        [Test]
        public void Defaults_AreFullVolumeSnapTurnStanding()
        {
            var settings = GameSettings.Default;

            Assert.AreEqual(1f, settings.MasterVolume);
            Assert.AreEqual(TurnStyle.Snap, settings.Turn);
            Assert.AreEqual(PlayStance.Standing, settings.Stance);
        }

        [TestCase(-0.5f, 0f)]
        [TestCase(1.7f, 1f)]
        [TestCase(float.NaN, 1f)]
        [TestCase(0.4f, 0.4f)]
        public void Volume_IsClampedToZeroOne(float stored, float expected)
        {
            Assert.AreEqual(expected, new GameSettings(stored, TurnStyle.Snap, PlayStance.Standing).MasterVolume, 1e-5f);
        }

        [Test]
        public void UnknownEnumValues_FallBackToDefaults()
        {
            var settings = new GameSettings(1f, (TurnStyle)42, (PlayStance)(-3));

            Assert.AreEqual(TurnStyle.Snap, settings.Turn);
            Assert.AreEqual(PlayStance.Standing, settings.Stance);
        }

        [Test]
        public void Repository_EmptyStore_LoadsDefaults()
        {
            Assert.AreEqual(GameSettings.Default, new SettingsRepository(new MemoryStore()).Load());
        }

        [Test]
        public void Repository_SaveThenLoad_RoundTrips()
        {
            var store = new MemoryStore();
            var saved = new GameSettings(0.3f, TurnStyle.Continuous, PlayStance.Seated);

            new SettingsRepository(store).Save(saved);

            Assert.AreEqual(saved, new SettingsRepository(store).Load());
            Assert.AreEqual(1, store.Saves);
        }

        [Test]
        public void Repository_BrokenStoredValues_AreCorrected()
        {
            var store = new MemoryStore();
            store.Floats[SettingsRepository.MasterVolumeKey] = 9f;
            store.Ints[SettingsRepository.TurnKey] = 7;

            var loaded = new SettingsRepository(store).Load();

            Assert.AreEqual(1f, loaded.MasterVolume);
            Assert.AreEqual(TurnStyle.Snap, loaded.Turn);
        }

        [Test]
        public void Service_Apply_SavesAndRaisesChanged()
        {
            var store = new MemoryStore();
            SettingsService.UseStore(store);
            GameSettings? raised = null;
            void OnChanged(GameSettings s) => raised = s;
            SettingsService.Changed += OnChanged;
            try
            {
                SettingsService.Apply(SettingsService.Current.WithTurn(TurnStyle.Continuous));
            }
            finally
            {
                SettingsService.Changed -= OnChanged;
            }

            Assert.AreEqual(TurnStyle.Continuous, SettingsService.Current.Turn);
            Assert.AreEqual(TurnStyle.Continuous, raised?.Turn);
            Assert.AreEqual((int)TurnStyle.Continuous, store.Ints[SettingsRepository.TurnKey]);
        }

        [Test]
        public void Service_ApplySameSettings_DoesNothing()
        {
            var store = new MemoryStore();
            SettingsService.UseStore(store);
            var raised = 0;
            void OnChanged(GameSettings s) => raised++;
            SettingsService.Changed += OnChanged;
            try
            {
                SettingsService.Apply(SettingsService.Current);
            }
            finally
            {
                SettingsService.Changed -= OnChanged;
            }

            Assert.AreEqual(0, raised);
            Assert.AreEqual(0, store.Saves);
        }

        [Test]
        public void Service_UseStore_LoadsWhatWasSaved()
        {
            var store = new MemoryStore();
            new SettingsRepository(store).Save(new GameSettings(0.6f, TurnStyle.Snap, PlayStance.Seated));

            SettingsService.UseStore(store);

            Assert.AreEqual(PlayStance.Seated, SettingsService.Current.Stance);
            Assert.AreEqual(0.6f, SettingsService.Current.MasterVolume, 1e-5f);
        }
    }
}
