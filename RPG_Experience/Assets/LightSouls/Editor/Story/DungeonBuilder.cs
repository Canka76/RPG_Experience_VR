using System.Collections.Generic;
using System.Linq;
using LightSouls.Combat;
using LightSouls.Player;
using LightSouls.Quest;
using LightSouls.World;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// The old mine ("Eski Maden"), the story's last level, reached through the village's mine gate once Bilge Usta has
    /// told the goblins' story. Built from the Decrepit Dungeon LITE kit on its own grid (measured from the pieces, so
    /// pivots do not matter): a corridor, the mine hall, a winding passage, the crystal hall, and behind an iron gate the
    /// hall of the Shadow Heart where Grukk waits. Dark violet fog, torches and glowing shadow crystals give it its evil
    /// aura. The goblins are the crystal-bound stone minions (Minions/Build Minion Prefabs, red team).
    /// Re-running rebuilds everything under Story_Dungeon; the player rig is taken from WolfArena the first time.
    /// </summary>
    public static class DungeonBuilder
    {
        public const string ScenePath = "Assets/LightSouls/Scenes/Dungeon.unity";
        const string k_Template = "Assets/LightSouls/Scenes/WolfArena.unity";
        const string k_Kit = "Assets/Decrepit Dungeon LITE/Prefabs";
        const string k_MinionFolder = "Assets/LightSouls/Prefabs/Minions";
        const string k_CrystalModel = "Assets/_Project/Art/Minions/Models/Minion_Crystals.fbx";
        const string k_LightingPath = "Assets/LightSouls/Scenes/Dungeon_LightingSettings.lighting";
        const string k_MaterialFolder = "Assets/LightSouls/Data/Materials/Dungeon";
        const string k_Root = "Story_Dungeon";

        // The evil aura: dark violet fog and ambient, a near-black void, violet glow.
        static readonly Color k_Fog = new Color(0.075f, 0.035f, 0.11f);
        const float k_FogDensity = 0.045f;
        static readonly Color k_Ambient = new Color(0.12f, 0.08f, 0.17f);
        static readonly Color k_Void = new Color(0.015f, 0.008f, 0.025f);
        static readonly Color k_ShadowGlow = new Color(0.55f, 0.12f, 1f);
        // Emission strengths, kept at or under 1 in every channel: Quest renders without tone mapping, so a stronger
        // violet (blue 2.4, red 1.3) clipped to flat pink with no shading at all. Below 1 the crystals keep their violet
        // and their facets.
        const float k_CrystalGlow = 0.65f;
        const float k_HeartGlow = 0.95f;
        const float k_RuneGlow = 0.8f;
        static readonly Color k_Torch = new Color(1f, 0.55f, 0.25f);
        static readonly Color k_EvilTorch = new Color(0.78f, 0.38f, 1f);

        // ------------------------------------------------------------------ layout (grid cells; +Z is deeper into the mine)
        const int k_ExitRoom = 0, k_Corridor = 1, k_MineHall = 2, k_Passage = 3, k_CrystalHall = 4, k_DeepCorridor = 5, k_HeartHall = 6;
        static readonly (int Room, RectInt Cells)[] k_Layout =
        {
            (k_ExitRoom, new RectInt(0, -1, 1, 1)),      // the ladder up to the village, behind the exit gate
            (k_Corridor, new RectInt(0, 0, 1, 3)),       // arrival and the first corridor
            (k_MineHall, new RectInt(-1, 3, 3, 2)),      // Maden Salonu: the first goblins
            (k_Passage, new RectInt(1, 5, 1, 2)),
            (k_Passage, new RectInt(2, 6, 2, 1)),        // a winding passage
            (k_CrystalHall, new RectInt(3, 7, 2, 2)),    // Kristal Salonu
            (k_DeepCorridor, new RectInt(4, 9, 1, 2)),
            (k_HeartHall, new RectInt(3, 11, 3, 3)),     // Gölge Kalbi'nin salonu: Grukk
        };
        static readonly Vector2Int k_ExitFrom = new Vector2Int(0, 0), k_ExitTo = new Vector2Int(0, -1);
        static readonly Vector2Int k_GateFrom = new Vector2Int(4, 10), k_GateTo = new Vector2Int(4, 11);
        static readonly Vector2Int k_HeartCell = new Vector2Int(4, 13);
        // Every room with goblins ends in an iron gate (From = the room's side, To = the next room), opened once the
        // room's goblins are down; the next room's goblins wake then (DungeonProgress). Walking order.
        static readonly (int Room, string Name, Vector2Int From, Vector2Int To)[] k_RoomGates =
        {
            (k_MineHall, "Maden Salonu", new Vector2Int(1, 4), new Vector2Int(1, 5)),
            (k_Passage, "Dolambaçlı Geçit", new Vector2Int(3, 6), new Vector2Int(3, 7)),
            (k_CrystalHall, "Kristal Salonu", new Vector2Int(4, 8), new Vector2Int(4, 9)),
        };
        static readonly Vector2Int k_HallCenter = new Vector2Int(4, 12);
        // The way out once the heart is broken, cell by cell: back through the deep corridor, the crystal hall, the winding
        // passage, the mine hall and the first corridor to the exit gate. The light trail follows it.
        static readonly Vector2Int[] k_ExitPath =
        {
            k_HallCenter, new Vector2Int(4, 11), new Vector2Int(4, 10), new Vector2Int(4, 9), new Vector2Int(4, 8), new Vector2Int(4, 7),
            new Vector2Int(3, 7), new Vector2Int(3, 6), new Vector2Int(2, 6), new Vector2Int(1, 6), new Vector2Int(1, 5), new Vector2Int(1, 4),
            new Vector2Int(0, 4), new Vector2Int(0, 3), new Vector2Int(0, 2), new Vector2Int(0, 1), k_ExitFrom, k_ExitTo
        };
        const float k_TrailSpacing = 1.3f;     // metres between two motes
        const float k_MoteHeight = 0.8f;       // floating at hip height: seen without looking down
        static readonly Color k_TrailGlow = new Color(1f, 0.83f, 0.5f);

        static readonly Vector2Int[] k_Dirs = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };

        sealed class Kit
        {
            public float Cell, Height, Thickness;
            public Piece Floor, FloorB, Wall, WallB, Ceiling, Doorway, Pillar, Torch;
        }

        sealed class Piece
        {
            public GameObject Prefab;
            public Vector3 Size;      // world size when spawned unrotated (yaw 0)
            public bool LongX;        // its long horizontal side runs along X at yaw 0
            public float FrontSign;   // which side of its thin axis has more surface (+1 / -1), 0 = no preference
            public float Scale = 1f;  // uniform scale that fits it to the grid
        }

        struct Edge
        {
            public Vector2Int Cell, Dir;
            public int Room;
            public Vector3 Mid, Inward, Along;
        }

        static System.Random s_Rng;
        static Kit s_Kit;
        static Dictionary<Vector2Int, int> s_Cells;

        // ------------------------------------------------------------------ menu
        [MenuItem("LightSouls/Story/3 · Old Mine Dungeon (Dungeon) + Bake Lighting")]
        static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (!Build())
                return;
            StoryPassBuilder.SetBuildScenes();
            BakeLighting();
        }

        [MenuItem("LightSouls/Story/3b · Bake Dungeon Lighting")]
        static void BakeLightingMenu()
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            BakeLighting();
        }

        /// <summary>Builds and saves the Dungeon scene (NavMesh baked, lighting not). Leaves it open.</summary>
        public static bool Build()
        {
            if (!EnsureMinions())
                return false;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null && !AssetDatabase.CopyAsset(k_Template, ScenePath))
            {
                Debug.LogError($"[Dungeon] Could not create {ScenePath} from {k_Template}.");
                return false;
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            s_Rng = new System.Random(4217);
            s_Cells = new Dictionary<Vector2Int, int>();
            foreach (var (room, rect) in k_Layout)
                foreach (var c in rect.allPositionsWithin)
                    s_Cells[c] = room;

            // Gameplay root first, so the old scene's fades can be copied before its objects go.
            var root = new GameObject(k_Root + "_New");
            var progress = root.AddComponent<DungeonProgress>();
            var status = TakeOverScene(root, progress);
            root.name = k_Root;

            SetUpAtmosphere();
            s_Kit = MeasureKit();
            if (s_Kit == null)
                return false;

            var architecture = new GameObject("Architecture").transform;
            architecture.SetParent(root.transform, false);
            var props = new GameObject("Props").transform;
            props.SetParent(root.transform, false);
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root.transform, false);
            var font = status != null ? status.font : null;

            var walls = new List<Edge>();
            GateLift exitGate = null, bossGate = null;
            Edge exitEdge = default;
            var roomGates = new Dictionary<int, GateLift>();
            BuildArchitecture(architecture, walls, ref exitGate, ref bossGate, ref exitEdge, roomGates);
            AddPillars(architecture, walls);
            AddTorches(props, walls);
            AddProps(props);
            var crystals = new GameObject("Shadow Crystals").transform;
            crystals.SetParent(root.transform, false);
            AddCrystals(crystals, lights);
            var (heart, heartLight) = BuildHeart(root.transform);
            foreach (var t in architecture.GetComponentsInChildren<Transform>(true).Concat(props.GetComponentsInChildren<Transform>(true)))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                    StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            AddExitLight(lights);
            AddLightProbes(root.transform);
            // No light trail back to the exit any more: breaking the heart ends the mine and fades to the village.

            // Player, exit and sign.
            var entry = PlacePlayer(root.transform);
            var (exitDoor, exitSign) = BuildExit(root.transform, exitEdge, font);

            // The goblins and Grukk (inactive until DungeonProgress wakes them).
            var goblins = PlaceGoblins(root.transform);
            var boss = BuildBoss(root.transform, font);
            CombatFeedbackSetup.AddPlayerDamageFeedback(Object.FindFirstObjectByType<PlayerStats>(FindObjectsInactive.Include));

            var hall = new GameObject("Heart Hall Area").transform;
            hall.SetParent(root.transform, false);
            hall.position = CellCenter(k_HallCenter);

            var so = new SerializedObject(progress);
            var goblinArray = so.FindProperty("m_Goblins");
            goblinArray.arraySize = goblins.Count;
            for (var i = 0; i < goblins.Count; ++i)
                goblinArray.GetArrayElementAtIndex(i).objectReferenceValue = goblins[i].Goblin;
            var rooms = so.FindProperty("m_Rooms");
            rooms.arraySize = k_RoomGates.Length;
            for (var i = 0; i < k_RoomGates.Length; ++i)
            {
                var stage = rooms.GetArrayElementAtIndex(i);
                var (room, roomName, _, _) = k_RoomGates[i];
                stage.FindPropertyRelative("Name").stringValue = roomName;
                stage.FindPropertyRelative("Gate").objectReferenceValue = roomGates.TryGetValue(room, out var gate) ? gate : null;
                var inRoom = goblins.Where(g => g.Room == room).Select(g => g.Goblin).ToList();
                var list = stage.FindPropertyRelative("Goblins");
                list.arraySize = inRoom.Count;
                for (var j = 0; j < inRoom.Count; ++j)
                    list.GetArrayElementAtIndex(j).objectReferenceValue = inRoom[j];
                if (inRoom.Count == 0)
                    Debug.LogWarning($"[Dungeon] {roomName} has no goblins: its gate opens as soon as the mine wakes.");
            }
            foreach (var g in goblins.Where(g => !k_RoomGates.Any(r => r.Room == g.Room)))
                Debug.LogWarning($"[Dungeon] {g.Goblin.name} stands outside the gated rooms: it never wakes.");
            so.FindProperty("m_Boss").objectReferenceValue = boss;
            so.FindProperty("m_BossGate").objectReferenceValue = bossGate;
            so.FindProperty("m_ExitGate").objectReferenceValue = exitGate;
            so.FindProperty("m_BossHall").objectReferenceValue = hall;
            var cellSize = s_Kit.Cell;
            so.FindProperty("m_BossHallHalfSize").vector3Value = new Vector3(1.5f * cellSize - 1f, 4f, 1.5f * cellSize - 1.6f);
            so.FindProperty("m_Heart").objectReferenceValue = heart;
            so.FindProperty("m_HeartLight").objectReferenceValue = heartLight;
            so.FindProperty("m_Exit").objectReferenceValue = exitDoor;
            so.FindProperty("m_ExitSign").objectReferenceValue = exitSign;
            so.FindProperty("m_StatusMessage").objectReferenceValue = status;
            so.FindProperty("m_Player").objectReferenceValue = Object.FindFirstObjectByType<PlayerStats>(FindObjectsInactive.Include);
            so.FindProperty("m_Entry").objectReferenceValue = entry;
            so.FindProperty("m_ExitTrail").objectReferenceValue = null;
            so.FindProperty("m_ClearFogColor").colorValue = new Color(0.16f, 0.14f, 0.13f);
            so.FindProperty("m_ClearAmbient").colorValue = new Color(0.34f, 0.3f, 0.26f);
            so.ApplyModifiedPropertiesWithoutUndo();
            if (status != null)
            {
                status.transform.SetPositionAndRotation(entry.transform.position + Vector3.up * 1.7f + Vector3.forward * 2.4f, Quaternion.identity);
                status.gameObject.SetActive(false);
            }

            // NavMesh from the dungeon's colliders (the goblins and Grukk are inactive, so they do not carve it).
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            Debug.Log(SceneLookDirector.ApplyToActiveScene());   // graphics look (sky, light, fog, grade); survives rebuilds
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            NavMeshBaking.BakeAndSave(surface);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[Dungeon] {ScenePath} saved: {s_Cells.Count} cells of {cellSize:0.##} m, {goblins.Count} goblins, Grukk and the Shadow Heart. " +
                      "Bake the lighting (menu 3b) for the torches and crystals to light the stone.");
            return true;
        }

        // ------------------------------------------------------------------ scene
        static bool EnsureMinions()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionFolder}/Minion_Brute_Red.prefab") == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionFolder}/Minion_Caster_Red.prefab") == null)
            {
                Debug.Log("[Dungeon] Minion prefabs missing: building them (LightSouls/Minions/Build Minion Prefabs).");
                MinionPrefabBuilder.BuildAll();
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionFolder}/Minion_Brute_Red.prefab") != null)
                return true;
            Debug.LogError("[Dungeon] The goblin (minion) prefabs could not be built. See the [Minions] errors above.");
            return false;
        }

        /// <summary>
        /// Keeps the player rig, interaction manager, post-processing and status text; removes everything else (the
        /// forest the scene was copied from, or the previous dungeon). Returns the status text.
        /// </summary>
        static TMP_Text TakeOverScene(GameObject root, DungeonProgress progress)
        {
            TMP_Text status = null;
            var target = new SerializedObject(progress);
            MonoBehaviour source = Object.FindFirstObjectByType<DungeonProgress>(FindObjectsInactive.Include);
            if (source == progress)
                source = Object.FindObjectsByType<DungeonProgress>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p != progress);
            if (source == null)
                source = Object.FindFirstObjectByType<WolfArenaProgress>(FindObjectsInactive.Include);
            if (source != null)
            {
                var from = new SerializedObject(source);
                var fade = from.FindProperty("m_RetryFade");
                if (fade != null)
                    target.CopyFromSerializedProperty(fade);
                target.ApplyModifiedPropertiesWithoutUndo();
                status = from.FindProperty("m_StatusMessage")?.objectReferenceValue as TMP_Text;
            }
            if (status == null)
                status = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Victory Message");

            var keepTypes = new HashSet<string> { "XROrigin", "XRInteractionManager", "Volume", "EventSystem" };
            foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go == root || (status != null && status.transform.root == go.transform))
                    continue;
                if (go.GetComponentsInChildren<Component>(true).Any(comp => comp != null && keepTypes.Contains(comp.GetType().Name)))
                    continue;
                Object.DestroyImmediate(go);
            }
            if (status != null)
            {
                status.transform.SetParent(null, true);
                status.color = new Color(0.86f, 0.75f, 1f);
            }
            return status;
        }

        static void SetUpAtmosphere()
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = k_Fog;
            RenderSettings.fogDensity = k_FogDensity;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = k_Ambient;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.4f;

            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(k_LightingPath);
            if (settings == null)
            {
                settings = new LightingSettings { name = "Dungeon_LightingSettings" };
                AssetDatabase.CreateAsset(settings, k_LightingPath);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.lightmapResolution = 8f;
            settings.lightmapMaxSize = 1024;
            settings.directionalityMode = LightmapsMode.NonDirectional;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            EditorUtility.SetDirty(settings);
            Lightmapping.lightingSettings = settings;
            Lightmapping.lightingDataAsset = null;   // not the forest's lightmaps (the scene was copied from WolfArena)

            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            if (origin != null && origin.Camera != null)
            {
                origin.Camera.clearFlags = CameraClearFlags.SolidColor;
                origin.Camera.backgroundColor = k_Void;
                EditorUtility.SetDirty(origin.Camera);
            }
        }

        /// <summary>Opens the saved mine and starts its lighting bake (Build Full Story Pass ends with this).</summary>
        public static void OpenAndBake()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BakeLighting();
        }

        static void BakeLighting()
        {
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            Lightmapping.bakeCompleted += OnBakeCompleted;
            if (Lightmapping.BakeAsync())
                Debug.Log("[Dungeon] Lighting bake started (progress bar bottom right). Keep the Dungeon scene open until it finishes; it saves itself.");
            else
            {
                Lightmapping.bakeCompleted -= OnBakeCompleted;
                Debug.LogWarning("[Dungeon] The lighting bake could not start. Open Window > Rendering > Lighting and press Generate Lighting.");
            }
        }

        static void OnBakeCompleted()
        {
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Dungeon] Lighting baked and the Dungeon scene saved.");
        }

        // ------------------------------------------------------------------ kit
        static GameObject KitPrefab(string folder, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_Kit}/{folder}/{name}.prefab");
            if (prefab == null)
                Debug.LogWarning($"[Dungeon] Kit piece missing: {k_Kit}/{folder}/{name}.prefab");
            return prefab;
        }

        static Kit MeasureKit()
        {
            var kit = new Kit
            {
                Floor = MeasurePiece(KitPrefab("Floors", "Floor_A")),
                FloorB = MeasurePiece(KitPrefab("Floors", "Floor_B")),
                Wall = MeasurePiece(KitPrefab("Walls", "Wall_A")),
                WallB = MeasurePiece(KitPrefab("Walls", "Wall_B")),
                Ceiling = MeasurePiece(KitPrefab("Walls", "Ceiling")),
                Doorway = MeasurePiece(KitPrefab("Doorways", "Doorway_A")),
                Torch = MeasurePiece(KitPrefab("Props", "Torch")),
            };
            if (kit.Floor == null || kit.Wall == null)
            {
                Debug.LogError("[Dungeon] Decrepit Dungeon LITE's Floor_A or Wall_A is missing: cannot build the mine.");
                return null;
            }

            kit.Cell = Mathf.Max(kit.Floor.Size.x, kit.Floor.Size.z);
            var wallLength = Mathf.Max(kit.Wall.Size.x, kit.Wall.Size.z);
            kit.Wall.Scale = Fit(kit.Cell, wallLength, "Wall_A");
            kit.Height = kit.Wall.Size.y * kit.Wall.Scale;
            kit.Thickness = Mathf.Min(kit.Wall.Size.x, kit.Wall.Size.z) * kit.Wall.Scale;
            if (kit.WallB != null)
            {
                var lengthB = Mathf.Max(kit.WallB.Size.x, kit.WallB.Size.z);
                kit.WallB.Scale = kit.Cell / lengthB;
                if (Mathf.Abs(kit.WallB.Size.y * kit.WallB.Scale - kit.Height) > kit.Height * 0.08f)
                    kit.WallB = null;   // not the same module: keep the walls even
            }
            if (kit.FloorB != null)
            {
                kit.FloorB.Scale = kit.Cell / Mathf.Max(kit.FloorB.Size.x, kit.FloorB.Size.z);
                if (Mathf.Abs(kit.FloorB.Scale - 1f) > 0.08f)
                    kit.FloorB = null;
            }
            if (kit.Ceiling != null)
                kit.Ceiling.Scale = Fit(kit.Cell, Mathf.Max(kit.Ceiling.Size.x, kit.Ceiling.Size.z), "Ceiling");
            if (kit.Doorway != null)
                kit.Doorway.Scale = Fit(kit.Cell, Mathf.Max(kit.Doorway.Size.x, kit.Doorway.Size.z), "Doorway_A");

            // The tallest pillar stands in the corners and halls.
            foreach (var name in new[] { "Pillar_A", "Pillar_B", "Pillar_C", "Pillar_D", "Pillar_E", "Pillar_F" })
            {
                var p = MeasurePiece(KitPrefab("Pillars", name));
                if (p != null && (kit.Pillar == null || p.Size.y > kit.Pillar.Size.y))
                    kit.Pillar = p;
            }
            if (kit.Pillar != null)
            {
                var ratio = kit.Height / kit.Pillar.Size.y;
                kit.Pillar.Scale = ratio > 0.7f && ratio < 1.45f ? ratio : 1f;
            }

            Debug.Log($"[Dungeon] Kit measured: cell {kit.Cell:0.##} m, walls {kit.Height:0.##} m high and {kit.Thickness:0.##} m thick.");
            return kit;
        }

        static float Fit(float cell, float length, string what)
        {
            if (length < 0.01f)
                return 1f;
            var scale = cell / length;
            if (Mathf.Abs(scale - 1f) > 0.04f)
                Debug.Log($"[Dungeon] {what} is {length:0.##} m long against a {cell:0.##} m cell: scaled by {scale:0.###}.");
            return Mathf.Abs(scale - 1f) > 0.04f ? scale : 1f;
        }

        static Piece MeasurePiece(GameObject prefab)
        {
            if (prefab == null)
                return null;
            var go = Spawn(prefab, null, 0f, 1f);
            var b = WorldBounds(go);
            var piece = new Piece { Prefab = prefab, Size = b.size, LongX = b.size.x >= b.size.z };

            // The decorated side has more surface facing it: sum the vertex normals across the thin axis.
            var thin = piece.LongX ? Vector3.forward : Vector3.right;
            var sum = 0f;
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                    continue;
                foreach (var n in filter.sharedMesh.normals)
                    sum += Vector3.Dot(filter.transform.TransformDirection(n), thin);
            }
            piece.FrontSign = Mathf.Abs(sum) > 4f ? Mathf.Sign(sum) : 0f;
            Object.DestroyImmediate(go);
            return piece;
        }

        static GameObject Spawn(GameObject prefab, Transform parent, float yaw, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localScale = prefab.transform.localScale * scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
            go.transform.position = Vector3.zero;
            return go;
        }

        static Bounds WorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer) && r.enabled).ToArray();
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1))
                b.Encapsulate(r.bounds);
            return b;
        }

        enum Align { Bottom, Top, Center }

        /// <summary>Spawns <paramref name="piece"/> turned by <paramref name="yaw"/> with its bounds centred on <paramref name="anchor"/> (XZ) and its bottom/top/centre at anchor.y.</summary>
        static GameObject Put(Piece piece, Transform parent, float yaw, Vector3 anchor, Align align)
        {
            var go = Spawn(piece.Prefab, parent, yaw, piece.Scale);
            Physics.SyncTransforms();
            var b = WorldBounds(go);
            var y = align == Align.Bottom ? b.min.y : align == Align.Top ? b.max.y : b.center.y;
            go.transform.position += new Vector3(anchor.x - b.center.x, anchor.y - y, anchor.z - b.center.z);
            return go;
        }

        static GameObject Put(string folder, string name, Transform parent, float yaw, Vector3 anchor, Align align, float scale = 1f)
        {
            var prefab = KitPrefab(folder, name);
            return prefab == null ? null : Put(new Piece { Prefab = prefab, Scale = scale }, parent, yaw, anchor, align);
        }

        /// <summary>The yaw that lays a wall-like piece along an edge with its decorated side facing <paramref name="inward"/>.</summary>
        static float EdgeYaw(Piece piece, Vector3 inward)
        {
            // At yaw 0 the piece's front points along its thin axis, toward FrontSign (or +thin when it has no preference).
            var front = (piece.LongX ? Vector3.forward : Vector3.right) * (piece.FrontSign < 0f ? -1f : 1f);
            return Vector3.SignedAngle(front, inward, Vector3.up);
        }

        static Vector3 CellCenter(Vector2Int c) => new Vector3(c.x * s_Kit.Cell, 0f, c.y * s_Kit.Cell);
        static Vector3 CellPoint(Vector2Int c, float u, float v) => CellCenter(c) + new Vector3(u, 0f, v) * s_Kit.Cell;
        static int RoomOf(Vector2Int c) => s_Cells.TryGetValue(c, out var r) ? r : -1;
        static bool IsHall(int room) => room == k_MineHall || room == k_CrystalHall || room == k_HeartHall;

        // ------------------------------------------------------------------ architecture
        static void BuildArchitecture(Transform parent, List<Edge> walls, ref GateLift exitGate, ref GateLift bossGate, ref Edge exitEdge,
            Dictionary<int, GateLift> roomGates)
        {
            var c = s_Kit.Cell;
            var iron = Mat("M_Dungeon_Iron", new Color(0.09f, 0.09f, 0.1f), Color.black, 0.85f, 0.45f);
            var rune = Mat("M_Dungeon_Rune", new Color(0.2f, 0.05f, 0.3f), k_ShadowGlow * k_RuneGlow, 0f, 0.6f);
            var done = new HashSet<(Vector2Int, Vector2Int)>();

            foreach (var pair in s_Cells.OrderBy(p => p.Key.y).ThenBy(p => p.Key.x))
            {
                var cell = pair.Key;
                var center = CellCenter(cell);
                var floor = s_Kit.FloorB != null && s_Rng.NextDouble() < 0.3 ? s_Kit.FloorB : s_Kit.Floor;
                Put(floor, parent, 90f * s_Rng.Next(4), center, Align.Top).name = $"Floor {cell.x},{cell.y}";
                if (s_Kit.Ceiling != null)
                    Put(s_Kit.Ceiling, parent, 90f * s_Rng.Next(4), center + Vector3.up * s_Kit.Height, Align.Bottom).name = $"Ceiling {cell.x},{cell.y}";

                foreach (var d in k_Dirs)
                {
                    var other = cell + d;
                    var key = cell.x < other.x || (cell.x == other.x && cell.y < other.y) ? (cell, other) : (other, cell);
                    if (!done.Add(key))
                        continue;

                    var dir = new Vector3(d.x, 0f, d.y);
                    var edge = new Edge
                    {
                        Cell = cell, Dir = d, Room = pair.Value,
                        Mid = center + dir * (c * 0.5f),
                        Inward = -dir,
                        Along = Vector3.Cross(Vector3.up, dir)
                    };
                    var otherRoom = RoomOf(other);
                    if (otherRoom < 0)
                    {
                        var wall = s_Kit.WallB != null && s_Rng.NextDouble() < 0.35 ? s_Kit.WallB : s_Kit.Wall;
                        Put(wall, parent, EdgeYaw(wall, edge.Inward), edge.Mid, Align.Bottom).name = $"Wall {cell.x},{cell.y} {d}";
                        walls.Add(edge);
                        continue;
                    }
                    if (otherRoom == pair.Value)
                        continue;

                    // Between two rooms: a doorway (with an iron gate on the way out and in front of the heart's hall).
                    var isExit = (cell == k_ExitFrom && other == k_ExitTo) || (cell == k_ExitTo && other == k_ExitFrom);
                    var isBoss = (cell == k_GateFrom && other == k_GateTo) || (cell == k_GateTo && other == k_GateFrom);
                    if (isExit && cell != k_ExitFrom)
                        edge = Flip(edge, k_ExitFrom);
                    if (isBoss && cell != k_GateFrom)
                        edge = Flip(edge, k_GateFrom);
                    var roomGate = System.Array.FindIndex(k_RoomGates, g => (g.From == cell && g.To == other) || (g.From == other && g.To == cell));
                    if (roomGate >= 0 && cell != k_RoomGates[roomGate].From)
                        edge = Flip(edge, k_RoomGates[roomGate].From);
                    var opening = BuildDoorway(parent, edge);
                    if (roomGate >= 0)
                    {
                        var (gateRoom, gateName, _, _) = k_RoomGates[roomGate];
                        roomGates[gateRoom] = BuildPortcullis($"{gateName} Gate", parent, edge, opening, iron, rune);
                        continue;
                    }
                    if (isExit)
                    {
                        exitEdge = edge;
                        exitGate = BuildPortcullis("Exit Gate", parent, edge, opening, iron, rune);
                    }
                    else if (isBoss)
                        bossGate = BuildPortcullis("Heart Hall Gate", parent, edge, opening, iron, rune);
                }
            }
        }

        static Edge Flip(Edge e, Vector2Int toward)
        {
            var d = e.Cell - toward;
            var dir = new Vector3(d.x, 0f, d.y);
            return new Edge { Cell = toward, Dir = d, Room = RoomOf(toward), Mid = e.Mid, Inward = -dir, Along = Vector3.Cross(Vector3.up, dir) };
        }

        /// <summary>Places a doorway on the edge and returns its walkable opening (offsets along the edge, and its height).</summary>
        static (float Min, float Max, float Top) BuildDoorway(Transform parent, Edge edge)
        {
            var fallback = (-1.2f, 1.2f, Mathf.Min(3.4f, s_Kit.Height * 0.6f));
            if (s_Kit.Doorway == null)
            {
                Put(s_Kit.Wall, parent, EdgeYaw(s_Kit.Wall, edge.Inward), edge.Mid, Align.Bottom);
                Debug.LogWarning("[Dungeon] No doorway piece: an edge between rooms was walled up.");
                return fallback;
            }

            var doorway = Put(s_Kit.Doorway, parent, EdgeYaw(s_Kit.Doorway, edge.Inward), edge.Mid, Align.Bottom);
            doorway.name = $"Doorway {edge.Cell.x},{edge.Cell.y} {edge.Dir}";
            var opening = MeasureOpening(doorway, edge);
            if (opening.HasValue)
                return opening.Value;

            // The collider did not show a gap: replace it with jambs and a lintel around a standard opening.
            foreach (var col in doorway.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            var (min, max, top) = fallback;
            var half = s_Kit.Cell * 0.5f;
            var frame = new GameObject("Doorway Colliders").transform;
            frame.SetParent(doorway.transform, true);
            frame.SetPositionAndRotation(edge.Mid, Quaternion.LookRotation(edge.Inward));
            // Frame local X is the edge direction up to sign: an offset s along the edge is local x = sideSign * s.
            var sideSign = Vector3.Dot(frame.right, edge.Along) >= 0f ? 1f : -1f;
            AddBox(frame, new Vector3(sideSign * (-half + min) * 0.5f, s_Kit.Height * 0.5f, 0f), new Vector3(half + min, s_Kit.Height, s_Kit.Thickness));
            AddBox(frame, new Vector3(sideSign * (half + max) * 0.5f, s_Kit.Height * 0.5f, 0f), new Vector3(half - max, s_Kit.Height, s_Kit.Thickness));
            AddBox(frame, new Vector3(sideSign * (min + max) * 0.5f, (top + s_Kit.Height) * 0.5f, 0f), new Vector3(max - min, s_Kit.Height - top, s_Kit.Thickness));
            Debug.LogWarning($"[Dungeon] {doorway.name}: no gap found in its collider; built a {max - min:0.#} m wide frame of boxes instead.");
            return fallback;
        }

        static void AddBox(Transform parent, Vector3 localCenter, Vector3 size)
        {
            var box = new GameObject("Box").AddComponent<BoxCollider>();
            box.transform.SetParent(parent, false);
            box.center = localCenter;
            box.size = size;
        }

        /// <summary>Casts through the doorway at waist height across the edge: the widest run of free rays is the opening.</summary>
        static (float, float, float)? MeasureOpening(GameObject doorway, Edge edge)
        {
            Physics.SyncTransforms();
            var colliders = doorway.GetComponentsInChildren<Collider>(true);
            if (colliders.Length == 0)
                return null;
            var backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            bool Blocked(Vector3 p)
            {
                var ray = new Ray(p + edge.Inward * 1.5f, -edge.Inward);
                foreach (var col in colliders)
                    if (col.Raycast(ray, out _, 3f))
                        return true;
                return false;
            }

            var half = s_Kit.Cell * 0.5f - s_Kit.Thickness;
            float bestMin = 0f, bestMax = -1f, runStart = float.NaN;
            for (var s = -half; s <= half + 0.001f; s += 0.1f)
            {
                if (!Blocked(edge.Mid + edge.Along * s + Vector3.up * 1f))
                {
                    if (float.IsNaN(runStart))
                        runStart = s;
                    if (s - runStart > bestMax - bestMin)
                    {
                        bestMin = runStart;
                        bestMax = s;
                    }
                }
                else
                    runStart = float.NaN;
            }

            (float, float, float)? result = null;
            if (bestMax - bestMin >= 0.8f && bestMax - bestMin < 2f * half - 0.2f)
            {
                var middle = (bestMin + bestMax) * 0.5f;
                var top = s_Kit.Height;
                for (var y = 0.5f; y < s_Kit.Height; y += 0.1f)
                {
                    if (Blocked(edge.Mid + edge.Along * middle + Vector3.up * y))
                    {
                        top = y;
                        break;
                    }
                }
                result = (bestMin - 0.05f, bestMax + 0.05f, top);
            }
            Physics.queriesHitBackfaces = backfaces;
            return result;
        }

        /// <summary>An iron portcullis in a doorway's opening, with a violet rune bar. Opened by <see cref="GateLift"/>.</summary>
        static GateLift BuildPortcullis(string name, Transform parent, Edge edge, (float Min, float Max, float Top) opening, Material iron, Material rune)
        {
            var gate = new GameObject(name).transform;
            gate.SetParent(parent, false);
            var middle = (opening.Min + opening.Max) * 0.5f;
            // Local X runs along the edge (+Along), local Z points into the cell it guards.
            gate.SetPositionAndRotation(edge.Mid + edge.Along * middle, Quaternion.LookRotation(edge.Inward, Vector3.up));
            var xSign = Vector3.Dot(gate.right, edge.Along) >= 0f ? 1f : -1f;
            var width = opening.Max - opening.Min + 0.3f;
            var height = opening.Top + 0.25f;

            var bars = Mathf.Max(3, Mathf.RoundToInt(width / 0.3f));
            for (var i = 0; i <= bars; ++i)
            {
                var x = -width * 0.5f + width * i / bars;
                EditorAssetUtility.CreatePart("Bar", PrimitiveType.Cube, gate, new Vector3(x * xSign, height * 0.5f, 0f), new Vector3(0.06f, height, 0.06f), iron, keepCollider: false);
            }
            foreach (var y in new[] { 0.35f, height * 0.5f, height - 0.25f })
                EditorAssetUtility.CreatePart("Cross Bar", PrimitiveType.Cube, gate, new Vector3(0f, y, 0f), new Vector3(width, 0.08f, 0.09f), iron, keepCollider: false);
            EditorAssetUtility.CreatePart("Rune", PrimitiveType.Cube, gate, new Vector3(0f, height * 0.5f, 0.05f), new Vector3(width * 0.55f, 0.05f, 0.02f), rune, keepCollider: false)
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var box = gate.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, height * 0.5f, 0f);
            box.size = new Vector3(width, height, 0.3f);
            // The NavMesh is baked through the gate; the obstacle carves it shut while the gate is down.
            gate.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var obstacle = gate.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = box.center;
            obstacle.size = new Vector3(width, height, 0.5f);
            obstacle.carving = true;

            var lift = gate.gameObject.AddComponent<GateLift>();
            var so = new SerializedObject(lift);
            so.FindProperty("m_Lift").floatValue = height + 0.2f;
            so.FindProperty("m_Seconds").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return lift;
        }

        static void AddPillars(Transform parent, List<Edge> walls)
        {
            if (s_Kit.Pillar == null)
                return;
            var c = s_Kit.Cell;
            // Grid corners where walls meet at an angle (they hide the seams), and the inner corners of the halls.
            var touching = new Dictionary<Vector2Int, (bool X, bool Z)>();
            foreach (var w in walls)
            {
                foreach (var end in new[] { -0.5f, 0.5f })
                {
                    var p = w.Mid + w.Along * (end * c);
                    var key = new Vector2Int(Mathf.RoundToInt(p.x / c * 2f), Mathf.RoundToInt(p.z / c * 2f));
                    touching.TryGetValue(key, out var t);
                    if (Mathf.Abs(w.Along.x) > 0.5f) t.X = true; else t.Z = true;
                    touching[key] = t;
                }
            }
            var count = 0;
            foreach (var pair in touching)
            {
                if (!(pair.Value.X && pair.Value.Z))
                    continue;
                var p = new Vector3(pair.Key.x * c * 0.5f, 0f, pair.Key.y * c * 0.5f);
                Put(s_Kit.Pillar, parent, 90f * s_Rng.Next(4), p, Align.Bottom).name = "Corner Pillar";
                count++;
            }
            foreach (var cell in s_Cells.Keys)
            {
                var room = RoomOf(cell);
                if (!IsHall(room))
                    continue;
                // The vertex at this cell's +X+Z corner is inside the hall when all four cells around it belong to it.
                var a = cell + new Vector2Int(1, 0);
                var b = cell + new Vector2Int(0, 1);
                var d = cell + new Vector2Int(1, 1);
                if (RoomOf(a) != room || RoomOf(b) != room || RoomOf(d) != room)
                    continue;
                Put(s_Kit.Pillar, parent, 90f * s_Rng.Next(4), CellCenter(cell) + new Vector3(0.5f, 0f, 0.5f) * c, Align.Bottom).name = "Hall Pillar";
                count++;
            }
            Debug.Log($"[Dungeon] {count} pillars.");
        }

        static void AddTorches(Transform parent, List<Edge> walls)
        {
            if (s_Kit.Torch == null)
                return;
            var placed = 0;
            for (var i = 0; i < walls.Count; ++i)
            {
                var w = walls[i];
                // Halls: every wall. Corridors: every other one. The way out: none (lit like daylight instead).
                if (w.Room == k_ExitRoom || (!IsHall(w.Room) && i % 2 == 1))
                    continue;
                var torch = Spawn(s_Kit.Torch.Prefab, parent, Vector3.SignedAngle(Vector3.left, w.Inward, Vector3.up), 1f);
                torch.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(Vector3.left, w.Inward, Vector3.up), 0f);   // the flame sits on the torch's local -X
                Physics.SyncTransforms();
                var b = WorldBounds(torch);
                var face = w.Mid + w.Inward * (s_Kit.Thickness * 0.5f);
                var back = Vector3.Dot(b.center, w.Inward) - Vector3.Dot(b.extents, new Vector3(Mathf.Abs(w.Inward.x), 0f, Mathf.Abs(w.Inward.z)));
                var shift = w.Inward * (Vector3.Dot(face, w.Inward) - back);
                var target = new Vector3(w.Mid.x, 2.3f, w.Mid.z);
                var flat = new Vector3(target.x - b.center.x, target.y - b.center.y, target.z - b.center.z);
                flat -= w.Inward * Vector3.Dot(flat, w.Inward);
                torch.transform.position += flat + shift;
                torch.name = "Torch";

                var evil = w.Room == k_HeartHall || w.Room == k_DeepCorridor;
                foreach (var light in torch.GetComponentsInChildren<Light>(true))
                {
                    light.lightmapBakeType = LightmapBakeType.Baked;
                    light.color = evil ? k_EvilTorch : k_Torch;
                    light.intensity = evil ? 2f : 2.4f;
                    light.range = 8.5f;
                    light.shadows = LightShadows.Soft;
                }
                placed++;
            }
            Debug.Log($"[Dungeon] {placed} torches.");
        }

        // ------------------------------------------------------------------ props
        static void AddProps(Transform parent)
        {
            var h = s_Kit.Height;
            void Floor(string folder, string name, Vector2Int cell, float u, float v, float yaw = -1f)
            {
                var go = Put(folder, name, parent, yaw < 0f ? s_Rng.Next(360) : yaw, CellPoint(cell, u, v) + Vector3.up * 0.005f, Align.Bottom);
                if (go != null)
                    go.name = name;
            }
            void Hang(string name, Vector2Int cell, float u, float v)
            {
                var go = Put("Props", name, parent, s_Rng.Next(360), CellPoint(cell, u, v) + Vector3.up * h, Align.Top);
                if (go != null)
                    go.name = name;
            }

            // The first corridor: an abandoned mine camp.
            Floor("Props", "Barrel", new Vector2Int(0, 1), -0.36f, -0.2f);
            Floor("Props", "Bucket", new Vector2Int(0, 1), -0.33f, 0.05f);
            Floor("Decals", "Grunge_A", new Vector2Int(0, 0), 0.1f, 0.1f);
            Floor("Decals", "Grunge_C", new Vector2Int(0, 2), -0.1f, 0f);
            Hang("Chain_A", new Vector2Int(0, 2), 0.25f, 0.2f);

            // The mine hall: crates, a table with candles, hay where the goblins slept.
            Floor("Props", "Crate_A", new Vector2Int(-1, 4), -0.36f, 0.34f);
            Floor("Props", "Crate_B", new Vector2Int(-1, 4), -0.12f, 0.38f);
            Floor("Props", "Crate_C", new Vector2Int(-1, 3), -0.38f, -0.1f);
            Floor("Props", "Barrel", new Vector2Int(1, 3), 0.38f, -0.36f);
            Floor("Props", "Barrel", new Vector2Int(1, 3), 0.2f, -0.4f);
            var table = Put("Props", "Table_A", parent, 90f, CellPoint(new Vector2Int(1, 4), 0.3f, 0.25f), Align.Bottom);
            if (table != null)
            {
                Physics.SyncTransforms();
                var top = WorldBounds(table).max.y;
                Put("Props", "Candles", parent, 0f, CellPoint(new Vector2Int(1, 4), 0.3f, 0.25f) + Vector3.up * top, Align.Bottom);
                Floor("Props", "Stool_A", new Vector2Int(1, 4), 0.12f, 0.2f);
                Floor("Props", "Stool_A_Broken", new Vector2Int(1, 4), 0.3f, 0.02f);
            }
            Floor("Decals", "Hay_A", new Vector2Int(-1, 3), 0.1f, 0.15f);
            Floor("Decals", "Hay_B", new Vector2Int(0, 4), -0.2f, 0.2f);
            Floor("Decals", "Grunge_B", new Vector2Int(0, 3), 0.15f, -0.1f);
            Hang("Hanging_Cage", new Vector2Int(0, 3), 0f, 0.1f);
            Hang("Chain_B", new Vector2Int(-1, 4), 0.2f, -0.2f);
            Hang("Chain_C", new Vector2Int(1, 3), -0.2f, 0.2f);

            // The passage.
            Floor("Decals", "Grunge_D", new Vector2Int(1, 6), 0f, 0f);
            Floor("Props", "Crate_B", new Vector2Int(2, 6), 0.2f, 0.38f);
            Hang("Chain_D", new Vector2Int(3, 6), 0f, 0f);

            // The crystal hall: the goblins' prison cages.
            Floor("Props", "Floor_Cage", new Vector2Int(3, 8), -0.25f, 0.25f, 0f);
            Floor("Props", "Cell_Seat", new Vector2Int(4, 7), 0.36f, -0.3f, 90f);
            Floor("Decals", "Grunge_E", new Vector2Int(4, 8), 0f, 0f);
            Floor("Decals", "Hay_C", new Vector2Int(3, 7), 0.1f, -0.2f);
            Hang("Hanging_Cage", new Vector2Int(4, 8), 0.2f, -0.2f);
            Hang("Chain_E", new Vector2Int(3, 7), -0.2f, 0.25f);

            // The heart's hall: wax and candles around the altar, chains from the dark.
            Floor("Decals", "Wax", k_HeartCell, -0.22f, -0.05f);
            Floor("Decals", "Wax", k_HeartCell, 0.22f, -0.05f);
            Floor("Props", "Candles", k_HeartCell, -0.25f, -0.12f);
            Floor("Props", "Candles", k_HeartCell, 0.25f, -0.12f);
            Floor("Decals", "Grunge_F", k_HallCenter, 0f, 0f);
            Floor("Props", "Dungeon_Key_Set", new Vector2Int(3, 11), -0.35f, -0.3f);
            Hang("Chain_A", new Vector2Int(3, 13), 0f, 0f);
            Hang("Chain_C", new Vector2Int(5, 13), 0f, 0f);
            Hang("Chain_B", new Vector2Int(3, 11), 0.1f, 0.1f);
            Hang("Chain_E", new Vector2Int(5, 11), -0.1f, 0.1f);

            // The way out: a ladder up to the daylight.
            var ladder = Put("Props", "Ladder", parent, 0f, CellPoint(k_ExitTo, 0f, -0.38f), Align.Bottom);
            if (ladder != null)
                ladder.name = "Ladder";
            Floor("Decals", "Hay_D", k_ExitTo, 0.15f, 0.1f);
        }

        // ------------------------------------------------------------------ crystals and the heart
        static readonly string[] k_CrystalPieces = { "Crystal_Crown_Tall", "Crystal_Crown_Small", "Crystal_Shard", "Crystal_Back", "Crystal_Shoulder_L", "Crystal_Shoulder_R" };

        static void AddCrystals(Transform parent, Transform lights)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(k_CrystalModel);
            if (model == null)
            {
                Debug.LogWarning($"[Dungeon] {k_CrystalModel} missing: no shadow crystals.");
                return;
            }
            var mat = Mat("M_Dungeon_ShadowCrystal", new Color(0.1f, 0.03f, 0.17f), k_ShadowGlow * k_CrystalGlow, 0f, 0.92f);

            // Few near the entrance, thicker toward the heart: the corruption grows deeper in.
            var clusters = new (Vector2Int Cell, float U, float V, float Size)[]
            {
                (new Vector2Int(-1, 4), -0.4f, -0.05f, 0.6f),
                (new Vector2Int(1, 4), 0.42f, -0.3f, 0.55f),
                (new Vector2Int(2, 6), -0.1f, -0.4f, 0.7f),
                (new Vector2Int(3, 7), -0.4f, -0.4f, 1f),
                (new Vector2Int(4, 7), 0.4f, 0.1f, 1.1f),
                (new Vector2Int(3, 8), 0.1f, -0.42f, 0.8f),
                (new Vector2Int(4, 8), 0.4f, 0.4f, 1.2f),
                (new Vector2Int(3, 8), -0.42f, 0.42f, 0.9f),
                (new Vector2Int(4, 10), -0.4f, 0.38f, 1f),
                (new Vector2Int(4, 10), 0.4f, 0.38f, 1f),
                (new Vector2Int(3, 11), -0.42f, 0.1f, 1.1f),
                (new Vector2Int(5, 11), 0.42f, 0.1f, 1.1f),
                (new Vector2Int(3, 13), -0.4f, 0.4f, 1.4f),
                (new Vector2Int(5, 13), 0.4f, 0.4f, 1.4f),
                (new Vector2Int(3, 12), -0.42f, 0f, 1f),
                (new Vector2Int(5, 12), 0.42f, 0f, 1f),
            };
            foreach (var (cell, u, v, size) in clusters)
                AddCluster(parent, model, mat, CellPoint(cell, u, v), size);

            // Violet pools of light in the crystal hall and by the heart hall's gate.
            foreach (var (cell, u, v) in new[] { (new Vector2Int(4, 7), 0.3f, 0.1f), (new Vector2Int(3, 8), -0.3f, 0.3f), (new Vector2Int(4, 10), 0f, 0.3f) })
            {
                var light = new GameObject("Crystal Glow").AddComponent<Light>();
                light.transform.SetParent(lights, false);
                light.transform.position = CellPoint(cell, u, v) + Vector3.up * 1.2f;
                light.type = LightType.Point;
                light.color = k_ShadowGlow;
                light.intensity = 1.6f;
                light.range = 7f;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.shadows = LightShadows.Soft;
            }
        }

        static GameObject Crystal(GameObject model, string piece)
        {
            var source = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == piece);
            if (source == null)
                return null;
            var go = Object.Instantiate(source.gameObject);
            go.name = piece;
            foreach (Transform child in go.transform)
                if (child.GetComponent<Renderer>() == null)
                    Object.DestroyImmediate(child.gameObject);
            go.transform.SetPositionAndRotation(Vector3.zero, source.rotation);
            go.transform.localScale = source.lossyScale;
            return go;
        }

        static void AddCluster(Transform parent, GameObject model, Material mat, Vector3 at, float size)
        {
            var cluster = new GameObject("Crystal Cluster").transform;
            cluster.SetParent(parent, false);
            cluster.position = at;
            var pieces = 3 + s_Rng.Next(3);
            for (var i = 0; i < pieces; ++i)
            {
                var go = Crystal(model, k_CrystalPieces[s_Rng.Next(k_CrystalPieces.Length)]);
                if (go == null)
                    continue;
                var height = size * (i == 0 ? 1.5f : 0.5f + (float)s_Rng.NextDouble() * 0.7f);
                var tilt = Quaternion.Euler((float)(s_Rng.NextDouble() * 50 - 25), s_Rng.Next(360), (float)(s_Rng.NextDouble() * 50 - 25));
                go.transform.rotation = tilt * go.transform.rotation;
                var b = WorldBounds(go);
                if (b.size.y > 0.001f)
                    go.transform.localScale *= height / b.size.y;
                b = WorldBounds(go);
                var offset = new Vector3((float)s_Rng.NextDouble() - 0.5f, 0f, (float)s_Rng.NextDouble() - 0.5f) * (size * (i == 0 ? 0.2f : 0.9f));
                go.transform.position += at + offset - new Vector3(b.center.x, b.min.y + height * 0.12f, b.center.z);   // sunk a little into the floor
                go.transform.SetParent(cluster, true);
                SetMaterial(go, mat);
            }
        }

        static (Transform, Light) BuildHeart(Transform root)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(k_CrystalModel);
            var center = CellPoint(k_HeartCell, 0f, 0.05f);
            var altar = new GameObject("Shadow Heart Altar").transform;
            altar.SetParent(root, false);
            altar.position = center;
            var stone = Mat("M_Dungeon_AltarStone", new Color(0.13f, 0.11f, 0.14f), Color.black, 0f, 0.25f);
            var plinth = EditorAssetUtility.CreatePart("Plinth", PrimitiveType.Cylinder, altar, new Vector3(0f, 0.45f, 0f), new Vector3(1.3f, 0.45f, 1.3f), stone, keepCollider: true);
            GameObjectUtility.SetStaticEditorFlags(plinth, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            var cap = EditorAssetUtility.CreatePart("Cap", PrimitiveType.Cylinder, altar, new Vector3(0f, 0.95f, 0f), new Vector3(1.6f, 0.06f, 1.6f), stone, keepCollider: false);
            GameObjectUtility.SetStaticEditorFlags(cap, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);

            var heart = new GameObject("Gölge Kalbi").transform;
            heart.SetParent(altar, false);
            heart.localPosition = new Vector3(0f, 2.1f, 0f);
            var heartMat = Mat("M_Dungeon_ShadowHeart", new Color(0.12f, 0.02f, 0.2f), k_ShadowGlow * k_HeartGlow, 0f, 0.95f);
            if (model != null)
            {
                var core = Crystal(model, "Crystal_Crown_Tall");
                var top = Crystal(model, "Crystal_Crown_Tall");
                foreach (var (go, height, flip) in new[] { (core, 1.1f, false), (top, 0.8f, true) })
                {
                    if (go == null)
                        continue;
                    if (flip)
                        go.transform.rotation = Quaternion.Euler(180f, 45f, 0f) * go.transform.rotation;   // a double point: one up, one down
                    var b = WorldBounds(go);
                    if (b.size.y > 0.001f)
                        go.transform.localScale *= height / b.size.y;
                    b = WorldBounds(go);
                    var anchorY = flip ? b.max.y : b.min.y;
                    go.transform.position += heart.position - new Vector3(b.center.x, anchorY, b.center.z);
                    go.transform.SetParent(heart, true);
                    SetMaterial(go, heartMat);
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                        r.shadowCastingMode = ShadowCastingMode.Off;
                }
                // Shards stand around the altar like a crown.
                var shardMat = Mat("M_Dungeon_ShadowCrystal", new Color(0.1f, 0.03f, 0.17f), k_ShadowGlow * k_CrystalGlow, 0f, 0.92f);
                for (var i = 0; i < 6; ++i)
                {
                    var a = i * Mathf.PI * 2f / 6f;
                    AddCluster(altar, model, shardMat, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.45f, 0.55f);
                }
            }
            else
                EditorAssetUtility.CreatePart("Heart", PrimitiveType.Sphere, heart, Vector3.zero, Vector3.one * 0.8f, heartMat, keepCollider: false);

            var light = new GameObject("Heart Light").AddComponent<Light>();
            light.transform.SetParent(heart, false);
            light.type = LightType.Point;
            light.color = k_ShadowGlow;
            light.intensity = 2.2f;
            light.range = 11f;
            light.lightmapBakeType = LightmapBakeType.Realtime;   // it goes out when the heart breaks
            light.shadows = LightShadows.None;
            return (heart, light);
        }

        /// <summary>Warm light falls down the ladder shaft from the village: the way out reads as daylight.</summary>
        static void AddExitLight(Transform lights)
        {
            var c = CellPoint(k_ExitTo, 0f, -0.3f);
            var light = new GameObject("Daylight From Above").AddComponent<Light>();
            light.transform.SetParent(lights, false);
            light.transform.SetPositionAndRotation(c + Vector3.up * (s_Kit.Height - 0.3f), Quaternion.Euler(90f, 0f, 0f));
            light.type = LightType.Spot;
            light.spotAngle = 80f;
            light.color = new Color(1f, 0.9f, 0.72f);
            light.intensity = 4f;
            light.range = s_Kit.Height + 4f;
            light.lightmapBakeType = LightmapBakeType.Baked;
            light.shadows = LightShadows.Soft;

            var glow = Mat("M_Dungeon_Daylight", new Color(1f, 0.92f, 0.75f), new Color(1f, 0.88f, 0.65f) * 2.2f, 0f, 0f);
            var hole = EditorAssetUtility.CreatePart("Daylight Shaft", PrimitiveType.Quad, lights, c + Vector3.up * (s_Kit.Height - 0.05f),
                new Vector3(1.6f, 1.6f, 1f), glow, keepCollider: false, localRotation: Quaternion.Euler(-90f, 0f, 0f));
            hole.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void AddLightProbes(Transform root)
        {
            var group = new GameObject("Light Probes").AddComponent<LightProbeGroup>();
            group.transform.SetParent(root, false);
            var positions = new List<Vector3>();
            var q = s_Kit.Cell * 0.25f;
            foreach (var cell in s_Cells.Keys)
            {
                var center = CellCenter(cell);
                foreach (var y in new[] { 0.6f, 2f, 4f })
                    foreach (var dx in new[] { -q, q })
                        foreach (var dz in new[] { -q, q })
                            positions.Add(center + new Vector3(dx, y, dz));
            }
            group.probePositions = positions.ToArray();
        }

        // ------------------------------------------------------------------ the way out
        /// <summary>
        /// Warm glowing motes along <see cref="k_ExitPath"/>, each over a faint rune disc on the floor, hidden until the heart
        /// breaks (<see cref="LightTrail"/>). Unlit and without lights or colliders: cheap on Quest, and the NavMesh and the
        /// bake ignore them.
        /// </summary>
        static LightTrail BuildExitTrail(Transform root)
        {
            var trailRoot = new GameObject("Exit Light Trail");
            trailRoot.transform.SetParent(root, false);
            var orb = UnlitMat("M_Dungeon_TrailMote", k_TrailGlow);
            var rune = UnlitMat("M_Dungeon_TrailRune", k_TrailGlow * 0.55f);

            var points = TrailPoints();
            var motes = new List<Transform>(points.Count);
            var marks = new List<Transform>(points.Count);
            for (var i = 0; i < points.Count; ++i)
            {
                var mote = EditorAssetUtility.CreatePart($"Mote {i + 1}", PrimitiveType.Sphere, trailRoot.transform,
                    points[i] + Vector3.up * k_MoteHeight, Vector3.one * 0.09f, orb, keepCollider: false);
                var mark = EditorAssetUtility.CreatePart($"Rune {i + 1}", PrimitiveType.Cylinder, trailRoot.transform,
                    points[i] + Vector3.up * 0.012f, new Vector3(0.32f, 0.004f, 0.32f), rune, keepCollider: false);
                foreach (var r in new[] { mote.GetComponent<Renderer>(), mark.GetComponent<Renderer>() })
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                motes.Add(mote.transform);
                marks.Add(mark.transform);
            }

            var trail = trailRoot.AddComponent<LightTrail>();
            var so = new SerializedObject(trail);
            SetObjects(so.FindProperty("m_Motes"), motes);
            SetObjects(so.FindProperty("m_Marks"), marks);
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[Dungeon] Exit light trail: {motes.Count} motes from the heart's hall to the exit gate.");
            return trail;
        }

        /// <summary>Points every <see cref="k_TrailSpacing"/> m along the exit path, its corners rounded off.</summary>
        static List<Vector3> TrailPoints()
        {
            var corners = new List<Vector3>();
            for (var i = 0; i < k_ExitPath.Length; ++i)
            {
                var cell = k_ExitPath[i];
                if (!s_Cells.ContainsKey(cell))
                    Debug.LogWarning($"[Dungeon] Exit path cell {cell} is not part of the mine: the light trail crosses a wall there.");
                else if (i > 0 && (cell - k_ExitPath[i - 1]).sqrMagnitude != 1)
                    Debug.LogWarning($"[Dungeon] Exit path jumps from {k_ExitPath[i - 1]} to {cell}: the cells must be neighbours.");
                corners.Add(CellCenter(cell));
            }
            // Start beside Grukk's spot, end inside the ladder room behind the exit gate.
            corners[corners.Count - 1] = CellPoint(k_ExitTo, 0f, 0.15f);

            // One Chaikin pass cuts the right-angle corners into gentle bends.
            var smooth = new List<Vector3> { corners[0] };
            for (var i = 0; i < corners.Count - 1; ++i)
            {
                smooth.Add(Vector3.Lerp(corners[i], corners[i + 1], 0.25f));
                smooth.Add(Vector3.Lerp(corners[i], corners[i + 1], 0.75f));
            }
            smooth.Add(corners[corners.Count - 1]);

            var points = new List<Vector3> { smooth[0] };
            var carried = 0f;
            for (var i = 0; i < smooth.Count - 1; ++i)
            {
                var a = smooth[i];
                var b = smooth[i + 1];
                var length = Vector3.Distance(a, b);
                var d = k_TrailSpacing - carried;
                for (; d <= length; d += k_TrailSpacing)
                    points.Add(Vector3.Lerp(a, b, d / length));
                carried = length - (d - k_TrailSpacing);
            }
            return points;
        }

        static void SetObjects(SerializedProperty array, IReadOnlyList<Transform> values)
        {
            array.arraySize = values.Count;
            for (var i = 0; i < values.Count; ++i)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        /// <summary>A URP Unlit material under Data/Materials/Dungeon (always bright, fogged, GPU-instanced), updated every run.</summary>
        static Material UnlitMat(string name, Color color)
        {
            var path = $"{k_MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                EditorAssetUtility.EnsureFolder(k_MaterialFolder);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
                mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ player and exit
        static SpawnPoint PlacePlayer(Transform root)
        {
            var spawnPos = CellPoint(k_ExitFrom, 0f, -0.12f);
            var spawn = new GameObject("Spawn " + StoryPassBuilder.DungeonEntrySpawn).AddComponent<SpawnPoint>();
            spawn.transform.SetParent(root, false);
            spawn.transform.SetPositionAndRotation(spawnPos, Quaternion.identity);
            var so = new SerializedObject(spawn);
            so.FindProperty("m_Id").stringValue = StoryPassBuilder.DungeonEntrySpawn;
            so.ApplyModifiedPropertiesWithoutUndo();

            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            if (origin != null)
            {
                origin.transform.SetPositionAndRotation(spawnPos, Quaternion.identity);
                EditorUtility.SetDirty(origin.transform);
            }
            else
                Debug.LogWarning("[Dungeon] No XR Origin in the scene: copy the player rig from WolfArena.");
            return spawn;
        }

        static (SceneTransitionDoor, TMP_Text) BuildExit(Transform root, Edge edge, TMP_FontAsset font)
        {
            // The trigger fills the ladder room beyond the exit gate: walk through the open gate to climb back to the village.
            var go = new GameObject("Köy Yolu");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(CellCenter(k_ExitTo) + Vector3.up * 1.5f, Quaternion.identity);
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(s_Kit.Cell * 0.7f, 3f, s_Kit.Cell * 0.7f);
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            var door = go.AddComponent<SceneTransitionDoor>();
            var so = new SerializedObject(door);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LightSouls/Prefabs/World/TransitionDoor.prefab");
            var templateDoor = template != null ? template.GetComponent<SceneTransitionDoor>() : null;
            if (templateDoor != null)
                so.CopyFromSerializedProperty(new SerializedObject(templateDoor).FindProperty("m_Fade"));
            so.FindProperty("m_TargetScene").stringValue = "AnaScene";
            so.FindProperty("m_SpawnPointId").stringValue = StoryPassBuilder.FromDungeonSpawn;
            so.FindProperty("m_RequireOpen").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The sign over the exit, read from inside the mine.
            var sign = new GameObject("Exit Sign").AddComponent<TextMeshPro>();
            sign.transform.SetParent(root, false);
            sign.transform.SetPositionAndRotation(edge.Mid + edge.Inward * (s_Kit.Thickness * 0.5f + 0.06f) + Vector3.up * 3.9f, Quaternion.LookRotation(-edge.Inward));
            sign.text = "Çıkış\n<size=60%>Kapalı · Gölge Kalbi'ni kır</size>";
            if (font != null)
                sign.font = font;
            sign.fontSize = 2.2f;
            sign.enableAutoSizing = true;
            sign.fontSizeMin = 0.6f;
            sign.fontSizeMax = 2.2f;
            sign.alignment = TextAlignmentOptions.Center;
            sign.color = new Color(1f, 0.85f, 0.6f);
            sign.rectTransform.sizeDelta = new Vector2(3f, 1f);
            return (door, sign);
        }

        // ------------------------------------------------------------------ goblins and Grukk
        static List<(EnemyAI Goblin, int Room)> PlaceGoblins(Transform root)
        {
            var brute = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionFolder}/Minion_Brute_Red.prefab");
            var caster = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionFolder}/Minion_Caster_Red.prefab");
            var crystal = Mat("M_Dungeon_ShadowCrystal", new Color(0.1f, 0.03f, 0.17f), k_ShadowGlow * k_CrystalGlow, 0f, 0.92f);
            var parent = new GameObject("Goblins").transform;
            parent.SetParent(root, false);

            // Facing the way the player comes from (-Z, or -X in the passage). Melee brutes stand in front of every crystal
            // thrower; when a thrower sees the player, the brutes around it charge (DungeonProgress).
            var spots = new (GameObject Prefab, Vector2Int Cell, float U, float V, float Yaw)[]
            {
                (brute, new Vector2Int(-1, 4), 0.1f, 0.1f, 160f),
                (brute, new Vector2Int(1, 4), -0.1f, 0.1f, 200f),
                (caster, new Vector2Int(0, 4), 0f, 0.3f, 180f),
                (brute, new Vector2Int(0, 4), 0f, 0f, 180f),            // a brute guards the hall's thrower from the front
                (brute, new Vector2Int(3, 6), 0.1f, 0f, 270f),
                (brute, new Vector2Int(3, 8), 0.1f, 0f, 180f),
                (brute, new Vector2Int(4, 8), -0.1f, -0.1f, 180f),
                (caster, new Vector2Int(3, 8), 0.2f, 0.35f, 180f),
                (caster, new Vector2Int(4, 8), 0.25f, 0.35f, 200f),
            };
            var list = new List<(EnemyAI Goblin, int Room)>();
            foreach (var (prefab, cell, u, v, yaw) in spots)
            {
                if (prefab == null)
                    continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetPositionAndRotation(CellPoint(cell, u, v), Quaternion.Euler(0f, yaw, 0f));
                go.name = (prefab == brute ? "Taş Goblin" : "Kristal Goblin") + $" {list.Count + 1}";
                SwapCrystals(go, crystal);
                go.SetActive(false);   // woken by DungeonProgress after the preparation
                list.Add((go.GetComponent<EnemyAI>(), RoomOf(cell)));
            }
            return list;
        }

        static void SwapCrystals(GameObject go, Material crystal)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < mats.Length; ++i)
                {
                    if (mats[i] != null && mats[i].name.StartsWith("M_Minion_Crystal"))
                    {
                        mats[i] = crystal;
                        changed = true;
                    }
                }
                if (changed)
                    r.sharedMaterials = mats;
            }
        }

        /// <summary>Grukk, the goblin chief fused with the Shadow Heart: a giant crystal-bound stone brute that hurls shards.</summary>
        static BossAI BuildBoss(Transform root, TMP_FontAsset font)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionFolder}/Minion_Brute_Red.prefab");
            var projectile = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionFolder}/MinionProjectile_Red.prefab");
            var boss = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            PrefabUtility.UnpackPrefabInstance(boss, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            boss.name = "Grukk";
            boss.transform.SetPositionAndRotation(CellPoint(k_HallCenter, 0f, 0.3f), Quaternion.Euler(0f, 180f, 0f));
            foreach (var old in boss.GetComponents<MonoBehaviour>())
                if (old is EnemyAI || old is ProjectileAttack)
                    Object.DestroyImmediate(old);

            var model = boss.transform.Find("Model");
            const float height = 2.8f;
            if (model != null && RendererBoundsUtility.TryGetBounds(boss.transform, model, out var b) && b.size.y > 0.01f)
                model.localScale *= height / b.size.y;
            SwapCrystals(boss, Mat("M_Dungeon_ShadowHeart", new Color(0.12f, 0.02f, 0.2f), k_ShadowGlow * k_HeartGlow, 0f, 0.95f));

            var capsule = boss.GetComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
            capsule.height = height;
            capsule.radius = 0.75f;
            var agent = boss.GetComponent<NavMeshAgent>();
            agent.radius = 0.8f;
            agent.height = height;
            agent.speed = 2.3f;
            agent.angularSpeed = 240f;
            agent.acceleration = 8f;

            var spawn = new GameObject("Shard Spawn").transform;
            spawn.SetParent(boss.transform, false);
            spawn.localPosition = new Vector3(0.4f, height * 0.7f, 0.9f);

            var animator = boss.GetComponentInChildren<Animator>();
            var ai = boss.AddComponent<BossAI>();
            var so = new SerializedObject(ai);
            so.FindProperty("agent").objectReferenceValue = agent;
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("projectileSpawnPoint").objectReferenceValue = spawn;
            so.FindProperty("rangedProjectilePrefab").objectReferenceValue = projectile != null ? projectile.GetComponent<BossProjectile>() : null;
            // The minion controller has one attack: both of Grukk's attacks play it.
            so.FindProperty("movingBool").stringValue = "IsMoving";
            so.FindProperty("meleeAttackTrigger").stringValue = "Attack";
            so.FindProperty("rangedAttackTrigger").stringValue = "Attack";
            so.FindProperty("deathTrigger").stringValue = "Die";
            so.FindProperty("maxHealth").floatValue = 320f;
            so.FindProperty("meleeRange").floatValue = 2.9f;
            so.FindProperty("meleeDamage").floatValue = 16f;
            so.FindProperty("meleeCooldown").floatValue = 2.4f;
            so.FindProperty("rangedRange").floatValue = 11f;
            so.FindProperty("rangedDamage").floatValue = 9f;
            so.FindProperty("rangedSpeed").floatValue = 8f;
            so.FindProperty("rangedCooldown").floatValue = 3.2f;
            so.FindProperty("telegraphDuration").floatValue = 0.9f;   // Usta's tip: he stops before he strikes
            so.ApplyModifiedPropertiesWithoutUndo();

            BuildNameplate(boss.transform, ai, font, height + 0.5f);
            boss.SetActive(false);   // woken when the player steps into the hall
            return ai;
        }

        static void BuildNameplate(Transform boss, BossAI ai, TMP_FontAsset font, float height)
        {
            var plate = new GameObject("Nameplate").transform;
            plate.SetParent(boss, false);
            plate.localPosition = new Vector3(0f, height, 0f);

            var label = new GameObject("Name").AddComponent<TextMeshPro>();
            label.transform.SetParent(plate, false);
            label.text = "Grukk\n<size=55%>Gölge Kalbi'nin Bekçisi</size>";
            if (font != null)
                label.font = font;
            label.fontSize = 3f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.85f, 0.6f, 1f);
            label.rectTransform.sizeDelta = new Vector2(3.5f, 1f);

            var back = EditorAssetUtility.CreatePart("Bar Back", PrimitiveType.Cube, plate, new Vector3(0f, -0.5f, 0.01f),
                new Vector3(1.65f, 0.14f, 0.02f), EditorAssetUtility.GetOrCreateMaterial("M_Story_BarBack", new Color(0.08f, 0.08f, 0.08f)), keepCollider: false);
            back.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var pivot = EditorAssetUtility.CreateEmpty("Fill Pivot", plate, new Vector3(-0.8f, -0.5f, 0f));
            pivot.localScale = new Vector3(1.6f, 1f, 1f);
            var fill = EditorAssetUtility.CreatePart("Fill", PrimitiveType.Cube, pivot, new Vector3(0.5f, 0f, 0f), new Vector3(1f, 0.1f, 0.02f),
                Mat("M_Dungeon_BossBar", new Color(0.5f, 0.15f, 0.85f), new Color(0.5f, 0.15f, 0.85f), 0f, 0.3f), keepCollider: false);
            fill.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var nameplate = plate.gameObject.AddComponent<BossNameplate>();
            var so = new SerializedObject(nameplate);
            so.FindProperty("m_Boss").objectReferenceValue = ai;
            so.FindProperty("m_Fill").objectReferenceValue = pivot;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ materials
        /// <summary>A URP Lit material under Data/Materials/Dungeon, updated every run.</summary>
        static Material Mat(string name, Color baseColor, Color emission, float metallic, float smoothness)
        {
            var path = $"{k_MaterialFolder}/{name}.mat";
            var mat = EditorAssetUtility.GetOrCreateLitMaterial(path, baseColor);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetMaterial(GameObject go, Material mat)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
        }
    }
}
