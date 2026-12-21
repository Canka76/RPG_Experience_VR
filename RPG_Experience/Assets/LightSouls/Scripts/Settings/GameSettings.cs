using System;
using LightSouls.Locomotion;

namespace LightSouls.Settings
{
    /// <summary>
    /// Menu – The player's audio and comfort choices (Ayarlar): master volume, turn style and stance.
    /// Immutable plain value: out-of-range values are corrected on construction, so a broken save can never break a scene.
    /// </summary>
    public readonly struct GameSettings : IEquatable<GameSettings>
    {
        public const float DefaultMasterVolume = 1f;

        public GameSettings(float masterVolume, TurnStyle turn, PlayStance stance)
        {
            MasterVolume = float.IsNaN(masterVolume) ? DefaultMasterVolume : Math.Clamp(masterVolume, 0f, 1f);
            Turn = Enum.IsDefined(typeof(TurnStyle), turn) ? turn : TurnStyle.Snap;
            Stance = Enum.IsDefined(typeof(PlayStance), stance) ? stance : PlayStance.Standing;
        }

        /// <summary>Full volume, snap turn, standing.</summary>
        public static GameSettings Default => new GameSettings(DefaultMasterVolume, TurnStyle.Snap, PlayStance.Standing);

        /// <summary>0 = silent, 1 = full volume.</summary>
        public float MasterVolume { get; }

        public TurnStyle Turn { get; }

        public PlayStance Stance { get; }

        public GameSettings WithMasterVolume(float masterVolume) => new GameSettings(masterVolume, Turn, Stance);

        public GameSettings WithTurn(TurnStyle turn) => new GameSettings(MasterVolume, turn, Stance);

        public GameSettings WithStance(PlayStance stance) => new GameSettings(MasterVolume, Turn, stance);

        public bool Equals(GameSettings other) =>
            MasterVolume.Equals(other.MasterVolume) && Turn == other.Turn && Stance == other.Stance;

        public override bool Equals(object obj) => obj is GameSettings other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(MasterVolume, (int)Turn, (int)Stance);

        public override string ToString() => $"Volume {MasterVolume:0.##}, {Turn} turn, {Stance}";
    }
}
