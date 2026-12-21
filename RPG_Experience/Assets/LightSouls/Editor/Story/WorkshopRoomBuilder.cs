using System.Collections.Generic;
using System.Globalization;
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
    /// Lays out Bilge Usta's workshop (Hub) as one closed room the player walks through in order:
    ///   entry (z = 0) → Usta on the left, quest board on the right → armory rack on the left wall →
    ///   training dummy on the right wall → forest door in the middle of the back wall.
    /// Walls, ceiling and floor all have colliders, so the player cannot leave the room or fall.
    /// Everything it builds lives under Story_WorkshopRoom and is rebuilt on every run; existing gameplay
    /// objects (NPC, rack and gear, potions, dummy, door, texts) are only moved.
    /// </summary>
    public static class WorkshopRoomBuilder
    {
        // Interior of the room: x ∈ [-HalfWidth, HalfWidth], z ∈ [Front, Back], floor at y = 0.
        const float k_HalfWidth = 4f;
        const float k_Front = -2f;
        const float k_Back = 10f;
        const float k_Height = 3.6f;
        const float k_Wall = 0.3f;
        const float k_DoorHalfWidth = 1.1f;
        const float k_DoorHeight = 3.05f;

        const string k_RootName = "Story_WorkshopRoom";
        const string k_MeshFolder = "Assets/LightSouls/Data/Meshes/Workshop";
        const string k_Tex = "Assets/ThirdParty/Environments/SunTemple/Content/Textures/";

        static readonly Vector3 k_Spawn = Vector3.zero;
        static readonly Vector3 k_UstaSpot = new Vector3(-1.2f, 0f, 2.6f);
        static readonly Vector3 k_BoardSpot = new Vector3(1.7f, 1.5f, 2.1f);
        static readonly Vector3 k_RackSpot = new Vector3(-3.45f, 0f, 5.4f);
        static readonly Vector3 k_DummySpot = new Vector3(2.7f, 0f, 7.5f);
        static readonly Vector3 k_RunePlaqueSpot = new Vector3(k_HalfWidth - 0.08f, 1.65f, 5.9f);
        static readonly Vector3 k_CastSpot = new Vector3(-0.2f, 0f, 7.5f);

        static Material s_Plaster, s_Stone, s_Beam, s_Ceiling, s_Floor, s_Board, s_Frame, s_Dark, s_Forest, s_Rug, s_Flame, s_Gold, s_Straw, s_Sack, s_Rope;

        [MenuItem("LightSouls/Story/1b · Workshop Room Layout (Hub)")]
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

        /// <summary>Builds the room in the open Hub scene and moves the workshop's gameplay objects into place. Does not save.</summary>
        public static void Build(Transform usta)
        {
            CreateMaterials();
            EditorAssetUtility.EnsureFolder(k_MeshFolder);

            foreach (var root in UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name == k_RootName || root.name == "WorkshopWalls")
                    Object.DestroyImmediate(root);   // WorkshopWalls = the old open shell without colliders

            var room = new GameObject(k_RootName).transform;
            BuildShell(room);
            BuildForestGlimpse(room);
            BuildTimber(room);
            BuildTorches(room);
            FitFloor();
            SetupLighting();

            PlaceUsta(usta, room);
            PlaceQuestBoard();
            PlaceArmory();
            PlaceTraining(room);
            PlaceDoor();
            BuildDecor(room);

            foreach (var t in room.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = true;
            Debug.Log("[Story] Workshop room built: closed walls and ceiling, Usta → armory → training → forest door.");
        }

        // ------------------------------------------------------------------ shell
        static void BuildShell(Transform room)
        {
            var shell = Child(room, "Shell");
            var depth = k_Back - k_Front;
            var midZ = (k_Front + k_Back) * 0.5f;
            var h = k_Height;

            Box("Wall West", shell, new Vector3(-k_HalfWidth - k_Wall / 2f, h / 2f, midZ), new Vector3(k_Wall, h, depth + 2f * k_Wall), s_Plaster, 2.5f);
            Box("Wall East", shell, new Vector3(k_HalfWidth + k_Wall / 2f, h / 2f, midZ), new Vector3(k_Wall, h, depth + 2f * k_Wall), s_Plaster, 2.5f);
            Box("Wall Front", shell, new Vector3(0f, h / 2f, k_Front - k_Wall / 2f), new Vector3(2f * k_HalfWidth, h, k_Wall), s_Plaster, 2.5f);

            // Back wall with the doorway for the forest door.
            var sideWidth = k_HalfWidth - k_DoorHalfWidth;
            var backZ = k_Back + k_Wall / 2f;
            Box("Wall Back L", shell, new Vector3(-(k_DoorHalfWidth + sideWidth / 2f), h / 2f, backZ), new Vector3(sideWidth, h, k_Wall), s_Plaster, 2.5f);
            Box("Wall Back R", shell, new Vector3(k_DoorHalfWidth + sideWidth / 2f, h / 2f, backZ), new Vector3(sideWidth, h, k_Wall), s_Plaster, 2.5f);
            Box("Wall Back Lintel", shell, new Vector3(0f, (k_DoorHeight + h) / 2f, backZ), new Vector3(2f * k_DoorHalfWidth, h - k_DoorHeight, k_Wall), s_Plaster, 2.5f);

            Box("Ceiling", shell, new Vector3(0f, h + 0.1f, midZ), new Vector3(2f * (k_HalfWidth + k_Wall), 0.2f, depth + 2f * k_Wall), s_Ceiling, 2f);

            // Safety slab just under the floor: catches anything (and anyone) that slips through the floor plane.
            var slab = new GameObject("Safety Floor").transform;
            slab.SetParent(shell, false);
            slab.localPosition = new Vector3(0f, -0.17f, midZ);
            slab.gameObject.AddComponent<BoxCollider>().size = new Vector3(2f * (k_HalfWidth + k_Wall), 0.3f, depth + 2f * k_Wall);

            // Stone skirting along the walls.
            const float skirt = 0.55f, skirtDepth = 0.06f;
            var sy = skirt / 2f;
            Box("Skirting West", shell, new Vector3(-k_HalfWidth + skirtDepth / 2f, sy, midZ), new Vector3(skirtDepth, skirt, depth), s_Stone, 1.2f, collider: false);
            Box("Skirting East", shell, new Vector3(k_HalfWidth - skirtDepth / 2f, sy, midZ), new Vector3(skirtDepth, skirt, depth), s_Stone, 1.2f, collider: false);
            Box("Skirting Front", shell, new Vector3(0f, sy, k_Front + skirtDepth / 2f), new Vector3(2f * k_HalfWidth, skirt, skirtDepth), s_Stone, 1.2f, collider: false);
            Box("Skirting Back L", shell, new Vector3(-(k_DoorHalfWidth + sideWidth / 2f), sy, k_Back - skirtDepth / 2f), new Vector3(sideWidth, skirt, skirtDepth), s_Stone, 1.2f, collider: false);
            Box("Skirting Back R", shell, new Vector3(k_DoorHalfWidth + sideWidth / 2f, sy, k_Back - skirtDepth / 2f), new Vector3(sideWidth, skirt, skirtDepth), s_Stone, 1.2f, collider: false);

            // Timber trim around the doorway.
            Box("Doorway Trim L", shell, new Vector3(-k_DoorHalfWidth, k_DoorHeight / 2f, k_Back - 0.02f), new Vector3(0.18f, k_DoorHeight, 0.16f), s_Beam, 1f, collider: false);
            Box("Doorway Trim R", shell, new Vector3(k_DoorHalfWidth, k_DoorHeight / 2f, k_Back - 0.02f), new Vector3(0.18f, k_DoorHeight, 0.16f), s_Beam, 1f, collider: false);
            Box("Doorway Trim Top", shell, new Vector3(0f, k_DoorHeight + 0.06f, k_Back - 0.02f), new Vector3(2f * k_DoorHalfWidth + 0.36f, 0.18f, 0.16f), s_Beam, 1f, collider: false);
        }

        /// <summary>A short dark passage behind the forest door: when it swings open the player sees cold forest light, not the sky.</summary>
        static void BuildForestGlimpse(Transform room)
        {
            var g = Child(room, "Forest Glimpse");
            const float len = 2.6f, half = k_DoorHalfWidth + 0.4f;
            var z0 = k_Back + k_Wall;
            var mid = z0 + len / 2f;
            Box("Passage Floor", g, new Vector3(0f, -0.1f, mid), new Vector3(2f * half, 0.2f, len), s_Dark, 2f);
            Box("Passage Roof", g, new Vector3(0f, k_DoorHeight + 0.1f, mid), new Vector3(2f * half, 0.2f, len), s_Dark, 2f);
            Box("Passage L", g, new Vector3(-half - 0.1f, k_DoorHeight / 2f, mid), new Vector3(0.2f, k_DoorHeight + 0.4f, len), s_Dark, 2f);
            Box("Passage R", g, new Vector3(half + 0.1f, k_DoorHeight / 2f, mid), new Vector3(0.2f, k_DoorHeight + 0.4f, len), s_Dark, 2f);
            Box("Forest Light", g, new Vector3(0f, k_DoorHeight / 2f, z0 + len), new Vector3(2f * half, k_DoorHeight, 0.1f), s_Forest, 2f);
        }

        static void BuildTimber(Transform room)
        {
            var t = Child(room, "Timber");
            const float post = 0.28f, beam = 0.24f;
            var depth = k_Back - k_Front;
            var midZ = (k_Front + k_Back) * 0.5f;

            // Wall posts every 3 m on both long walls, with ceiling cross beams between them.
            for (var z = k_Front + 0.14f; z <= k_Back; z += 3f)
            {
                var pz = Mathf.Min(z, k_Back - 0.14f);
                Box($"Post W {pz:0.0}", t, new Vector3(-k_HalfWidth + 0.08f, k_Height / 2f, pz), new Vector3(post, k_Height, post), s_Beam, 1.5f, collider: false);
                Box($"Post E {pz:0.0}", t, new Vector3(k_HalfWidth - 0.08f, k_Height / 2f, pz), new Vector3(post, k_Height, post), s_Beam, 1.5f, collider: false);
                if (pz < k_Back - 1f)   // none against the back wall: the forest sign sits there
                    Box($"Cross Beam {pz:0.0}", t, new Vector3(0f, k_Height - beam / 2f, pz), new Vector3(2f * k_HalfWidth, beam, beam), s_Beam, 1.5f, collider: false);
            }
            Box("Wall Plate W", t, new Vector3(-k_HalfWidth + 0.06f, k_Height - 0.1f, midZ), new Vector3(0.2f, 0.2f, depth), s_Beam, 1.5f, collider: false);
            Box("Wall Plate E", t, new Vector3(k_HalfWidth - 0.06f, k_Height - 0.1f, midZ), new Vector3(0.2f, 0.2f, depth), s_Beam, 1.5f, collider: false);
        }

        static void BuildTorches(Transform room)
        {
            var t = Child(room, "Torches");
            foreach (var z in new[] { 0.5f, 3.6f, 9.0f })
            {
                Torch(t, new Vector3(-k_HalfWidth, 2.25f, z), 1f);
                Torch(t, new Vector3(k_HalfWidth, 2.25f, z), -1f);
            }
            // Two torches flanking the forest door.
            Torch(t, new Vector3(-k_DoorHalfWidth - 0.55f, 2.2f, k_Back), 0f);
            Torch(t, new Vector3(k_DoorHalfWidth + 0.55f, 2.2f, k_Back), 0f);
        }

        /// <summary>Wall sconce: bracket, stick and a glowing flame. side = +1 on the west wall, -1 east, 0 back wall.</summary>
        static void Torch(Transform parent, Vector3 wallPoint, float side)
        {
            var into = side == 0f ? Vector3.back : Vector3.right * side;
            var root = new GameObject("Torch").transform;
            root.SetParent(parent, false);
            root.localPosition = wallPoint;
            root.localRotation = Quaternion.LookRotation(into);
            EditorAssetUtility.CreatePart("Bracket", PrimitiveType.Cube, root, new Vector3(0f, 0f, 0.06f), new Vector3(0.08f, 0.2f, 0.12f), s_Frame, keepCollider: false);
            EditorAssetUtility.CreatePart("Stick", PrimitiveType.Cylinder, root, new Vector3(0f, 0.1f, 0.16f), new Vector3(0.05f, 0.18f, 0.05f), s_Beam, keepCollider: false,
                Quaternion.Euler(-20f, 0f, 0f));
            var flame = EditorAssetUtility.CreatePart("Flame", PrimitiveType.Sphere, root, new Vector3(0f, 0.3f, 0.22f), new Vector3(0.1f, 0.16f, 0.1f), s_Flame, keepCollider: false);
            flame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void FitFloor()
        {
            var floor = GameObject.Find("Workshop Floor");
            if (floor == null)
            {
                Debug.LogWarning("[Story] 'Workshop Floor' not found: the room has no teleport floor.");
                return;
            }
            // Unity's plane is 10 × 10 m: make it exactly the room's interior.
            var depth = k_Back - k_Front;
            floor.transform.SetPositionAndRotation(new Vector3(0f, 0f, (k_Front + k_Back) * 0.5f), Quaternion.identity);
            floor.transform.localScale = new Vector3(2f * k_HalfWidth / 10f, 1f, depth / 10f);
            // The plane's UVs span 0..1, so the floor material tiles one plank set per 2.5 m.
            s_Floor.SetTextureScale("_BaseMap", new Vector2(2f * k_HalfWidth / 2.5f, depth / 2.5f));
            EditorUtility.SetDirty(s_Floor);
            floor.GetComponent<Renderer>().sharedMaterial = s_Floor;
            floor.isStatic = true;
        }

        static void SetupLighting()
        {
            // The Quest quality level has additional (point) lights off, so the room is lit by a warm sun without shadows
            // (the ceiling would otherwise black it out) and a warm ambient; the torch flames glow by emission.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.48f, 0.4f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.35f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.18f, 0.14f);
            RenderSettings.fog = false;
            foreach (var light in Object.FindObjectsByType<UnityEngine.Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional)
                    continue;
                light.shadows = LightShadows.None;
                light.color = new Color(1f, 0.88f, 0.72f);
                light.intensity = 0.75f;
                light.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            }
        }

        // ------------------------------------------------------------------ gameplay objects
        static void PlaceUsta(Transform usta, Transform room)
        {
            if (usta == null)
            {
                Debug.LogWarning("[Story] Bilge Usta not found: not moved.");
                return;
            }
            // The NPC's readable side is its local -Z, so +Z points away from the player.
            var pos = new Vector3(k_UstaSpot.x, usta.position.y, k_UstaSpot.z);
            usta.SetPositionAndRotation(pos, Quaternion.LookRotation(Flat(pos - k_Spawn)));

            var facing = Flat(pos - k_Spawn);
            var rugCenter = new Vector3(pos.x, 0.006f, pos.z) + facing * 0.6f;   // under the body, which stands behind the NPC pivot
            var rug = EditorAssetUtility.CreatePart("Usta Rug", PrimitiveType.Cube, Child(room, "Decor"),
                rugCenter, new Vector3(2.2f, 0.012f, 1.6f), s_Rug, keepCollider: false, Quaternion.LookRotation(facing));
            rug.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void PlaceQuestBoard()
        {
            var board = Object.FindFirstObjectByType<HubQuestBoard>(FindObjectsInactive.Include);
            if (board == null)
                return;
            var t = board.transform;
            t.SetPositionAndRotation(k_BoardSpot, Quaternion.LookRotation(Flat(k_BoardSpot - k_Spawn)));
            var text = board.GetComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(1.3f, 0.7f);
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.5f;
            text.fontSizeMax = 1.4f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.93f, 0.8f);
            EditorUtility.SetDirty(text);
            AddBacking(t, new Vector2(1.45f, 0.85f), k_BoardSpot.y);
        }

        static void PlaceArmory()
        {
            var rack = GameObject.Find("Equipment Rack");
            if (rack == null)
            {
                Debug.LogWarning("[Story] 'Equipment Rack' not found: armory not moved.");
                return;
            }

            // Against the west wall, front (local -Z, where the gear is taken from) toward the room.
            var r = rack.transform;
            r.SetPositionAndRotation(k_RackSpot, Quaternion.Euler(0f, -90f, 0f));

            // A wider shelf (2 m), so nothing has to overlap: overlapping rigidbodies push each other off the rack.
            const float shelfTop = 0.86f;
            var shelf = r.Find("Rack Shelf");
            if (shelf != null)
                shelf.localScale = new Vector3(2f, shelf.localScale.y, shelf.localScale.z);
            var supports = r.Cast<Transform>().Where(c => c.name == "Support").OrderBy(c => c.localPosition.x).ToArray();
            for (var i = 0; i < supports.Length; i++)
                supports[i].localPosition = new Vector3(i == 0 ? -0.85f : 0.85f, supports[i].localPosition.y, supports[i].localPosition.z);

            // Every item lies flat on its own spot (rack space: x along the shelf, -z = front edge).
            // Staff: its shaft is local Z (-0.33 … 0.64), laid along the shelf on the front-left.
            var staff = Place(r, "QuestStaff", new Vector3(-0.655f, shelfTop + 0.04f, -0.15f), Quaternion.Euler(0f, 90f, 0f));
            // Sword: handle at the pivot, blade along local Y; laid flat (blade face up) along the shelf on the back-left.
            var sword = Place(r, "QuestSword", new Vector3(-0.9f, shelfTop + 0.027f, 0.15f), Quaternion.LookRotation(Vector3.up, Vector3.right));
            // Scroll: sheet hangs below the handle; laid flat with the text facing up, readable from the front.
            var scroll = Object.FindFirstObjectByType<QuestScroll>(FindObjectsInactive.Include);
            if (scroll != null)
                SetLocalPose(r, scroll.transform.root, new Vector3(0.3f, shelfTop + 0.017f, 0.2f), Quaternion.Euler(90f, 0f, 0f));
            // Potions stand upright (pivot at the bottom) on the right end.
            var potions = Object.FindObjectsByType<PotionBottle>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(p => p.transform.root).Distinct().OrderBy(p => p.name).ToArray();
            for (var i = 0; i < potions.Length; i++)
                SetLocalPose(r, potions[i], new Vector3(0.78f, shelfTop + 0.002f, -0.15f + 0.3f * i), Quaternion.identity);

            // Anchors follow the items, in case anything snaps gear back to them.
            if (staff != null && r.Find("Staff Anchor") is Transform sa)
                sa.SetPositionAndRotation(staff.position, staff.rotation);
            if (sword != null && r.Find("Sword Anchor") is Transform wa)
                wa.SetPositionAndRotation(sword.position, sword.rotation);

            // Potion instructions on a board on the wall above the potions and scroll.
            var sign = GameObject.Find("PotionShelfInstructions");
            if (sign != null)
            {
                SetLocalPose(r, sign.transform, new Vector3(0.55f, 1.32f, 0.5f), Quaternion.identity);
                AddBacking(sign.transform, new Vector2(1.45f, 0.56f), 0f);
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

        static void PlaceTraining(Transform room)
        {
            var target = Object.FindFirstObjectByType<TrainingTarget>(FindObjectsInactive.Include);
            if (target != null)
            {
                var root = target.transform.root;
                // Its face is local -Z: turn it to face the casting ring (-X), out from the east wall where it is easy to see.
                root.SetPositionAndRotation(k_DummySpot, Quaternion.Euler(0f, 90f, 0f));
                BuildScarecrow(root);
            }

            var rune = GameObject.Find("Rune Instructions");
            if (rune != null)
            {
                rune.transform.SetPositionAndRotation(k_RunePlaqueSpot, Quaternion.Euler(0f, 90f, 0f));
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
                AddBacking(rune.transform, new Vector2(1.85f, 1.05f), 0f);
            }

            // A glowing ring on the floor: "stand here and cast at the dummy".
            var ring = EditorAssetUtility.CreatePart("Cast Spot", PrimitiveType.Cylinder, Child(room, "Decor"),
                k_CastSpot + Vector3.up * 0.006f, new Vector3(0.9f, 0.004f, 0.9f), s_Gold, keepCollider: false);
            ring.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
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

        static void PlaceDoor()
        {
            var door = Object.FindObjectsByType<SceneTransitionDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(d => d.TargetScene == "WolfArena");
            if (door == null)
            {
                Debug.LogWarning("[Story] Forest door (target WolfArena) not found: not moved.");
                return;
            }
            // Frame in the middle of the back wall's thickness; its walk-in trigger reaches into the room (-Z).
            door.transform.SetPositionAndRotation(new Vector3(0f, 0f, k_Back + k_Wall / 2f), Quaternion.identity);

            var sign = door.transform.Find("Route Sign");
            if (sign != null)
            {
                sign.localPosition = new Vector3(0f, 3.37f, -k_Wall / 2f - 0.06f);
                sign.localRotation = Quaternion.identity;
                var text = sign.GetComponent<TextMeshPro>();
                if (text != null)
                {
                    text.rectTransform.sizeDelta = new Vector2(2f, 0.32f);
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 0.8f;
                    text.fontSizeMax = 2.2f;
                    text.color = new Color(0.75f, 1f, 0.85f);
                    EditorUtility.SetDirty(text);
                }
                AddBacking(sign, new Vector2(2.2f, 0.34f), 0f);
            }
        }

        static void BuildDecor(Transform room)
        {
            var d = Child(room, "Decor");
            // Crates in the back-left corner and a bench by the front wall: only along the walls, the walkway stays clear.
            Box("Crate A", d, new Vector3(-3.45f, 0.35f, 9.25f), new Vector3(0.7f, 0.7f, 0.7f), s_Beam, 0.7f);
            Box("Crate B", d, new Vector3(-2.65f, 0.3f, 9.4f), new Vector3(0.6f, 0.6f, 0.6f), s_Beam, 0.6f);
            Box("Crate C", d, new Vector3(-3.4f, 0.95f, 9.3f), new Vector3(0.5f, 0.5f, 0.5f), s_Beam, 0.5f);
            Box("Bench Seat", d, new Vector3(2.6f, 0.45f, k_Front + 0.35f), new Vector3(2f, 0.08f, 0.45f), s_Beam, 1f);
            Box("Bench Leg L", d, new Vector3(1.75f, 0.21f, k_Front + 0.35f), new Vector3(0.1f, 0.42f, 0.4f), s_Beam, 1f, collider: false);
            Box("Bench Leg R", d, new Vector3(3.45f, 0.21f, k_Front + 0.35f), new Vector3(0.1f, 0.42f, 0.4f), s_Beam, 1f, collider: false);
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

        static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null)
                return existing;
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>A box whose UVs are in metres / <paramref name="uvScale"/>, so textures keep their size on long walls.</summary>
        static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material material, float uvScale, bool collider = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, uvScale);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider)
                go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        static Mesh BoxMesh(Vector3 size, float uvScale)
        {
            var key = string.Format(CultureInfo.InvariantCulture, "Box_{0:0.###}x{1:0.###}x{2:0.###}_uv{3:0.##}", size.x, size.y, size.z, uvScale);
            var path = $"{k_MeshFolder}/{key}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
                return existing;

            var h = size * 0.5f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void Face(Vector3 n, Vector3 up)
            {
                // Seen from outside (looking along -n), u points right and v up; Unity front faces are clockwise.
                var u = Vector3.Cross(up, -n);
                var c = Vector3.Scale(n, h);
                var hu = Vector3.Scale(u, h);
                var hv = Vector3.Scale(up, h);
                var i = verts.Count;
                foreach (var p in new[] { c - hu - hv, c + hu - hv, c + hu + hv, c - hu + hv })
                {
                    verts.Add(p);
                    uvs.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, up)) / uvScale);
                }
                tris.AddRange(new[] { i, i + 3, i + 2, i, i + 2, i + 1 });
            }

            Face(Vector3.right, Vector3.up);
            Face(Vector3.left, Vector3.up);
            Face(Vector3.forward, Vector3.up);
            Face(Vector3.back, Vector3.up);
            Face(Vector3.up, Vector3.forward);
            Face(Vector3.down, Vector3.forward);

            var mesh = new Mesh { name = key };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void CreateMaterials()
        {
            s_Plaster = TexMat("M_Workshop_Plaster", "plaster_white_A.tif", "plaster_white_N.tiff", new Color(0.93f, 0.86f, 0.74f), 0.1f);
            s_Stone = TexMat("M_Workshop_Stone", "stones_rough_A.tif", "stones_rough_N.tiff", new Color(0.8f, 0.76f, 0.7f), 0.15f);
            s_Beam = TexMat("M_Workshop_Beam", "wood_tiling_A.tif", "wood_tiling_N.tiff", new Color(0.48f, 0.32f, 0.2f), 0.25f);
            s_Ceiling = TexMat("M_Workshop_Ceiling", "wood_tiling_A.tif", "wood_tiling_N.tiff", new Color(0.55f, 0.4f, 0.28f), 0.15f);
            s_Floor = TexMat("M_Workshop_Floor", "wood_tiling_A.tif", "wood_tiling_N.tiff", new Color(0.78f, 0.62f, 0.45f), 0.3f);
            s_Board = TexMat("M_Workshop_Board", "wood_tiling_A.tif", null, new Color(0.22f, 0.14f, 0.09f), 0.2f);
            s_Frame = TexMat("M_Workshop_Frame", "wood_tiling_A.tif", null, new Color(0.4f, 0.26f, 0.15f), 0.3f);
            s_Rug = TexMat("M_Workshop_Rug", "det_fabric_A.tif", null, new Color(0.55f, 0.12f, 0.1f), 0.05f);
            s_Straw = TexMat("M_Workshop_Straw", "det_fabric_A.tif", null, new Color(0.92f, 0.74f, 0.34f), 0.05f);
            s_Sack = TexMat("M_Workshop_Sack", "det_fabric_A.tif", null, new Color(0.8f, 0.66f, 0.48f), 0.05f);
            s_Rope = TexMat("M_Workshop_Rope", null, null, new Color(0.25f, 0.16f, 0.09f), 0.1f);
            s_Dark = TexMat("M_Workshop_Passage", null, null, new Color(0.04f, 0.06f, 0.05f), 0f);
            s_Forest = Emissive("M_Workshop_ForestLight", new Color(0.05f, 0.12f, 0.1f), new Color(0.12f, 0.35f, 0.3f));
            s_Flame = Emissive("M_Workshop_Flame", new Color(1f, 0.6f, 0.2f), new Color(2.4f, 1.2f, 0.35f));
            s_Gold = Emissive("M_Workshop_CastSpot", new Color(0.9f, 0.7f, 0.3f), new Color(0.6f, 0.42f, 0.12f));
            AssetDatabase.SaveAssets();
        }

        static Material TexMat(string name, string albedo, string normal, Color tint, float smoothness)
        {
            var mat = EditorAssetUtility.GetOrCreateMaterial(name, tint);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            var a = albedo != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(k_Tex + albedo) : null;
            mat.SetTexture("_BaseMap", a);
            var n = normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(k_Tex + normal) : null;
            mat.SetTexture("_BumpMap", n);
            if (n != null)
                mat.EnableKeyword("_NORMALMAP");
            else
                mat.DisableKeyword("_NORMALMAP");
            if (albedo != null && a == null)
                Debug.LogWarning($"[Story] Texture missing: {k_Tex}{albedo}. {name} stays a plain colour.");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Emissive(string name, Color baseColor, Color emission)
        {
            var mat = TexMat(name, null, null, baseColor, 0.2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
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
