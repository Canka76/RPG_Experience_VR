using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 / K5.4 – Single place that knows where the CC0 third-party art lives (see Assets/ThirdParty/*/LICENSE.md)
    /// and which generated URP materials the builders use. Every loader returns null when the asset is missing, so the
    /// builders can fall back to their placeholders.
    /// </summary>
    public static class ThirdPartyArt
    {
        const string k_PolyHaven = "Assets/ThirdParty/PolyHaven";
        const string k_AmbientCG = "Assets/ThirdParty/AmbientCG";

        public const string CastleDoorModelPath = k_PolyHaven + "/LargeCastleDoor/large_castle_door_2k.fbx";
        public const string ChemistrySetModelPath = k_PolyHaven + "/ChemistrySet/chemistry_set_2k.fbx";

        // G3 – Sky HDRIs (2D equirectangular latlong).
        public const string VillageHdriPath = k_PolyHaven + "/HDRI/kloofendal_48d_partly_cloudy_puresky_4k.hdr";
        public const string HubHdriPath = k_PolyHaven + "/HDRI/rustig_koppie_puresky_4k.hdr";
        public const string ForestHdriPath = k_PolyHaven + "/HDRI/kloofendal_misty_morning_puresky_4k.hdr";
        public const string WolfArenaHdriPath = k_PolyHaven + "/HDRI/table_mountain_2_puresky_4k.hdr";

        // G3 – Ground and architectural PBR material sets.
        public static readonly string ForestGroundMaterialPath = PolyHavenMaterial("ForestGround04", "forest_ground_04");
        public static readonly string BrownMudLeavesMaterialPath = PolyHavenMaterial("BrownMudLeaves01", "brown_mud_leaves_01");
        public static readonly string SparseGrassMaterialPath = PolyHavenMaterial("SparseGrass", "sparse_grass");
        public static readonly string MossyRockMaterialPath = PolyHavenMaterial("MossyRock", "mossy_rock");
        public static readonly string SandstoneCracksMaterialPath = PolyHavenMaterial("SandstoneCracks", "sandstone_cracks");
        public static readonly string CobblestoneFloorMaterialPath = PolyHavenMaterial("CobblestoneFloor04", "cobblestone_floor_04");
        public static readonly string CastleWallSlatesMaterialPath = PolyHavenMaterial("CastleWallSlates", "castle_wall_slates");

        public static readonly string CastleDoorMaterialPath =
            PbrMaterialPaths.MaterialPath(k_PolyHaven + "/LargeCastleDoor", "large_castle_door", transparent: false);

        public static readonly string ChemistrySetMaterialPath =
            PbrMaterialPaths.MaterialPath(k_PolyHaven + "/ChemistrySet", "chemistry_set", transparent: false);

        public static readonly string ChemistrySetGlassMaterialPath =
            PbrMaterialPaths.MaterialPath(k_PolyHaven + "/ChemistrySet", "chemistry_set", transparent: true);

        /// <summary>Old paper, for the quest scroll sheet.</summary>
        public static readonly string ParchmentMaterialPath = AmbientCGMaterial("Paper006");

        /// <summary>Dark aged wood, for the scroll handles.</summary>
        public static readonly string DarkWoodMaterialPath = AmbientCGMaterial("Wood035");

        /// <summary>Grey medieval stone wall, for the placeholder door frame and the dungeon.</summary>
        public static readonly string CastleStoneMaterialPath = AmbientCGMaterial("Bricks089");

        /// <summary>Weathered dark planks, for the placeholder door panel and wooden floors.</summary>
        public static readonly string DarkPlanksMaterialPath = AmbientCGMaterial("Planks023A");

        public static GameObject LoadModel(string assetPath) => AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);

        public static Material LoadMaterial(string assetPath) => AssetDatabase.LoadAssetAtPath<Material>(assetPath);

        /// <summary>
        /// The generated material at <paramref name="assetPath"/> if it exists, otherwise the placeholder material
        /// <paramref name="placeholderName"/> (created with <paramref name="placeholderColor"/> if needed).
        /// </summary>
        public static Material MaterialOrPlaceholder(string assetPath, string placeholderName, Color placeholderColor)
        {
            var material = LoadMaterial(assetPath);
            return material != null ? material : EditorAssetUtility.GetOrCreateMaterial(placeholderName, placeholderColor);
        }

        static string AmbientCGMaterial(string assetId) =>
            PbrMaterialPaths.MaterialPath($"{k_AmbientCG}/{assetId}", assetId, transparent: false);

        static string PolyHavenMaterial(string folder, string setName) =>
            PbrMaterialPaths.MaterialPath($"{k_PolyHaven}/{folder}", setName, transparent: false);
    }
}
