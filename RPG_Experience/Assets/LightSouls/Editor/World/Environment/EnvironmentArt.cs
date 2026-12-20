using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Graphics overhaul – Catalogue of the art the Hub and Wolf Arena environment builders place: Decrepit Dungeon LITE
    /// modular pieces, Poly Haven props (CC0, see Assets/ThirdParty/PolyHaven/LICENSE.md) and the village pines.
    /// Loaders return null for missing assets, so a builder can skip a piece instead of failing.
    /// </summary>
    public static class EnvironmentArt
    {
        const string k_Dungeon = "Assets/Decrepit Dungeon LITE/Prefabs";
        const string k_PolyHaven = "Assets/ThirdParty/PolyHaven";

        public const string VillageModelPath = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Baslangic_Koyu.fbx";
        public const string DungeonFlameMaterialPath = "Assets/Decrepit Dungeon LITE/Materials/Flame.mat";

        // Decrepit Dungeon LITE modular kit (5.8 m grid).
        public const string WallPath = k_Dungeon + "/Walls/Wall_A.prefab";
        public const string WallAltPath = k_Dungeon + "/Walls/Wall_B.prefab";
        public const string PillarPath = k_Dungeon + "/Pillars/Pillar_A.prefab";
        public const string ArchPath = k_Dungeon + "/Arches/Arch_A.prefab";
        public const string TorchPath = k_Dungeon + "/Props/Torch.prefab";
        public const string CandlesPath = k_Dungeon + "/Props/Candles.prefab";
        public const string BarrelPath = k_Dungeon + "/Props/Barrel.prefab";
        public const string BucketPath = k_Dungeon + "/Props/Bucket.prefab";
        public const string StoolPath = k_Dungeon + "/Props/Stool_A.prefab";
        public static readonly string[] TablePaths = { k_Dungeon + "/Props/Table_A.prefab", k_Dungeon + "/Props/Table_B.prefab" };
        public static readonly string[] CratePaths =
            { k_Dungeon + "/Props/Crate_A.prefab", k_Dungeon + "/Props/Crate_B.prefab", k_Dungeon + "/Props/Crate_C.prefab" };

        // Poly Haven prefabs (built by the CC0 import, materials assigned).
        public static readonly string[] BoulderPaths =
        {
            k_PolyHaven + "/Rock07/Rock07.prefab", k_PolyHaven + "/Rock09/Rock09.prefab",
            k_PolyHaven + "/RockMossSet01/RockMossSet01.prefab", k_PolyHaven + "/RockMossSet02/RockMossSet02.prefab"
        };
        public const string StumpPath = k_PolyHaven + "/TreeStump01/TreeStump01.prefab";
        public const string FernPath = k_PolyHaven + "/Fern02/Fern02.prefab";
        public const string DryBranchesPath = k_PolyHaven + "/DryBranchesMedium01/DryBranchesMedium01.prefab";
        public const string FirePitPath = k_PolyHaven + "/StoneFirePit/StoneFirePit.prefab";
        public const string LanternPath = k_PolyHaven + "/WoodenLantern01/WoodenLantern01.prefab";
        public const string KiteShieldPath = k_PolyHaven + "/KiteShield/KiteShield.prefab";
        public const string AxePath = k_PolyHaven + "/WoodenAxe/WoodenAxe.prefab";
        public const string BarrelsPath = k_PolyHaven + "/WoodenBarrels01/WoodenBarrels01.prefab";
        public const string WoodenBucketPath = k_PolyHaven + "/WoodenBucket01/WoodenBucket01.prefab";

        /// <summary>Older Poly Haven imports without a prefab: a model plus the single URP material to put on it.</summary>
        public readonly struct ModelWithMaterial
        {
            public readonly string ModelPath;
            public readonly string MaterialPath;

            public ModelWithMaterial(string folder, string modelFile, string materialFile)
            {
                ModelPath = $"{k_PolyHaven}/{folder}/{modelFile}";
                MaterialPath = $"{k_PolyHaven}/{folder}/{materialFile}";
            }
        }

        public static readonly ModelWithMaterial Bookshelf =
            new ModelWithMaterial("WoodenBookshelfWorn", "wooden_bookshelf_worn_2k.fbx", "wooden_bookshelf_worn_URP.mat");
        public static readonly ModelWithMaterial Cabinet =
            new ModelWithMaterial("GothicCabinet01", "GothicCabinet_01_2k.fbx", "GothicCabinet_01_URP.mat");
        public static readonly ModelWithMaterial WorkTable =
            new ModelWithMaterial("WoodenTable03", "WoodenTable_03_2k.fbx", "WoodenTable_03_URP.mat");
        public static readonly ModelWithMaterial WineBarrel =
            new ModelWithMaterial("WineBarrel01", "wine_barrel_01_2k.fbx", "wine_barrel_01_URP.mat");
        public static readonly ModelWithMaterial Crate =
            new ModelWithMaterial("WoodenCrate01", "wooden_crate_01_2k.fbx", "wooden_crate_01_URP.mat");
        public static readonly ModelWithMaterial Candlestick =
            new ModelWithMaterial("WoodenCandlestick", "wooden_candlestick_2k.fbx", "wooden_candlestick_URP.mat");
        public static readonly ModelWithMaterial Statue =
            new ModelWithMaterial("GothicStatue", "gothic_statue_2k.fbx", "gothic_statue_URP.mat");

        public static GameObject Load(string assetPath)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null)
                Debug.LogWarning($"[EnvironmentArt] Missing '{assetPath}', skipped.");
            return asset;
        }

        public static List<GameObject> LoadAll(IEnumerable<string> assetPaths)
        {
            var assets = new List<GameObject>();
            foreach (var path in assetPaths)
            {
                var asset = Load(path);
                if (asset != null)
                    assets.Add(asset);
            }

            return assets;
        }

        /// <summary>
        /// Village pine templates: child objects of the village model whose name starts with "Tree" and that render
        /// something. <paramref name="far"/> picks the simplified far-tree variant (its branch material is the
        /// "NoWPO"/"Far" one), otherwise the full near tree. At most <paramref name="maxTemplates"/> distinct meshes.
        /// </summary>
        public static List<GameObject> LoadPineTemplates(bool far, int maxTemplates)
        {
            var templates = new List<GameObject>();
            var village = Load(VillageModelPath);
            if (village == null)
                return templates;

            var seenMeshes = new HashSet<Mesh>();
            foreach (Transform child in village.GetComponentsInChildren<Transform>(true))
            {
                if (templates.Count >= maxTemplates)
                    break;
                // Each village pine is one renderer (bark + branch materials) on an object named "Tree…".
                if (!child.name.StartsWith("Tree"))
                    continue;

                var filter = child.GetComponent<MeshFilter>();
                var renderer = child.GetComponent<MeshRenderer>();
                if (filter == null || renderer == null || filter.sharedMesh == null || IsFarTree(renderer) != far)
                    continue;

                if (seenMeshes.Add(filter.sharedMesh))
                    templates.Add(child.gameObject);
            }

            if (templates.Count == 0)
                Debug.LogWarning($"[EnvironmentArt] No {(far ? "far" : "near")} pine found in the village model.");
            return templates;
        }

        static bool IsFarTree(Renderer renderer)
        {
            foreach (var material in renderer.sharedMaterials)
                if (material != null && (material.name.Contains("NoWPO") || material.name.Contains("Far")))
                    return true;

            return false;
        }
    }
}
