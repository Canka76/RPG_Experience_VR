using System.Collections.Generic;
using LightSouls.Menu;
using LightSouls.Player;
using LightSouls.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu – Builds the VR main menu scene (Assets/LightSouls/Scenes/MainMenu.unity, build index 0): the player stands in
    /// a misty pine clearing at dusk under the village's overcast sky, with the valley's mountains in the fog, a stone fire
    /// pit and two lanterns, and reads a world-space menu 1.8 m ahead (Başla, Ayarlar, Emeği Geçenler, Çıkış). The rig is
    /// the project's standard one (<see cref="XRRigSetup"/>) without health and mana; its controller rays press the UI.
    /// Everything is rebuilt each run; no light bake is needed (realtime lights, trilight ambient).
    /// </summary>
    public static class MainMenuBuilder
    {
        public const string ScenePath = "Assets/LightSouls/Scenes/MainMenu.unity";
        public const string SceneName = "MainMenu";

        const string k_SkyPath = "Assets/LightSouls/Rendering/Atmosphere/VillageGloomSkybox.mat";
        const string k_MountainMesh = "Assets/LightSouls/Data/Meshes/VillageMountains.asset";
        const string k_MountainMaterial = "Assets/LightSouls/Data/Materials/M_Story_Mountains.mat";
        const string k_GroundSource = "Assets/ThirdParty/PolyHaven/ForestGround04/forest_ground_04_URP.mat";
        const string k_GroundMaterial = "Assets/LightSouls/Data/Materials/Menu/M_Menu_ForestGround.mat";

        const int k_Seed = 9031;
        const float k_GroundSize = 220f;
        static readonly Vector3 k_MenuPosition = new Vector3(0f, 1.45f, 1.8f);
        static readonly Color k_Fog = new Color(0.4f, 0.44f, 0.48f);
        static readonly Color k_FireColor = new Color(1f, 0.55f, 0.25f);
        static readonly Color k_LanternColor = new Color(1f, 0.72f, 0.4f);

        [MenuItem("LightSouls/Story/4 · Main Menu (MainMenu)")]
        static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (Build())
                StoryPassBuilder.SetBuildScenes();
        }

        /// <summary>Builds and saves the MainMenu scene (it stays open). False when the XR rig could not be added.</summary>
        public static bool Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetUpAtmosphere();
            var environment = new GameObject("Environment").transform;
            BuildGround(environment);
            BuildMountains(environment);
            BuildClearing(environment);
            BuildPines(environment);
            environment.gameObject.AddComponent<WindController>();   // the village pines' foliage sway

            var rig = XRRigSetup.Run();
            if (rig == null)
            {
                Debug.LogError("[MainMenu] The XR rig could not be added (Starter Assets missing?). Scene not saved.");
                return false;
            }
            PrepareRig(rig);
            BuildMenuCanvas(rig.Camera);
            Debug.Log(SceneLookDirector.ApplyToActiveScene("MainMenu"));   // graphics look (sky, light, fog, grade); survives rebuilds

            EditorAssetUtility.EnsureFolder("Assets/LightSouls/Scenes");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError($"[MainMenu] Could not save {ScenePath}.");
                return false;
            }
            Debug.Log($"[MainMenu] {ScenePath} saved: pine clearing, campfire, world-space menu. It is build index 0.");
            return true;
        }

        // ------------------------------------------------------------------ atmosphere
        static void SetUpAtmosphere()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(k_SkyPath);
            if (sky == null)
                Debug.LogWarning($"[MainMenu] {k_SkyPath} missing (built by the village pass): the menu has no sky.");
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = k_Fog;
            RenderSettings.fogDensity = 0.022f;
            // Nothing is baked here: a fixed three-colour ambient instead of one computed from the sky.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.46f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.3f, 0.31f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.1f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.5f;

            var sun = new GameObject("Overcast Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.78f, 0.83f, 0.92f);
            sun.intensity = 0.45f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(28f, -35f, 0f);
            RenderSettings.sun = sun;
        }

        // ------------------------------------------------------------------ environment
        static void BuildGround(Transform parent)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_GroundMaterial);
            var source = AssetDatabase.LoadAssetAtPath<Material>(k_GroundSource);
            if (material == null && source != null)
            {
                EditorAssetUtility.EnsureFolder("Assets/LightSouls/Data/Materials/Menu");
                material = new Material(source);
                AssetDatabase.CreateAsset(material, k_GroundMaterial);
            }
            if (material != null && source != null)
            {
                material.CopyPropertiesFromMaterial(source);
                var tiles = k_GroundSize / 3f;   // one texture tile every 3 m
                material.SetTextureScale("_BaseMap", new Vector2(tiles, tiles));
                material.SetTextureScale("_BumpMap", new Vector2(tiles, tiles));
                EditorUtility.SetDirty(material);
            }

            // Plane is 10 m at scale 1; its collider is the floor the player stands on.
            var ground = EditorAssetUtility.CreatePart("Forest Ground", PrimitiveType.Plane, parent, Vector3.zero,
                new Vector3(k_GroundSize / 10f, 1f, k_GroundSize / 10f), material, keepCollider: true);
            GameObjectUtility.SetStaticEditorFlags(ground, EnvironmentPlacer.SceneryFlags);
        }

        /// <summary>The village valley's mountain ring, centred on the clearing: peaks in the fog all around.</summary>
        static void BuildMountains(Transform parent)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(k_MountainMesh);
            if (mesh == null)
            {
                Debug.LogWarning($"[MainMenu] {k_MountainMesh} missing (LightSouls/Story/0b · Village Mountains): no mountains.");
                return;
            }
            var b = mesh.bounds;
            var go = new GameObject("Mountains");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-b.center.x, -b.min.y - 0.15f, -b.center.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(k_MountainMaterial);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>The fire pit below the menu, lanterns at its sides, mossy rocks, a stump, ferns and dry branches.</summary>
        static void BuildClearing(Transform parent)
        {
            var group = EnvironmentPlacer.Group(parent, "Clearing");

            var fire = Place(EnvironmentArt.FirePitPath, group, new Vector3(0f, 0f, 3.6f), 20f, 1.3f, EnvironmentPlacer.SceneryFlags);
            if (fire != null)
                AddLight(group, "Fire Light", new Vector3(0f, 0.6f, 3.6f), k_FireColor, 3.2f, 9f);
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1f : 1f;
                var position = new Vector3(side * 1.7f, 0f, 2.5f);
                if (Place(EnvironmentArt.LanternPath, group, position, side * 30f, 0.5f, EnvironmentPlacer.DynamicLookFlags) != null)
                    AddLight(group, $"Lantern Light {i + 1}", position + Vector3.up * 0.4f, k_LanternColor, 1.6f, 5f);
            }

            var boulders = EnvironmentArt.LoadAll(EnvironmentArt.BoulderPaths);
            var rocks = ScatterMath.ScatterInAnnulus(k_Seed, Vector2.zero, 4.5f, 8.5f, 9, 2.2f, Blocked());
            for (var i = 0; i < rocks.Count && boulders.Count > 0; i++)
                PlaceScaled(boulders[i % boulders.Count], group, rocks[i], i, ScatterMath.Range(k_Seed, i, 1.2f, 2.6f), 0.15f);

            var stump = EnvironmentArt.Load(EnvironmentArt.StumpPath);
            if (stump != null)
                PlaceScaled(stump, group, new Vector2(-3.2f, 4.4f), 50, 1.1f, 0.08f);

            var fern = EnvironmentArt.Load(EnvironmentArt.FernPath);
            var branches = EnvironmentArt.Load(EnvironmentArt.DryBranchesPath);
            var ground = ScatterMath.ScatterInAnnulus(k_Seed + 1, Vector2.zero, 2.6f, 9f, 26, 1.1f, Blocked());
            for (var i = 0; i < ground.Count; i++)
            {
                var source = i % 4 == 3 ? branches : fern;
                if (source != null)
                    PlaceScaled(source, group, ground[i], 100 + i, ScatterMath.Range(k_Seed + 1, i, 0.7f, 1.3f), 0.02f, EnvironmentPlacer.DynamicLookFlags);
            }
        }

        /// <summary>Points the scatter keeps clear of: where the player stands, the menu's line of sight, the fire and the lanterns.</summary>
        static List<Vector2> Blocked() => new List<Vector2>
        {
            Vector2.zero, new Vector2(0f, 1.8f), new Vector2(0f, 3.6f), new Vector2(-1.7f, 2.5f), new Vector2(1.7f, 2.5f)
        };

        static void BuildPines(Transform parent)
        {
            var group = EnvironmentPlacer.Group(parent, "Pines");
            var near = EnvironmentArt.LoadPineTemplates(far: false, maxTemplates: 6);
            var far = EnvironmentArt.LoadPineTemplates(far: true, maxTemplates: 6);
            PlacePines(group, near.Count > 0 ? near : far, ScatterMath.ScatterInAnnulus(k_Seed + 2, Vector2.zero, 10f, 22f, 32, 3.6f), k_Seed + 2);
            PlacePines(group, far.Count > 0 ? far : near, ScatterMath.ScatterInAnnulus(k_Seed + 3, Vector2.zero, 22f, 48f, 40, 4.5f), k_Seed + 3);
        }

        static void PlacePines(Transform group, List<GameObject> templates, List<Vector2> points, int seed)
        {
            if (templates.Count == 0)
                return;
            for (var i = 0; i < points.Count; i++)
            {
                var tree = EnvironmentPlacer.Place(templates[i % templates.Count], group, new Vector3(points[i].x, -0.1f, points[i].y),
                    ScatterMath.Range(seed, i, 0f, 360f), ScatterMath.Range(seed, i + 500, 0.85f, 1.3f));
                EnvironmentPlacer.RemoveColliders(tree);
                EnvironmentPlacer.SetStaticRecursive(tree, EnvironmentPlacer.DynamicLookFlags);
            }
        }

        static GameObject Place(string path, Transform parent, Vector3 position, float yaw, float size, StaticEditorFlags flags)
        {
            var instance = EnvironmentPlacer.Place(EnvironmentArt.Load(path), parent, position, yaw);
            if (instance == null)
                return null;
            EnvironmentPlacer.ScaleToSize(instance, size);
            EnvironmentPlacer.RestOnGround(instance, 0f, sink: 0.02f);
            EnvironmentPlacer.SetStaticRecursive(instance, flags);
            return instance;
        }

        static void PlaceScaled(GameObject source, Transform parent, Vector2 point, int index, float size, float sink,
            StaticEditorFlags flags = EnvironmentPlacer.SceneryFlags)
        {
            var instance = EnvironmentPlacer.Place(source, parent, new Vector3(point.x, 0f, point.y), ScatterMath.Range(k_Seed + 9, index, 0f, 360f));
            EnvironmentPlacer.ScaleToSize(instance, size);
            EnvironmentPlacer.RestOnGround(instance, 0f, sink);
            EnvironmentPlacer.RemoveColliders(instance);
            EnvironmentPlacer.SetStaticRecursive(instance, flags);
        }

        static void AddLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;   // realtime and cheap: the menu is not baked
            light.lightmapBakeType = LightmapBakeType.Realtime;
        }

        // ------------------------------------------------------------------ player and menu
        /// <summary>The menu needs no health or mana (the village starts with full ones); far clip for the mountains.</summary>
        static void PrepareRig(Unity.XR.CoreUtils.XROrigin rig)
        {
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var regen in rig.GetComponentsInChildren<StatRegeneration>(true))
                Object.DestroyImmediate(regen);
            foreach (var stats in rig.GetComponentsInChildren<PlayerStats>(true))
                Object.DestroyImmediate(stats);
            if (rig.Camera != null)
            {
                rig.Camera.clearFlags = CameraClearFlags.Skybox;
                rig.Camera.farClipPlane = Mathf.Max(rig.Camera.farClipPlane, 400f);
                EditorUtility.SetDirty(rig.Camera);
            }
        }

        static void BuildMenuCanvas(Camera eye)
        {
            LightSouls.UI.WorldUi.EnsureEventSystem();
            var root = new GameObject("Main Menu").transform;
            root.SetPositionAndRotation(k_MenuPosition, Quaternion.identity);   // the canvas reads along +Z, the way the player looks
            var controller = MainMenuLayout.Build(root, WorldUiStyles.Create(), WorldUiStyles.LoadCredits(),
                StoryPassBuilder.VillageSceneName, StoryPassBuilder.VillageStartSpawn);
            var so = new SerializedObject(controller);
            TransitionFadeTemplate.CopyInto(so, fadeOutSeconds: 1.2f, fadeInSeconds: 1f);
            var canvas = controller.GetComponent<Canvas>();
            if (canvas != null)
                canvas.worldCamera = eye;
        }
    }
}
