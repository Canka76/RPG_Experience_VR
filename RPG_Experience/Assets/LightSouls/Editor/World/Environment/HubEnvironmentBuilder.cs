using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Graphics overhaul – Menu "LightSouls/World/Build Hub Courtyard": turns the open Hub scene into an open-air stone
    /// workshop courtyard built from the Decrepit Dungeon LITE modular kit (walls, pillars, torches) and Poly Haven props.
    /// The courtyard is laid out on the kit's own grid, measured from the wall prefab, and centred on the existing
    /// gameplay area: the NPC, rack, quest scroll, door and XR rig keep their places. The existing "Workshop Floor"
    /// (teleport area) is only resized to fill the courtyard and given a cobblestone Ground Blend material.
    /// Rebuildable: replaces its own "Environment" root and nothing else.
    /// </summary>
    public static class HubEnvironmentBuilder
    {
        const string k_MenuPath = "LightSouls/World/Build Hub Courtyard";
        const string k_SceneName = "Hub";
        const string k_FloorName = "Workshop Floor";
        const string k_RootName = "Environment";
        const int k_TilesPerSide = 3;
        const float k_CourtyardCenterZ = 1.5f;     // centres the courtyard on the NPC / rack / door group
        const float k_PlaneSize = 10f;             // a Unity plane is 10 m wide

        // Orientation fix-ups for the kit, set after a visual check (0 or 180).
        const float k_WallYawOffset = 0f;
        const float k_TorchYawOffset = 0f;
        const float k_TorchHeight = 2.4f;
        const float k_StatueHeight = 1.9f;

        static readonly Color k_FireColor = new Color(1f, 0.52f, 0.22f);
        static readonly Color k_TorchColor = new Color(1f, 0.62f, 0.3f);

        /// <summary>One courtyard side: outward normal and the edge direction (normal turned 90° counter-clockwise).</summary>
        readonly struct Side
        {
            public readonly string Name;
            public readonly Vector3 Normal;
            public readonly Vector3 Tangent;

            public Side(string name, Vector3 normal)
            {
                Name = name;
                Normal = normal;
                Tangent = new Vector3(-normal.z, 0f, normal.x);
            }
        }

        static readonly Side s_North = new Side("North", Vector3.forward);
        static readonly Side s_West = new Side("West", Vector3.left);
        static readonly Side s_South = new Side("South", Vector3.back);
        static readonly Side s_East = new Side("East", Vector3.right);
        static readonly Side[] s_Sides = { s_North, s_West, s_South, s_East };

        /// <summary>Size of the wall module, measured from the prefab.</summary>
        readonly struct WallModule
        {
            public readonly float Length;
            public readonly float Thickness;
            public readonly bool LongAxisIsX;

            public WallModule(float length, float thickness, bool longAxisIsX)
            {
                Length = length;
                Thickness = thickness;
                LongAxisIsX = longAxisIsX;
            }
        }

        [MenuItem(k_MenuPath)]
        static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != k_SceneName)
            {
                EditorUtility.DisplayDialog("Hub Courtyard", $"Open the {k_SceneName} scene first.", "OK");
                return;
            }

            var floor = EnvironmentPlacer.FindByName(scene, k_FloorName);
            var wall = EnvironmentArt.Load(EnvironmentArt.WallPath);
            if (floor == null || wall == null)
            {
                Debug.LogError($"[HubCourtyard] Needs '{k_FloorName}' in the scene and the wall prefab.");
                return;
            }

            var groundY = floor.transform.position.y;
            var center = new Vector3(0f, groundY, k_CourtyardCenterZ);
            var root = EnvironmentPlacer.ResetRoot(scene, k_RootName);
            var module = MeasureWall(wall, root);
            var half = module.Length * k_TilesPerSide * 0.5f;

            FitFloor(floor, center, half);
            BuildWalls(root, wall, module, center, half);
            BuildPillars(root, module, center, half);
            BuildTorches(root, module, center, half);
            var props = BuildProps(root, center, half);
            BuildForge(root, center, half);
            RackDressing.Apply(scene);
            Debug.Log(HubRoofBuilder.Build(scene));   // the workshop is a room in Usta's house, not an open yard

            EnvironmentPlacer.Save(scene);
            Debug.Log($"[HubCourtyard] Built a {half * 2f:0.0} m courtyard: {k_TilesPerSide * 4} wall modules, {props} props.");
        }

        // Places one wall temporarily to read its real size; the longer horizontal side runs along the courtyard edge.
        static WallModule MeasureWall(GameObject wall, Transform root)
        {
            var probe = EnvironmentPlacer.Place(wall, root, Vector3.zero, 0f);
            EnvironmentPlacer.TryGetWorldBounds(probe, out var bounds);
            Object.DestroyImmediate(probe);

            var longAxisIsX = bounds.size.x >= bounds.size.z;
            return new WallModule(Mathf.Max(bounds.size.x, bounds.size.z), Mathf.Min(bounds.size.x, bounds.size.z), longAxisIsX);
        }

        static void FitFloor(GameObject floor, Vector3 center, float half)
        {
            var material = GroundMaterialFactory.GetOrCreate(new GroundMaterialFactory.Recipe(
                "CourtyardCobble_Blend",
                new GroundMaterialFactory.Layer("Assets/ThirdParty/PolyHaven/CobblestoneFloor04", "cobblestone_floor_04", 2.5f),
                new GroundMaterialFactory.Layer("Assets/ThirdParty/PolyHaven/BrownMudLeaves01", "brown_mud_leaves_01", 3f, 0.3f),
                noiseScale: 0.06f, noiseContrast: 6f, macroVariation: 0.45f));

            Undo.RecordObject(floor.transform, "Fit courtyard floor");
            floor.transform.position = center;
            floor.transform.localScale = new Vector3(half * 2f / k_PlaneSize, 1f, half * 2f / k_PlaneSize);
            EnvironmentPlacer.SetMaterial(floor.GetComponent<Renderer>(), material);
        }

        static void BuildWalls(Transform root, GameObject wall, WallModule module, Vector3 center, float half)
        {
            var group = EnvironmentPlacer.Group(root, "Walls");
            foreach (var side in s_Sides)
            {
                for (var i = 0; i < k_TilesPerSide; i++)
                {
                    var along = (i - (k_TilesPerSide - 1) * 0.5f) * module.Length;
                    // The wall stands just outside the courtyard edge line, so the floor area stays fully usable.
                    var target = EdgePoint(center, half, side, along) + side.Normal * (module.Thickness * 0.5f);
                    var instance = EnvironmentPlacer.Place(wall, group, target, WallYaw(side, module) + k_WallYawOffset);
                    instance.name = $"Wall {side.Name} {i + 1}";
                    CenterOn(instance, target);
                    EnvironmentPlacer.RestOnGround(instance, center.y);
                    EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.SceneryFlags);
                }
            }
        }

        // Pillars cover the seams between wall modules and the four corners.
        static void BuildPillars(Transform root, WallModule module, Vector3 center, float half)
        {
            var pillar = EnvironmentArt.Load(EnvironmentArt.PillarPath);
            if (pillar == null)
                return;

            var group = EnvironmentPlacer.Group(root, "Pillars");
            var placed = new List<Vector3>();
            foreach (var side in s_Sides)
            {
                for (var i = 0; i <= k_TilesPerSide; i++)
                {
                    var along = (i - k_TilesPerSide * 0.5f) * module.Length;
                    var target = EdgePoint(center, half, side, along) + side.Normal * (module.Thickness * 0.5f);
                    if (placed.Exists(p => (p - target).sqrMagnitude < 0.25f))
                        continue;

                    placed.Add(target);
                    var instance = EnvironmentPlacer.Place(pillar, group, target, 0f);
                    CenterOn(instance, target);
                    EnvironmentPlacer.RestOnGround(instance, center.y);
                    EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.SceneryFlags);
                }
            }
        }

        // One torch in the middle of every wall module, facing into the courtyard; their lights are baked for Quest.
        static void BuildTorches(Transform root, WallModule module, Vector3 center, float half)
        {
            var torch = EnvironmentArt.Load(EnvironmentArt.TorchPath);
            if (torch == null)
                return;

            ConvertFlameMaterial();
            var group = EnvironmentPlacer.Group(root, "Torches");
            foreach (var side in s_Sides)
            {
                for (var i = 0; i < k_TilesPerSide; i++)
                {
                    var along = (i - (k_TilesPerSide - 1) * 0.5f) * module.Length;
                    var edge = EdgePoint(center, half, side, along);
                    var yaw = ScatterMath.YawTowards(new Vector2(edge.x, edge.z), new Vector2(center.x, center.z)) + k_TorchYawOffset;
                    var instance = EnvironmentPlacer.Place(torch, group, edge + Vector3.up * k_TorchHeight, yaw);
                    EnvironmentPlacer.PushAgainst(instance, edge, -side.Normal, gap: 0f);
                    EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.DynamicLookFlags);
                    BakeLights(instance, k_TorchColor, intensity: 2.6f, range: 6.5f);
                }
            }
        }

        /// <summary>Furniture against the walls, kept out of the central gameplay area. Returns how many were placed.</summary>
        static int BuildProps(Transform root, Vector3 center, float half)
        {
            var group = EnvironmentPlacer.Group(root, "Props");
            var count = 0;

            // North wall, behind the NPC: a statue as focal point between a bookshelf and a cabinet.
            // The statue scan is a ~0.4 m ornament; scaled to life size it becomes the courtyard's focal point.
            var statue = PlaceModelInstance(group, EnvironmentArt.Statue, center, half, s_North, 0f);
            if (statue != null)
            {
                EnvironmentPlacer.ScaleToSize(statue, k_StatueHeight);
                AgainstWall(statue, center, half, s_North, 0f, 0.9f);
                count++;
            }
            count += PlaceModel(group, EnvironmentArt.Bookshelf, center, half, s_North, 4f) ? 1 : 0;
            count += PlaceModel(group, EnvironmentArt.Cabinet, center, half, s_North, -4f) ? 1 : 0;

            // East wall: a work table with candles, shield and axe leaning on the wall, a wine barrel.
            var workTable = PlaceModelInstance(group, EnvironmentArt.WorkTable, center, half, s_East, 0f);
            count += workTable != null ? 1 : 0;
            count += PutOnTop(group, EnvironmentArt.Load(EnvironmentArt.CandlesPath), workTable) ? 1 : 0;
            count += PlacePrefab(group, EnvironmentArt.KiteShieldPath, center, half, s_East, -3.4f) ? 1 : 0;
            count += PlacePrefab(group, EnvironmentArt.AxePath, center, half, s_East, -2.4f) ? 1 : 0;
            count += PlaceModel(group, EnvironmentArt.WineBarrel, center, half, s_East, 4.2f) ? 1 : 0;

            // West wall (door side): barrels, crates and a bucket.
            count += PlacePrefab(group, EnvironmentArt.BarrelsPath, center, half, s_West, 4f) ? 1 : 0;
            count += PlaceModel(group, EnvironmentArt.Crate, center, half, s_West, -3.2f) ? 1 : 0;
            count += PlacePrefab(group, EnvironmentArt.CratePaths[0], center, half, s_West, -5.2f) ? 1 : 0;
            count += PlacePrefab(group, EnvironmentArt.WoodenBucketPath, center, half, s_West, 2.2f) ? 1 : 0;

            // South wall, behind the player's start: two tables with candles and stools.
            for (var i = 0; i < EnvironmentArt.TablePaths.Length; i++)
            {
                var along = i == 0 ? -3f : 3f;
                var table = PlacePrefabInstance(group, EnvironmentArt.TablePaths[i], center, half, s_South, along);
                count += table != null ? 1 : 0;
                count += PutOnTop(group, EnvironmentArt.Load(EnvironmentArt.CandlesPath), table) ? 1 : 0;
                count += PlacePrefab(group, EnvironmentArt.StoolPath, center, half, s_South, along + 1.4f, distance: 1.6f) ? 1 : 0;
            }

            count += PlacePrefab(group, EnvironmentArt.BarrelPath, center, half, s_South, -6.6f) ? 1 : 0;
            return count;
        }

        // A smithing fire in the south-east corner: warm key light for the courtyard.
        static void BuildForge(Transform root, Vector3 center, float half)
        {
            var group = EnvironmentPlacer.Group(root, "Forge");
            var position = center + new Vector3(half - 2.4f, 0f, -(half - 2.4f));
            var firePit = EnvironmentPlacer.Place(EnvironmentArt.Load(EnvironmentArt.FirePitPath), group, position, 30f, 1.3f);
            EnvironmentPlacer.RestOnGround(firePit, center.y, sink: 0.03f);
            EnvironmentPlacer.SetStaticRecursive(firePit, EnvironmentPlacer.SceneryFlags);

            var light = new GameObject("Forge Light", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(group, false);
            light.transform.position = position + Vector3.up * 0.7f;
            light.type = LightType.Point;
            ConfigureBakedLight(light, k_FireColor, 3.5f, 10f);
        }

        static bool PlacePrefab(Transform group, string path, Vector3 center, float half, Side side, float along,
            float distance = 0.9f) =>
            PlacePrefabInstance(group, path, center, half, side, along, distance) != null;

        static GameObject PlacePrefabInstance(Transform group, string path, Vector3 center, float half, Side side,
            float along, float distance = 0.9f)
        {
            var source = EnvironmentArt.Load(path);
            return source == null ? null : AgainstWall(EnvironmentPlacer.Place(source, group, Vector3.zero, 0f), center, half, side, along, distance);
        }

        static bool PlaceModel(Transform group, EnvironmentArt.ModelWithMaterial model, Vector3 center, float half,
            Side side, float along) =>
            PlaceModelInstance(group, model, center, half, side, along) != null;

        static GameObject PlaceModelInstance(Transform group, EnvironmentArt.ModelWithMaterial model, Vector3 center,
            float half, Side side, float along)
        {
            var source = EnvironmentArt.Load(model.ModelPath);
            if (source == null)
                return null;

            var instance = EnvironmentPlacer.PlaceWithMaterial(source, ThirdPartyArt.LoadMaterial(model.MaterialPath), group,
                Vector3.zero, 0f);
            return AgainstWall(instance, center, half, side, along, 0.9f);
        }

        // Faces the prop into the courtyard, stands it on the floor and slides it back until it touches the wall.
        static GameObject AgainstWall(GameObject instance, Vector3 center, float half, Side side, float along, float distance)
        {
            var edge = EdgePoint(center, half, side, along);
            var position = edge - side.Normal * distance;
            instance.transform.SetPositionAndRotation(position,
                Quaternion.Euler(0f, ScatterMath.YawTowards(new Vector2(edge.x, edge.z), new Vector2(center.x, center.z)), 0f));
            EnvironmentPlacer.RestOnGround(instance, center.y);
            EnvironmentPlacer.PushAgainst(instance, edge, -side.Normal, gap: 0.04f);
            EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.SceneryFlags);
            return instance;
        }

        static bool PutOnTop(Transform group, GameObject source, GameObject support)
        {
            if (source == null || support == null || !EnvironmentPlacer.TryGetWorldBounds(support, out var bounds))
                return false;

            var instance = EnvironmentPlacer.Place(source, group, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z),
                support.transform.eulerAngles.y);
            EnvironmentPlacer.RestOnGround(instance, bounds.max.y);
            EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.DynamicLookFlags);
            BakeLights(instance, k_TorchColor, intensity: 0.6f, range: 3f);
            return true;
        }

        // The kit's flame uses a built-in particle shader (pink in URP): switch it to URP Particles/Unlit, additive.
        static void ConvertFlameMaterial()
        {
            var flame = AssetDatabase.LoadAssetAtPath<Material>(EnvironmentArt.DungeonFlameMaterialPath);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (flame == null || shader == null || flame.shader == shader)
                return;

            var texture = flame.HasProperty("_MainTex") ? flame.GetTexture("_MainTex") : null;
            var tint = flame.HasProperty("_TintColor") ? flame.GetColor("_TintColor") : Color.white;
            flame.shader = shader;
            flame.SetTexture("_BaseMap", texture);
            flame.SetColor("_BaseColor", tint);
            flame.SetFloat("_Surface", 1f);
            flame.SetFloat("_Blend", 2f);
            flame.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            flame.SetFloat("_DstBlend", (float)BlendMode.One);
            flame.SetFloat("_ZWrite", 0f);
            flame.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            flame.SetOverrideTag("RenderType", "Transparent");
            flame.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(flame);
            AssetDatabase.SaveAssets();
        }

        static void BakeLights(GameObject instance, Color color, float intensity, float range)
        {
            if (instance == null)
                return;

            foreach (var light in instance.GetComponentsInChildren<Light>(true))
                ConfigureBakedLight(light, color, intensity, range);
        }

        // Baked: no per-pixel cost on Quest; the warm pools land in the lightmap and light probes.
        static void ConfigureBakedLight(Light light, Color color, float intensity, float range)
        {
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.Soft;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }

        static Vector3 EdgePoint(Vector3 center, float half, Side side, float along) =>
            center + side.Normal * half + side.Tangent * along;

        // Yaw that lays the wall's long axis along the side's edge direction.
        static float WallYaw(Side side, WallModule module) => module.LongAxisIsX
            ? -Mathf.Atan2(side.Tangent.z, side.Tangent.x) * Mathf.Rad2Deg
            : Mathf.Atan2(side.Tangent.x, side.Tangent.z) * Mathf.Rad2Deg;

        // Moves the instance so the centre of its render bounds lands on target (XZ only).
        static void CenterOn(GameObject instance, Vector3 target)
        {
            if (!EnvironmentPlacer.TryGetWorldBounds(instance, out var bounds))
                return;

            var offset = target - bounds.center;
            instance.transform.position += new Vector3(offset.x, 0f, offset.z);
        }
    }
}
