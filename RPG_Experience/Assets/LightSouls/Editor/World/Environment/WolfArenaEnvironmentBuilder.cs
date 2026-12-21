using System.Collections.Generic;
using LightSouls.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Graphics overhaul – Menu "LightSouls/World/Build Wolf Arena Environment": dresses the open WolfArena scene as a
    /// forest clearing. The playable square ("Arena Floor": collider, teleport area and the baked wolf NavMesh) is left
    /// exactly as it is; only its renderer is hidden under a large Ground Blend forest floor. Everything else — a rock
    /// ring at the edge, village pines, distant rock faces, undergrowth, lanterns and a fire pit — is placed OUTSIDE the
    /// square, so wolves and teleporting are unaffected. Deterministic and rebuildable: it replaces its own
    /// "Environment" root and nothing else.
    /// </summary>
    public static class WolfArenaEnvironmentBuilder
    {
        const string k_MenuPath = "LightSouls/World/Build Wolf Arena Environment";
        const string k_SceneName = "WolfArena";
        const string k_FloorName = "Arena Floor";
        const string k_RootName = "Environment";
        const int k_Seed = 20261220;

        // Layout, in metres from the edge of the playable square (half its width) unless noted.
        const float k_GroundSize = 160f;
        const float k_RockRingOffset = 2.4f;
        const int k_RockRingCount = 20;
        const int k_MaxHeavyRockSets = 2;     // the moss rock sets are ~60k tris each
        const float k_CampOffset = 1.0f;
        const float k_CampClearance = 2.4f;
        const float k_ScatterClearance = 1.0f;
        const float k_UndergrowthOuter = 11f;
        const float k_TreeClearance = 3.6f;
        const float k_NearTreeOuter = 18f;
        const int k_NearTreeCount = 30;
        const float k_FarTreeOuter = 32f;     // the arena fog swallows everything beyond ~35 m
        const int k_FarTreeCount = 20;

        static readonly Color k_FireColor = new Color(1f, 0.55f, 0.25f);
        static readonly Color k_LanternColor = new Color(1f, 0.72f, 0.42f);

        [MenuItem(k_MenuPath)]
        static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != k_SceneName)
            {
                EditorUtility.DisplayDialog("Wolf Arena", $"Open the {k_SceneName} scene first.", "OK");
                return;
            }

            var floor = EnvironmentPlacer.FindByName(scene, k_FloorName);
            if (floor == null || !floor.TryGetComponent<Renderer>(out var floorRenderer))
            {
                Debug.LogError($"[WolfArenaEnvironment] '{k_FloorName}' with a renderer not found.");
                return;
            }

            var floorBounds = floorRenderer.bounds;
            var center = new Vector2(floorBounds.center.x, floorBounds.center.z);
            var groundY = floorBounds.max.y;
            var half = Mathf.Max(floorBounds.extents.x, floorBounds.extents.z);

            var root = EnvironmentPlacer.ResetRoot(scene, k_RootName);
            var counts = new Dictionary<string, int>();

            BuildGround(root, center, groundY);
            EnvironmentPlacer.HideRenderer(floorRenderer);

            // Camp props first: the rock ring leaves gaps around them, and nothing else may overlap them.
            var camp = BuildCampLights(root, center, groundY, half, counts);
            var ring = BuildRockRing(root, center, groundY, half, camp, counts);
            var occupied = new List<Vector2>(ring);
            occupied.AddRange(camp);

            BuildUndergrowth(root, center, groundY, half, occupied, counts);
            BuildTrees(root, center, groundY, half, occupied, counts);
            EnsureWind(root);
            RackDressing.Apply(scene);

            EnvironmentPlacer.Save(scene);
            Debug.Log($"[WolfArenaEnvironment] Built: {string.Join(", ", Describe(counts))}.");
        }

        static void BuildGround(Transform root, Vector2 center, float groundY)
        {
            var material = GroundMaterialFactory.GetOrCreate(new GroundMaterialFactory.Recipe(
                "ForestFloor_Blend",
                new GroundMaterialFactory.Layer("Assets/ThirdParty/PolyHaven/ForestGround04", "forest_ground_04", 3.5f),
                new GroundMaterialFactory.Layer("Assets/ThirdParty/PolyHaven/BrownMudLeaves01", "brown_mud_leaves_01", 3f, 0.42f),
                noiseScale: 0.035f, noiseContrast: 5f, macroVariation: 0.55f));

            // A Unity plane is 10 m wide. No collider: walking and teleporting stay on the playable square.
            var ground = EditorAssetUtility.CreatePart("Forest Floor", PrimitiveType.Plane, root,
                new Vector3(center.x, groundY, center.y), Vector3.one * (k_GroundSize / 10f), material, keepCollider: false);
            EnvironmentPlacer.SetStaticRecursive(ground, EnvironmentPlacer.SceneryFlags);
            SetLightmapScale(ground.GetComponent<Renderer>(), 0.3f);
            ground.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // Boulders follow the square's outline (a circle would cut into its corners), never inwards, with gaps at the camp.
        static List<Vector2> BuildRockRing(Transform root, Vector2 center, float groundY, float half, List<Vector2> camp,
            Dictionary<string, int> counts)
        {
            var group = EnvironmentPlacer.Group(root, "Rock Ring");
            var boulders = EnvironmentArt.LoadAll(EnvironmentArt.BoulderPaths);
            var points = ScatterMath.SquarePerimeter(k_Seed + 1, center, half + k_RockRingOffset, k_RockRingCount, 1.2f);
            points.RemoveAll(point => IsNear(point, camp, k_CampClearance));
            if (boulders.Count == 0)
                return points;

            // Mostly the single LOD'ed boulders (first two entries); the heavy moss sets only a couple of times.
            var heavyPlaced = 0;
            for (var i = 0; i < points.Count; i++)
            {
                var useHeavy = boulders.Count > 2 && i % 7 == 3 && heavyPlaced < k_MaxHeavyRockSets;
                var source = useHeavy ? boulders[2 + heavyPlaced++ % (boulders.Count - 2)] : boulders[i % Mathf.Min(2, boulders.Count)];
                var rock = EnvironmentPlacer.Place(source, group, ToWorld(points[i], groundY),
                    ScatterMath.Range(k_Seed + 1, i, 0f, 360f));
                EnvironmentPlacer.ScaleToSize(rock, useHeavy
                    ? ScatterMath.Range(k_Seed + 1, i + 100, 3f, 3.6f)
                    : ScatterMath.Range(k_Seed + 1, i + 100, 1.4f, 2.6f));
                EnvironmentPlacer.RestOnGround(rock, groundY, sink: 0.2f);
                EnvironmentPlacer.SetStaticRecursive(rock, EnvironmentPlacer.SceneryFlags);
            }

            counts["rocks"] = points.Count;
            return points;
        }

        static void BuildUndergrowth(Transform root, Vector2 center, float groundY, float half, List<Vector2> ring,
            Dictionary<string, int> counts)
        {
            var group = EnvironmentPlacer.Group(root, "Undergrowth");
            var inner = half + k_ScatterClearance;
            var outer = half + k_UndergrowthOuter;

            counts["ferns"] = Scatter(group, EnvironmentArt.Load(EnvironmentArt.FernPath), k_Seed + 2, center, groundY,
                inner, outer, 36, 1.4f, ring, 0.9f, 1.5f, EnvironmentPlacer.DynamicLookFlags, sink: 0.02f);
            counts["branches"] = Scatter(group, EnvironmentArt.Load(EnvironmentArt.DryBranchesPath), k_Seed + 3, center,
                groundY, inner, outer, 12, 2f, ring, 1.2f, 2f, EnvironmentPlacer.DynamicLookFlags, sink: 0.02f);
            // Stumps are ~41k-tri scans and the dead trunk ~100k+: a few stumps only, no trunks (Quest budget).
            counts["stumps"] = Scatter(group, EnvironmentArt.Load(EnvironmentArt.StumpPath), k_Seed + 4, center, groundY,
                inner + 1f, outer, 3, 4f, ring, 0.9f, 1.3f, EnvironmentPlacer.SceneryFlags, sink: 0.1f);
        }

        static void BuildTrees(Transform root, Vector2 center, float groundY, float half, List<Vector2> ring,
            Dictionary<string, int> counts)
        {
            var group = EnvironmentPlacer.Group(root, "Pines");
            var near = EnvironmentArt.LoadPineTemplates(far: false, maxTemplates: 6);
            var far = EnvironmentArt.LoadPineTemplates(far: true, maxTemplates: 6);

            var nearPoints = ScatterMath.OutsideSquare(ScatterMath.ScatterInAnnulus(k_Seed + 6, center, half,
                half + k_NearTreeOuter, k_NearTreeCount, 3.4f, ring), center, half + k_TreeClearance);
            counts["near pines"] = PlaceTrees(group, near.Count > 0 ? near : far, nearPoints, groundY, k_Seed + 6);

            var farPoints = ScatterMath.OutsideSquare(ScatterMath.ScatterInAnnulus(k_Seed + 7, center, half + k_NearTreeOuter,
                half + k_FarTreeOuter, k_FarTreeCount, 4.2f, nearPoints), center, half + k_TreeClearance);
            counts["far pines"] = PlaceTrees(group, far.Count > 0 ? far : near, farPoints, groundY, k_Seed + 7);
        }

        static int PlaceTrees(Transform group, List<GameObject> templates, List<Vector2> points, float groundY, int seed)
        {
            if (templates.Count == 0)
                return 0;

            for (var i = 0; i < points.Count; i++)
            {
                var tree = EnvironmentPlacer.Place(templates[i % templates.Count], group, ToWorld(points[i], groundY),
                    ScatterMath.Range(seed, i, 0f, 360f), ScatterMath.Range(seed, i + 500, 0.85f, 1.3f));
                tree.transform.position = ToWorld(points[i], groundY - 0.1f);
                EnvironmentPlacer.SetStaticRecursive(tree, EnvironmentPlacer.DynamicLookFlags);
            }

            return points.Count;
        }

        // A fire pit and three lanterns just outside the square give warm baked pools of light against the cold forest.
        // Returns their XZ positions so the rock ring and the scatter keep clear of them.
        static List<Vector2> BuildCampLights(Transform root, Vector2 center, float groundY, float half,
            Dictionary<string, int> counts)
        {
            var group = EnvironmentPlacer.Group(root, "Camp Lights");
            var spots = new List<Vector2>();

            // Fire on the +X side, next to the equipment rack; lanterns at the middle of the other three edges.
            var firePosition = center + new Vector2(half + k_CampOffset + 0.4f, 1.5f);
            var firePit = EnvironmentPlacer.Place(EnvironmentArt.Load(EnvironmentArt.FirePitPath), group,
                ToWorld(firePosition, groundY), 15f);
            EnvironmentPlacer.ScaleToSize(firePit, 1.4f);
            EnvironmentPlacer.RestOnGround(firePit, groundY, sink: 0.03f);
            EnvironmentPlacer.SetStaticRecursive(firePit, EnvironmentPlacer.SceneryFlags);
            AddBakedLight(group, "Fire Light", ToWorld(firePosition, groundY + 0.6f), k_FireColor, 4f, 10f);
            spots.Add(firePosition);

            var lantern = EnvironmentArt.Load(EnvironmentArt.LanternPath);
            var edge = half + k_CampOffset;
            Vector2[] lanternPoints = { center + new Vector2(0f, edge), center + new Vector2(-edge, 0f), center + new Vector2(0f, -edge) };
            for (var i = 0; i < lanternPoints.Length; i++)
            {
                var instance = EnvironmentPlacer.Place(lantern, group, ToWorld(lanternPoints[i], groundY),
                    ScatterMath.Range(k_Seed + 9, i, 0f, 360f));
                EnvironmentPlacer.ScaleToSize(instance, 0.5f);
                EnvironmentPlacer.RestOnGround(instance, groundY);
                EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.DynamicLookFlags);
                AddBakedLight(group, $"Lantern Light {i + 1}", ToWorld(lanternPoints[i], groundY + 0.45f), k_LanternColor, 2.2f, 7f);
                spots.Add(lanternPoints[i]);
            }

            counts["lights"] = spots.Count;
            return spots;
        }

        static bool IsNear(Vector2 point, List<Vector2> others, float distance)
        {
            foreach (var other in others)
                if ((other - point).sqrMagnitude < distance * distance)
                    return true;

            return false;
        }

        // The wind controller drives the "LightSouls/Foliage" sway of the village pines.
        static void EnsureWind(Transform root)
        {
            if (Object.FindAnyObjectByType<WindController>() != null)
                return;

            var wind = new GameObject("Wind", typeof(WindController));
            wind.transform.SetParent(root, false);
            wind.transform.rotation = Quaternion.Euler(0f, 60f, 0f);
        }

        static int Scatter(Transform group, GameObject source, int seed, Vector2 center, float groundY, float inner,
            float outer, int count, float spacing, List<Vector2> blocked, float minSize, float maxSize,
            StaticEditorFlags flags, float sink)
        {
            if (source == null)
                return 0;

            // The annulus starts at the square's half size; points that fall inside the (larger-cornered) square are dropped.
            var points = ScatterMath.OutsideSquare(
                ScatterMath.ScatterInAnnulus(seed, center, inner, outer, count, spacing, blocked), center, inner);
            for (var i = 0; i < points.Count; i++)
            {
                var instance = EnvironmentPlacer.Place(source, group, ToWorld(points[i], groundY),
                    ScatterMath.Range(seed, i, 0f, 360f));
                EnvironmentPlacer.ScaleToSize(instance, ScatterMath.Range(seed, i + 1000, minSize, maxSize));
                EnvironmentPlacer.RestOnGround(instance, groundY, sink);
                EnvironmentPlacer.SetStaticRecursive(instance, flags);
            }

            return points.Count;
        }

        // Baked point light: free at runtime on Quest, lights the lightmapped ground and rocks plus the light probes.
        static void AddBakedLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        static void SetLightmapScale(Renderer renderer, float scale)
        {
            if (renderer == null)
                return;

            var serialized = new SerializedObject(renderer);
            serialized.FindProperty("m_ScaleInLightmap").floatValue = scale;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static Vector3 ToWorld(Vector2 point, float y) => new Vector3(point.x, y, point.y);

        static IEnumerable<string> Describe(Dictionary<string, int> counts)
        {
            foreach (var pair in counts)
                yield return $"{pair.Value} {pair.Key}";
        }
    }
}
