using System.Linq;
using LightSouls.Potions;
using LightSouls.Quest;
using LightSouls.Spells;
using LightSouls.UI;
using LightSouls.World;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Puts the workshop's gameplay objects into the Hub courtyard (built by LightSouls/World/Build Hub Courtyard) in
    /// the order the player uses them:
    ///   arrival by the south wall → Bilge Usta ahead on the left, quest board on the right → armory rack against the
    ///   west wall → straw training dummy in the north-east. The gate back to the village is in the south wall behind the arrival.
    /// The courtyard's size is read from "Workshop Floor" (the courtyard builder fits it to the walls), so this follows
    /// the courtyard if it changes. Only gameplay objects are moved; the courtyard itself is not touched.
    /// Everything this adds lives under Story_WorkshopDecor (or Story_* children) and is rebuilt on every run.
    /// </summary>
    public static class WorkshopRoomBuilder
    {
        const string k_DecorRoot = "Story_WorkshopDecor";

        /// <summary>The village SpawnPoint in front of Usta's courtyard door (built by StoryPassBuilder).</summary>
        public const string CourtyardReturnSpawn = "village-from-avlu";
        const string k_Tex = "Assets/ThirdParty/Environments/SunTemple/Content/Textures/";
        const string k_PotionPrefabs = "Assets/LightSouls/Prefabs/Potions/";
        static readonly string[] s_PotionPrefabNames = { "HealthPotion", "ManaPotion" };
        const string k_PotionSign = "PotionShelfInstructions";
        const float k_ShelfTop = 0.86f;

        static Material s_Beam, s_Board, s_Frame, s_Rug, s_Gold, s_Straw, s_Sack, s_Rope;

        /// <summary>Courtyard frame: centre on the floor and half its width (it is square).</summary>
        struct Yard
        {
            public Vector3 Center;
            public float Half;

            public Vector3 At(float x, float z) => Center + new Vector3(x, 0f, z);
            public Vector3 Spawn => At(0f, -(Half - 2.6f));
        }

        [MenuItem("LightSouls/Story/1b · Workshop Layout (Hub)")]
        static void BuildMenu()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/LightSouls/Scenes/Hub.unity");
            var giver = Object.FindFirstObjectByType<HubQuestGiver>(FindObjectsInactive.Include);
            var usta = giver != null ? new SerializedObject(giver).FindProperty("m_Dialogue").objectReferenceValue as Component : null;
            Build(usta != null ? usta.transform : null);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        /// <summary>
        /// Only the potions: adds the health and mana potions (and their instruction board) to the Hub if they are
        /// missing and stands them on the armory rack, right of the "İlk Sınav" quest scroll. Nothing else is moved.
        /// </summary>
        [MenuItem("LightSouls/Story/1c · Potions on Workshop Rack (Hub)")]
        static void PotionsMenu()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/LightSouls/Scenes/Hub.unity");
            var rack = GameObject.Find("Equipment Rack");
            if (rack == null)
            {
                Debug.LogError("[Story] 'Equipment Rack' not found in the Hub: run 1b · Workshop Layout first.");
                return;
            }
            CreateMaterials();
            PlacePotions(rack.transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Lays the workshop out in the open Hub scene. Does not save.</summary>
        public static void Build(Transform usta)
        {
            CreateMaterials();
            foreach (var root in UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == k_DecorRoot || root.name == "Story_WorkshopRoom" || root.name == "WorkshopWalls")
                    Object.DestroyImmediate(root);   // our earlier closed room and the old open shell

            var floor = GameObject.Find("Workshop Floor");
            if (floor == null)
            {
                Debug.LogError("[Story] 'Workshop Floor' not found in the Hub: run LightSouls/World/Build Hub Courtyard first.");
                return;
            }
            // A Unity plane is 10 m wide; the courtyard builder scales it to the courtyard.
            var yard = new Yard { Center = floor.transform.position, Half = floor.transform.localScale.x * 5f };
            if (GameObject.Find("Environment") == null)
                Debug.LogWarning("[Story] The Hub has no courtyard yet (LightSouls/World/Build Hub Courtyard). Laying out on the floor anyway.");

            var decor = new GameObject(k_DecorRoot).transform;
            PlaceArrival(yard);
            PlaceUsta(yard, usta, decor);
            PlaceQuestBoard(yard);
            PlaceArmory(yard);
            PlaceTraining(yard, decor);
            PlaceDoor(yard);
            Debug.Log($"[Story] Workshop laid out in the {yard.Half * 2f:0.#} m courtyard: Usta → armory (west) → dummy (north-east) → village gate (south).");
        }

        // ------------------------------------------------------------------ placement
        static void PlaceArrival(Yard yard)
        {
            var spawn = Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s.Id == "hub-entry");
            if (spawn != null)
                spawn.transform.SetPositionAndRotation(yard.Spawn, Quaternion.identity);
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            if (origin != null)
                origin.transform.SetPositionAndRotation(yard.Spawn, Quaternion.identity);
        }

        static void PlaceUsta(Yard yard, Transform usta, Transform decor)
        {
            if (usta == null)
            {
                Debug.LogWarning("[Story] Bilge Usta not found: not moved.");
                return;
            }
            // 2.6 m ahead of the arrival spot, a little to the left. The NPC's readable side is its local -Z.
            var spot = yard.Spawn + new Vector3(-1.4f, 0f, 2.6f);
            var pos = new Vector3(spot.x, usta.position.y, spot.z);
            var facing = Flat(pos - yard.Spawn);
            usta.SetPositionAndRotation(pos, Quaternion.LookRotation(facing));

            var rug = EditorAssetUtility.CreatePart("Usta Rug", PrimitiveType.Cube, decor,
                new Vector3(spot.x, yard.Center.y + 0.006f, spot.z) + facing * 0.6f, new Vector3(2.2f, 0.012f, 1.6f), s_Rug,
                keepCollider: false, Quaternion.LookRotation(facing));
            rug.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void PlaceQuestBoard(Yard yard)
        {
            var board = Object.FindFirstObjectByType<HubQuestBoard>(FindObjectsInactive.Include);
            if (board == null)
                return;
            var pos = yard.Spawn + new Vector3(1.7f, 1.5f, 2.1f);
            board.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Flat(pos - yard.Spawn)));
            var text = board.GetComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(1.3f, 0.7f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.5f;
            text.fontSizeMax = 1.4f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.93f, 0.8f);
            EditorUtility.SetDirty(text);
            AddBacking(board.transform, new Vector2(1.45f, 0.85f), 1.5f);
        }

        static void PlaceArmory(Yard yard)
        {
            var rack = GameObject.Find("Equipment Rack");
            if (rack == null)
            {
                Debug.LogWarning("[Story] 'Equipment Rack' not found: armory not moved.");
                return;
            }

            // Against the west wall, between the courtyard's bucket and crates, front (local -Z) toward the courtyard.
            var r = rack.transform;
            r.SetPositionAndRotation(yard.At(-yard.Half + 0.6f, 0.45f), Quaternion.Euler(0f, -90f, 0f));

            // A wider shelf (2 m), so nothing has to overlap: overlapping rigidbodies push each other off the rack.
            const float shelfTop = k_ShelfTop;
            var shelf = r.Find("Rack Shelf");
            if (shelf != null)
                shelf.localScale = new Vector3(2f, shelf.localScale.y, shelf.localScale.z);
            var supports = r.Cast<Transform>().Where(c => c.name == "Support").OrderBy(c => c.localPosition.x).ToArray();
            for (var i = 0; i < supports.Length; i++)
                supports[i].localPosition = new Vector3(i == 0 ? -0.85f : 0.85f, supports[i].localPosition.y, supports[i].localPosition.z);

            // Every item lies flat on its own spot (rack space: x along the shelf, -1 … 1; z -0.325 … 0.325, -z = front edge).
            // Staff (ruby staff): grip at the pivot, shaft along its local Z (butt -0.33 … crystal top 0.64); along the front
            // edge, x -0.88 … 0.09, the crystal (0.082 m wide each side) z -0.317 … -0.153. It rests like a real staff on
            // its butt (shaft box 0.025 m) and its head (crystal box 0.082 m, from z 0.442), so it lies tilted 4.2°,
            // crystal end up, the grip 0.049 m above the shelf.
            var staff = Place(r, "QuestStaff", new Vector3(-0.55f, shelfTop + 0.05f, -0.235f),
                Quaternion.Euler(0f, 0f, 4.2f) * Quaternion.Euler(0f, 90f, 0f));
            // Sword (saber): grip at the pivot, blade along local Y (pommel -0.071 … point 0.864); flat, blade face up, on
            // the back-left (x -0.90 … 0.03, guard z 0.08 … 0.21). It rests level on its grip capsule and its solid guard
            // (both 0.02 m below the centre line), the grip 0.021 m above the shelf.
            var sword = Place(r, "QuestSword", new Vector3(-0.83f, shelfTop + 0.021f, 0.15f),
                Quaternion.LookRotation(Vector3.up, Vector3.right));
            // Scroll: the sheet (0.3 × 0.4 m) hangs below the handle; laid flat, text up, readable from the front. Its
            // front edge (z -0.165) stays clear of the staff.
            var scroll = Object.FindFirstObjectByType<QuestScroll>(FindObjectsInactive.Include);
            if (scroll != null)
                SetLocalPose(r, scroll.transform.root, new Vector3(0.3f, shelfTop + 0.017f, 0.25f), Quaternion.Euler(90f, 0f, 0f));
            PlacePotions(r);

            // Anchors follow the items, in case anything snaps gear back to them.
            if (staff != null && r.Find("Staff Anchor") is Transform sa)
                sa.SetPositionAndRotation(staff.position, staff.rotation);
            if (sword != null && r.Find("Sword Anchor") is Transform wa)
                wa.SetPositionAndRotation(sword.position, sword.rotation);
        }

        /// <summary>
        /// Adds the potions and their instruction board to the scene if missing, then stands the potions upright
        /// (pivot at the bottom) in the free space right of the quest scroll (scroll: rack x 0.12 … 0.48; potions at
        /// x 0.78, one behind the other) with the board above them against the wall.
        /// </summary>
        static void PlacePotions(Transform rack)
        {
            EnsurePotionsInScene();

            var potions = Object.FindObjectsByType<PotionBottle>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(p => p.transform.root).Distinct().OrderBy(p => p.name).ToArray();
            for (var i = 0; i < potions.Length; i++)
                SetLocalPose(rack, potions[i], new Vector3(0.78f, k_ShelfTop + 0.002f, -0.15f + 0.3f * i), Quaternion.identity);

            var sign = GameObject.Find(k_PotionSign);
            if (sign != null)
            {
                SetLocalPose(rack, sign.transform, new Vector3(0.55f, 1.32f, 0.5f), Quaternion.identity);
                AddBacking(sign.transform, new Vector2(1.45f, 0.56f), 0f);
            }
            Debug.Log($"[Story] {potions.Length} potion(s) placed on the armory rack, right of the quest scroll.");
        }

        static void EnsurePotionsInScene()
        {
            var present = Object.FindObjectsByType<PotionBottle>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(p => p.Definition != null ? p.Definition.name : p.transform.root.name).ToList();
            foreach (var name in s_PotionPrefabNames)
                if (!present.Contains(name))
                    InstantiatePrefab(k_PotionPrefabs + name + ".prefab");
            if (GameObject.Find(k_PotionSign) == null)
                InstantiatePrefab(k_PotionPrefabs + k_PotionSign + ".prefab");
        }

        static void InstantiatePrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Story] Prefab '{path}' not found: not added.");
                return;
            }
            PrefabUtility.InstantiatePrefab(prefab, UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        }

        static void PlaceTraining(Yard yard, Transform decor)
        {
            // Dummy in the north-east, facing west toward the casting ring; the rune plaque stands beside it.
            var dummySpot = yard.At(yard.Half - 2.8f, yard.Half - 3f);
            var castSpot = yard.At(0.8f, yard.Half - 3f);

            var target = Object.FindFirstObjectByType<TrainingTarget>(FindObjectsInactive.Include);
            if (target != null)
            {
                var root = target.transform.root;
                root.SetPositionAndRotation(dummySpot, Quaternion.Euler(0f, 90f, 0f));   // its face is local -Z → faces -X
                BuildScarecrow(root);
            }

            var rune = GameObject.Find("Rune Instructions");
            if (rune != null)
            {
                var pos = yard.At(yard.Half - 2.8f, yard.Half - 5f) + Vector3.up * 1.6f;
                rune.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Flat(pos - castSpot)));
                var text = rune.GetComponent<TextMeshPro>();
                if (text != null)
                {
                    text.rectTransform.sizeDelta = new Vector2(1.7f, 0.9f);
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 0.5f;
                    text.fontSizeMax = 1.3f;
                    text.color = new Color(1f, 0.93f, 0.8f);
                    EditorUtility.SetDirty(text);
                }
                AddBacking(rune.transform, new Vector2(1.85f, 1.05f), 1.6f);
            }

            // A glowing ring on the floor: "stand here and cast at the dummy".
            var ring = EditorAssetUtility.CreatePart("Cast Spot", PrimitiveType.Cylinder, decor,
                castSpot + Vector3.up * 0.006f, new Vector3(0.9f, 0.004f, 0.9f), s_Gold, keepCollider: false);
            ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void PlaceDoor(Yard yard)
        {
            // The courtyard's only gate leads back out to the village (the forest is reached from the village's forest gate).
            var door = Object.FindObjectsByType<SceneTransitionDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(d => d.TargetScene == "WolfArena" || d.TargetScene == "AnaScene");
            if (door == null)
            {
                Debug.LogWarning("[Story] Courtyard gate (SceneTransitionDoor) not found: not moved.");
                return;
            }
            var doorSo = new SerializedObject(door);
            doorSo.FindProperty("m_TargetScene").stringValue = "AnaScene";
            doorSo.FindProperty("m_SpawnPointId").stringValue = CourtyardReturnSpawn;
            doorSo.FindProperty("m_RequireOpen").boolValue = false;   // always open: walk in to leave
            doorSo.ApplyModifiedPropertiesWithoutUndo();
            door.gameObject.name = "Avlu Kapısı (Köye)";

            // Against the south wall right behind the arrival spot: you come in through it and leave through it.
            // Its walk-in side (local -Z) faces the courtyard.
            door.transform.SetPositionAndRotation(yard.At(0f, -(yard.Half - 0.15f)), Quaternion.Euler(0f, 180f, 0f));

            var sign = door.transform.Find("Route Sign");
            if (sign != null)
            {
                sign.localPosition = new Vector3(0f, 3.25f, -0.12f);
                sign.localRotation = Quaternion.identity;
                var text = sign.GetComponent<TextMeshPro>();
                if (text != null)
                {
                    text.rectTransform.sizeDelta = new Vector2(2f, 0.32f);
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 0.8f;
                    text.fontSizeMax = 2.2f;
                    text.color = new Color(1f, 0.88f, 0.6f);
                    text.text = "Köye Çıkış";
                    EditorUtility.SetDirty(text);
                }
                AddBacking(sign, new Vector2(2.2f, 0.34f), 0f);
            }
        }

        /// <summary>
        /// Turns the flat target board into a straw training dummy (kukla): post, straw body, sack head and arms,
        /// with the target board (it still flashes green on a hit) shrunk onto its chest.
        /// </summary>
        static void BuildScarecrow(Transform target)
        {
            var old = target.Find("Story_Kukla");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            var support = target.Find("Support");
            if (support != null && support.TryGetComponent<Renderer>(out var supportRenderer))
                supportRenderer.enabled = false;

            const float chest = 1.25f;
            void Face(string name, Vector3 pos, Vector3 scale)
            {
                var part = target.Find(name);
                if (part == null)
                    return;
                part.localPosition = pos;
                part.localScale = scale;
            }
            Face("Board", new Vector3(0f, chest, -0.27f), new Vector3(0.48f, 0.48f, 0.05f));
            Face("Aim Ring", new Vector3(0f, chest, -0.3f), new Vector3(0.36f, 0.012f, 0.36f));
            Face("Bullseye", new Vector3(0f, chest, -0.31f), new Vector3(0.13f, 0.012f, 0.13f));

            var k = new GameObject("Story_Kukla").transform;
            k.SetParent(target, false);
            EditorAssetUtility.CreatePart("Base", PrimitiveType.Cube, k, new Vector3(0f, 0.04f, 0f), new Vector3(0.7f, 0.08f, 0.7f), s_Beam, keepCollider: false);
            EditorAssetUtility.CreatePart("Post", PrimitiveType.Cylinder, k, new Vector3(0f, 0.95f, 0f), new Vector3(0.1f, 0.95f, 0.1f), s_Beam, keepCollider: false);
            EditorAssetUtility.CreatePart("Body", PrimitiveType.Cylinder, k, new Vector3(0f, chest - 0.05f, 0f), new Vector3(0.5f, 0.42f, 0.42f), s_Straw, keepCollider: false);
            EditorAssetUtility.CreatePart("Belt", PrimitiveType.Cylinder, k, new Vector3(0f, chest - 0.42f, 0f), new Vector3(0.53f, 0.035f, 0.45f), s_Rope, keepCollider: false);
            EditorAssetUtility.CreatePart("Neck", PrimitiveType.Cylinder, k, new Vector3(0f, chest + 0.4f, 0f), new Vector3(0.14f, 0.05f, 0.14f), s_Rope, keepCollider: false);
            EditorAssetUtility.CreatePart("Head", PrimitiveType.Sphere, k, new Vector3(0f, chest + 0.62f, 0f), new Vector3(0.36f, 0.4f, 0.34f), s_Sack, keepCollider: false);
            EditorAssetUtility.CreatePart("Eye L", PrimitiveType.Sphere, k, new Vector3(-0.07f, chest + 0.67f, -0.16f), Vector3.one * 0.05f, s_Rope, keepCollider: false);
            EditorAssetUtility.CreatePart("Eye R", PrimitiveType.Sphere, k, new Vector3(0.07f, chest + 0.67f, -0.16f), Vector3.one * 0.05f, s_Rope, keepCollider: false);
            EditorAssetUtility.CreatePart("Arms", PrimitiveType.Cylinder, k, new Vector3(0f, chest + 0.25f, 0f), new Vector3(0.08f, 0.7f, 0.08f), s_Beam, keepCollider: false,
                Quaternion.Euler(0f, 0f, 90f));
            EditorAssetUtility.CreatePart("Straw Hand L", PrimitiveType.Sphere, k, new Vector3(-0.7f, chest + 0.25f, 0f), new Vector3(0.14f, 0.18f, 0.14f), s_Straw, keepCollider: false);
            EditorAssetUtility.CreatePart("Straw Hand R", PrimitiveType.Sphere, k, new Vector3(0.7f, chest + 0.25f, 0f), new Vector3(0.14f, 0.18f, 0.14f), s_Straw, keepCollider: false);

            // Hits anywhere on the body count, not only on the small chest board.
            if (target.TryGetComponent<BoxCollider>(out var box))
            {
                box.center = new Vector3(0f, 1.2f, -0.05f);
                box.size = new Vector3(0.6f, 1.6f, 0.5f);
                EditorUtility.SetDirty(box);
            }
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Dark wooden board (with frame, and a post down to the floor when <paramref name="postTop"/> &gt; 0) behind a text whose readable side is -Z.</summary>
        static void AddBacking(Transform text, Vector2 size, float postTop)
        {
            var old = text.Find("Story_Backing");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Story_Backing").transform;
            root.SetParent(text, false);
            EditorAssetUtility.CreatePart("Board", PrimitiveType.Cube, root, new Vector3(0f, 0f, 0.03f), new Vector3(size.x, size.y, 0.03f), s_Board, keepCollider: false);
            EditorAssetUtility.CreatePart("Frame", PrimitiveType.Cube, root, new Vector3(0f, 0f, 0.05f), new Vector3(size.x + 0.1f, size.y + 0.1f, 0.03f), s_Frame, keepCollider: false);
            if (postTop > 0f)
            {
                var postHeight = postTop - size.y / 2f;
                EditorAssetUtility.CreatePart("Post", PrimitiveType.Cube, root, new Vector3(0f, -size.y / 2f - postHeight / 2f, 0.06f),
                    new Vector3(0.09f, postHeight, 0.09f), s_Frame, keepCollider: true);
                EditorAssetUtility.CreatePart("Foot", PrimitiveType.Cube, root, new Vector3(0f, -postTop + 0.03f, 0.06f),
                    new Vector3(0.5f, 0.06f, 0.4f), s_Frame, keepCollider: false);
            }
        }

        static Transform Place(Transform rack, string name, Vector3 local, Quaternion localRotation)
        {
            var go = GameObject.Find(name);
            if (go == null)
            {
                Debug.LogWarning($"[Story] '{name}' not found in the Hub.");
                return null;
            }
            SetLocalPose(rack, go.transform, local, localRotation);
            return go.transform;
        }

        static void SetLocalPose(Transform space, Transform t, Vector3 local, Quaternion localRotation) =>
            t.SetPositionAndRotation(space.TransformPoint(local), space.rotation * localRotation);

        static void CreateMaterials()
        {
            s_Beam = TexMat("M_Workshop_Beam", "wood_tiling_A.tif", "wood_tiling_N.tiff", new Color(0.48f, 0.32f, 0.2f), 0.25f);
            s_Board = TexMat("M_Workshop_Board", "wood_tiling_A.tif", null, new Color(0.22f, 0.14f, 0.09f), 0.2f);
            s_Frame = TexMat("M_Workshop_Frame", "wood_tiling_A.tif", null, new Color(0.4f, 0.26f, 0.15f), 0.3f);
            s_Rug = TexMat("M_Workshop_Rug", "det_fabric_A.tif", null, new Color(0.55f, 0.12f, 0.1f), 0.05f);
            s_Straw = TexMat("M_Workshop_Straw", "det_fabric_A.tif", null, new Color(0.92f, 0.74f, 0.34f), 0.05f);
            s_Sack = TexMat("M_Workshop_Sack", "det_fabric_A.tif", null, new Color(0.8f, 0.66f, 0.48f), 0.05f);
            s_Rope = TexMat("M_Workshop_Rope", null, null, new Color(0.25f, 0.16f, 0.09f), 0.1f);
            s_Gold = TexMat("M_Workshop_CastSpot", null, null, new Color(0.9f, 0.7f, 0.3f), 0.2f);
            s_Gold.EnableKeyword("_EMISSION");
            s_Gold.SetColor("_EmissionColor", new Color(0.6f, 0.42f, 0.12f));
            EditorUtility.SetDirty(s_Gold);
            AssetDatabase.SaveAssets();
        }

        static Material TexMat(string name, string albedo, string normal, Color tint, float smoothness)
        {
            var mat = EditorAssetUtility.GetOrCreateMaterial(name, tint);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetTexture("_BaseMap", albedo != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(k_Tex + albedo) : null);
            var n = normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(k_Tex + normal) : null;
            mat.SetTexture("_BumpMap", n);
            if (n != null)
                mat.EnableKeyword("_NORMALMAP");
            else
                mat.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
