using System.Collections.Generic;
using System.Linq;
using LightSouls.Combat;
using LightSouls.Dialogue;
using LightSouls.Quest;
using LightSouls.World;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Story pass for the delivery build: "Işıkköy'ün Son Işığı".
    /// AnaScene = the village (Bilge Usta and three villagers talk; door to the workshop). Hub = Usta's workshop (quest, gear, ending banner).
    /// WolfArena = the Dark Forest (trees, fog) with the Alpha Wolf boss after the last wave.
    /// Every step can be re-run: objects named Story_* are rebuilt each time.
    /// </summary>
    public static class StoryPassBuilder
    {
        const string k_HubScene = "Assets/LightSouls/Scenes/Hub.unity";
        const string k_ArenaScene = "Assets/LightSouls/Scenes/WolfArena.unity";
        const string k_NpcPrefab = "Assets/LightSouls/Prefabs/Dialogue/WorkshopNpc.prefab";
        const string k_Quest = "Assets/LightSouls/Data/Quests/WolfTrial.asset";
        const string k_Characters = "Assets/Sahne Dosyaları/Karakterler";
        const string k_Nature = "Assets/ThirdParty/Environments/SunTemple/Prefabs/Natural";
        const string k_WolfBossFolder = "Assets/Hatogame_new/BossMonsterPack1/Wolfboss";
        const string k_BossController = "Assets/LightSouls/Prefabs/Combat/AlphaWolf.controller";

        const string k_Undo = "LightSouls Story Pass";

        // ------------------------------------------------------------------ story text
        static readonly string[] k_UstaIntro =
        {
            "Atölyeme hoş geldin. Seni burada ormana hazırlayacağım.",
            "Karanlık kurtları çıldırttı. Başlarında gölgeye bürünmüş bir Alfa Kurt var.",
            "Soldaki raftan kılıcı ve asayı al. İksirler de aynı rafta.",
            "Asayı sağ eline al, tetiği basılı tutup ters üçgen çiz ve bırak. Sağdaki kuklada dene.",
            "Hazır olduğunda karşı duvardaki orman kapısından geç. Alfa'yı yen ve ışığı geri getir."
        };
        static readonly string[] k_UstaAwaitingGear = { "Önce raftan bir silah al. Kılıç da asa da iş görür." };
        static readonly string[] k_UstaActive = { "Orman kapısı açık. Kurtları dağıt, Alfa'yı yen ve bana dön." };
        static readonly string[] k_UstaCleared =
        {
            "Alfa Kurt düştü! Ormanın ışığını yeniden hissediyorum.",
            "Işıkköy sana borçlu, kahraman. Al, gücünü yenile."
        };
        static readonly string[] k_UstaTurnedIn = { "Işık geri döndü. Köyümüz artık güvende. Teşekkürler, kahraman." };

        struct Villager
        {
            public string Name, Model;
            public string[] Lines;
        }

        const string k_VillageScene = "Assets/Sahne Dosyaları/AnaScene.unity";
        const string k_VillageModel = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Baslangic_Koyu.fbx";
        const float k_NpcPivotHeight = 1.45f;   // WorkshopNpc's pivot sits at head height (its capsule reaches 1.35 m below it)

        static readonly Villager[] k_Villagers =
        {
            new Villager
            {
                Name = "Bilge Usta", Model = "Sorcerer/Sorcerer.fbx",
                Lines = new[]
                {
                    "Sonunda geldin, yolcu! Işıkköy'e hoş geldin.",
                    "Ormanın ışığı her gece biraz daha sönüyor. Kurtlar köyümüzün kapısına dayandı.",
                    "Önce köylülerle konuş, sonra atölyeme gel. Seni orada savaşa hazırlayacağım.",
                    "Atölyem şu evde, kapısının üstünde tabelası var. Tokmağı tut, kapıyı aç ve içeri gir."
                }
            },
            new Villager
            {
                Name = "Demirci", Model = "Black Smith/BlackSmith.fbx",
                Lines = new[]
                {
                    "Ustanın atölyesindeki kılıcı ben dövdüm. Kurt dişinden serttir, merak etme.",
                    "Kılıcı kavra ve güçlü savur. Hafif dokunuş kurdu durdurmaz.",
                    "Alfa Kurt'un derisi kalındır. Vur ve geri çekil, sakın arkanı dönme."
                }
            },
            new Villager
            {
                Name = "Tüccar", Model = "Merchant/Merchant.fbx",
                Lines = new[]
                {
                    "Ustanın rafında iksirler var. Kırmızı şişe can, mavi şişe mana verir.",
                    "Şişeyi kavra, ağzına götür ve eğ. Biraz bekle, etkisini hissedeceksin.",
                    "Işık geri dönerse dükkânım yine açılır. Sana güveniyoruz!"
                }
            },
            new Villager
            {
                Name = "Terzi", Model = "Tailor/Tailor.fbx",
                Lines = new[]
                {
                    "Dün gece ormandan korkunç bir uluma geldi. Herkes kapısını kilitledi.",
                    "Eskiden orman geceleri parlardı. Şimdi Alfa Kurt o ışığı yutuyor.",
                    "Sol bileğine bak: can ve mana orada. Kırmızı biterse geri çekil!"
                }
            },
        };

        // ------------------------------------------------------------------ menu
        [MenuItem("LightSouls/Story/Build Full Story Pass (Hub + Forest)")]
        static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildQuestText();
            BuildVillage();
            BuildHub();
            BuildArena();
            SetBuildScenes();
            EditorSceneManager.OpenScene(k_VillageScene);
            Debug.Log("[Story] Done. AnaScene (village), Hub (workshop) and WolfArena (forest) were saved. AnaScene is the first scene: press Play.");
        }

        [MenuItem("LightSouls/Story/0 · Village (AnaScene)")]
        static void BuildVillageMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildVillage();
            SetBuildScenes();
        }

        [MenuItem("LightSouls/Story/1 · Workshop (Hub)")]
        static void BuildHubMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildQuestText();
            BuildHub();
        }

        [MenuItem("LightSouls/Story/2 · Dark Forest + Alpha Wolf (WolfArena)")]
        static void BuildArenaMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildArena();
        }

        // ------------------------------------------------------------------ quest scroll
        static void BuildQuestText()
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestDefinition>(k_Quest);
            if (quest == null)
            {
                Debug.LogWarning($"[Story] Quest asset missing: {k_Quest}");
                return;
            }

            var so = new SerializedObject(quest);
            so.FindProperty("m_Title").stringValue = "Karanlık Orman";
            so.FindProperty("m_Description").stringValue =
                "Gölgeye bürünen Alfa Kurt ormanın ışığını yutuyor. Sürüyü dağıt, Alfa'yı yen ve Işıkköy'e dön.";
            SetStrings(so.FindProperty("m_Objectives"), new[]
            {
                "Bilge Usta'yla konuş ve raftan silahını al.",
                "Kuklada ateş topu rününü dene.",
                "Ormandaki kurt sürüsünü dağıt.",
                "Alfa Kurt'u yen.",
                "Köye dön ve Bilge Usta'yla konuş."
            });
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(quest);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ village
        static void BuildVillage()
        {
            var scene = EditorSceneManager.OpenScene(k_VillageScene, OpenSceneMode.Single);
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            var viewer = origin != null && origin.Camera != null ? origin.Camera.transform : null;
            if (viewer == null)
                Debug.LogWarning("[Story] No XR Origin camera in AnaScene: the NPCs will not be able to talk.");

            DestroyNamed("Story_VillageNpcs", "Story_WorkshopDoor", "Story_TitleBanner");
            RemoveExtraVillageColliders();
            AddWristStatus(origin);
            var root = new GameObject("Story_VillageNpcs").transform;
            var npcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_NpcPrefab);
            Transform usta = null;

            foreach (var v in k_Villagers)
            {
                var character = FindModelInstance($"{k_Characters}/{v.Model}");
                if (character == null)
                {
                    Debug.LogWarning($"[Story] {v.Model} is not placed in AnaScene; {v.Name} skipped.");
                    continue;
                }

                // The talking NPC (prompt, dialogue panel, pointable collider) floats just in front of the character's chest.
                // Its pivot is at head height and its readable side is local -Z, so it is turned away from the character's front.
                AddBodyCollider(character);
                var front = Flat(character.forward);
                var depth = 0.3f;
                if (RendererBoundsUtility.TryGetBounds(character, character, out var cb))
                    depth = Mathf.Max(0.2f, cb.max.z * character.lossyScale.z);
                var npc = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab, root);
                npc.name = "Talk_" + v.Name;
                npc.transform.SetPositionAndRotation(
                    character.position + front * (depth + 0.4f) + Vector3.up * k_NpcPivotHeight,
                    Quaternion.LookRotation(-front));
                HidePlaceholder(npc.transform);

                var dialogue = npc.GetComponentInChildren<NpcDialogue>(true);
                var so = new SerializedObject(dialogue);
                SetStrings(so.FindProperty("m_Lines"), v.Lines);
                so.FindProperty("m_Viewer").objectReferenceValue = viewer;
                so.ApplyModifiedPropertiesWithoutUndo();
                SetSpeaker(npc, v.Name);
                if (v.Name == "Bilge Usta")
                    usta = character;
            }

            // Title over Bilge Usta. The workshop door is one of the empty houses: see MakeSelectedHouseWorkshop.
            if (usta != null)
            {
                var font = root.GetComponentsInChildren<TMP_Text>(true).Select(t => t.font).FirstOrDefault(f => f != null);
                CreateBanner("Story_TitleBanner", "LightSouls\n<size=60%>Işıkköy'ün Son Işığı</size>", font,
                    usta.position + Vector3.up * 4.3f, Quaternion.LookRotation(-Flat(usta.forward)), new Color(1f, 0.85f, 0.45f));
            }
            var existingDoor = GameObject.Find(k_HouseDoorName);
            BuildHouseDoor(existingDoor != null ? existingDoor.transform.position : (Vector3?)null);

            // Old prototype props: the real sword, staff and training target are in Usta's workshop.
            foreach (var name in new[] { "SwordPlaceholder", "TargetDummy", "Spell System" })
            {
                var go = GameObject.Find(name);
                if (go != null)
                    go.SetActive(false);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Story] AnaScene saved: 4 talking villagers and the workshop door.");
        }

        const string k_HouseDoorName = "Story_UstaHouseDoor";

        /// <summary>
        /// Turns the empty house you selected into Usta's workshop entrance: its real door panel swings open when the
        /// "Kapıyı aç" knocker beside it is grabbed, and stepping onto the doorstep then loads the Hub.
        /// </summary>
        [MenuItem("LightSouls/Story/Make Selected House Usta's Workshop")]
        static void MakeSelectedHouseWorkshop()
        {
            var selected = Selection.activeTransform;
            Vector3? pick = null;
            if (selected != null && selected.gameObject.scene.IsValid())
                pick = selected.GetComponent<Renderer>() != null ? selected.GetComponent<Renderer>().bounds.center : selected.position;
            if (BuildHouseDoor(pick))
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        /// <summary>Builds the workshop entrance on the empty house nearest to <paramref name="pickPoint"/> (default: Bilge Usta). False if no house door was found.</summary>
        static bool BuildHouseDoor(Vector3? pickPoint)
        {
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            // House_* are empty parent nodes in the village model; their bounds come from their child meshes.
            var houses = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("House_") && !t.name.Contains("InteriorBlock"))
                .Select(t => (t, t.GetComponentsInChildren<Renderer>()))
                .Where(h => h.Item2.Length > 0)
                .Select(h => (name: h.t.name, bounds: h.Item2.Skip(1).Aggregate(h.Item2[0].bounds, (b, x) => { b.Encapsulate(x.bounds); return b; })))
                .ToArray();

            Vector3 pick;
            if (pickPoint.HasValue)
                pick = pickPoint.Value;
            else
            {
                var sorcerer = FindModelInstance($"{k_Characters}/Sorcerer/Sorcerer.fbx");
                pick = sorcerer != null ? sorcerer.position : Vector3.zero;
            }

            // Only doors that belong to an empty house (not the shops).
            var panel = renderers.Where(r => r.name.StartsWith("SM_Door_Exterior_001") && !r.name.Contains("Frame"))
                .OrderBy(r => (r.bounds.center - pick).sqrMagnitude).FirstOrDefault();
            if (panel == null)
            {
                var doorNames = string.Join(", ", renderers.Where(x => x.name.ToLowerInvariant().Contains("door")).Select(x => x.name).Distinct().Take(40));
                var houseNames = string.Join(", ", houses.Select(x => x.name));
                Debug.LogError($"[Story] No house door found. Houses: [{houseNames}]  Door meshes: [{doorNames}]");
                EditorUtility.DisplayDialog("Usta's Workshop", "Boş evlerde kapı bulunamadı. Console'daki kırmızı [Story] satırını Claude'a gönder.", "Tamam");
                return false;
            }
            var house = houses
                .OrderBy(r => (r.bounds.center - panel.bounds.center).sqrMagnitude).FirstOrDefault();

            var db = panel.bounds;
            var widthAxis = db.size.x >= db.size.z ? Vector3.right : Vector3.forward;
            var normal = Vector3.Cross(Vector3.up, widthAxis);
            var inside = houses.Length > 0 ? house.bounds.center : db.center - normal;
            if (Vector3.Dot(db.center - inside, normal) < 0f)
                normal = -normal;                                    // normal now points out of the house
            var halfWidth = Vector3.Dot(db.extents, new Vector3(Mathf.Abs(widthAxis.x), 0f, Mathf.Abs(widthAxis.z)));
            var floorY = db.min.y;
            var doorCenter = new Vector3(db.center.x, floorY, db.center.z);
            var hinge = doorCenter - widthAxis * halfWidth;

            // Swing outward, toward the player: the house interior is a solid block.
            var a = Quaternion.AngleAxis(100f, Vector3.up) * (doorCenter - hinge);
            var openAngle = Vector3.Dot(a, normal) > 0f ? 100f : -100f;

            DestroyNamed(k_HouseDoorName, "Story_WorkshopDoor");
            var root = new GameObject(k_HouseDoorName).transform;
            root.SetPositionAndRotation(doorCenter + normal * 0.6f, Quaternion.LookRotation(normal));

            var trigger = root.gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.1f, 0f);
            trigger.size = new Vector3(halfWidth * 2f, 2.2f, 1.0f);

            var door = root.gameObject.AddComponent<SceneTransitionDoor>();
            var doorSo = new SerializedObject(door);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LightSouls/Prefabs/World/TransitionDoor.prefab");
            var templateDoor = template != null ? template.GetComponent<SceneTransitionDoor>() : null;
            if (templateDoor != null)
                doorSo.CopyFromSerializedProperty(new SerializedObject(templateDoor).FindProperty("m_Fade"));
            doorSo.FindProperty("m_TargetScene").stringValue = "Hub";
            doorSo.FindProperty("m_SpawnPointId").stringValue = "hub-entry";
            doorSo.FindProperty("m_RequireOpen").boolValue = true;
            doorSo.ApplyModifiedPropertiesWithoutUndo();

            panel.gameObject.isStatic = false;                       // static batching would freeze the panel
            var swing = root.gameObject.AddComponent<HingeSwing>();
            var swingSo = new SerializedObject(swing);
            swingSo.FindProperty("m_Panel").objectReferenceValue = panel.transform;
            swingSo.FindProperty("m_HingeWorld").vector3Value = hinge;
            swingSo.FindProperty("m_OpenAngle").floatValue = openAngle;
            swingSo.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddVoidPersistentListener(door.Opened, swing.Open);

            var font = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(t => t.font).FirstOrDefault(f => f != null);
            var facePlayer = Quaternion.LookRotation(-normal);
            var sign = CreateBanner("Sign", "Usta'nın Atölyesi", font, doorCenter + Vector3.up * (db.size.y + 0.45f) + normal * 0.15f,
                facePlayer, new Color(1f, 0.85f, 0.45f));
            sign.transform.SetParent(root, true);
            sign.GetComponent<TextMeshPro>().fontSize = 2.5f;

            // Knocker on the latch side (opposite the hinge), just outside the wall.
            AddOpenHandle(door, root, doorCenter + widthAxis * (halfWidth + 0.45f) + normal * 0.2f + Vector3.up * 1.15f, facePlayer, font);

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeTransform = root;
            Debug.Log($"[Story] '{(houses.Length > 0 ? house.name : "house")}' is now Usta's workshop. Door panel: {panel.name} at {panel.bounds.center}.");
            return true;
        }

        /// <summary>A grabbable "Kapıyı aç" knocker: grip it (G in the simulator) and the door opens.</summary>
        static void AddOpenHandle(SceneTransitionDoor door, Transform parent, Vector3 position, Quaternion rotation, TMP_FontAsset font)
        {
            var handle = new GameObject("Open Handle").transform;
            handle.SetParent(parent, false);
            handle.SetPositionAndRotation(position, rotation);

            var wood = EditorAssetUtility.GetOrCreateMaterial("M_Story_Handle", new Color(0.55f, 0.35f, 0.15f));
            var brass = EditorAssetUtility.GetOrCreateMaterial("M_Story_HandleRing", new Color(1f, 0.75f, 0.3f));
            brass.EnableKeyword("_EMISSION");
            brass.SetColor("_EmissionColor", new Color(0.6f, 0.4f, 0.1f));
            EditorAssetUtility.CreatePart("Plate", PrimitiveType.Cube, handle, Vector3.zero, new Vector3(0.22f, 0.22f, 0.04f), wood, keepCollider: false);
            EditorAssetUtility.CreatePart("Knocker", PrimitiveType.Sphere, handle, new Vector3(0f, 0f, -0.05f), Vector3.one * 0.09f, brass, keepCollider: false);
            var box = handle.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(0.35f, 0.35f, 0.2f);

            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(handle, false);
            label.transform.localPosition = new Vector3(0f, 0.3f, -0.3f);   // local -Z faces the player: in front of wall and door
            label.text = "Kapıyı aç\n<size=70%>(kavra)</size>";
            if (font != null)
                label.font = font;
            label.fontSize = 1.2f;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.rectTransform.sizeDelta = new Vector2(0.9f, 0.4f);

            var interactable = handle.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            UnityEventTools.AddVoidPersistentListener(interactable.selectEntered, door.Open);
            UnityEventTools.AddBoolPersistentListener(interactable.selectEntered, label.gameObject.SetActive, false);
        }

        static void SetBuildScenes()
        {
            var wanted = new[] { k_VillageScene, k_HubScene, k_ArenaScene };
            var list = wanted.Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            list.AddRange(EditorBuildSettings.scenes.Where(s => !wanted.Contains(s.path)).Select(s => new EditorBuildSettingsScene(s.path, false)));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[Story] Build scene list: AnaScene → Hub → WolfArena.");
        }

        /// <summary>
        /// The village importer already makes COL_* walls and the Ground solid. An earlier version of this tool also put a
        /// MeshCollider on every visible mesh (branches, rugs, roofs); remove those scene-added ones.
        /// </summary>
        static void RemoveExtraVillageColliders()
        {
            var removed = 0;
            foreach (var village in FindModelInstances(k_VillageModel))
            {
                foreach (var collider in village.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (collider.name.StartsWith("COL_") || collider.name == "Ground" || !PrefabUtility.IsAddedComponentOverride(collider))
                        continue;
                    Object.DestroyImmediate(collider);
                    removed++;
                }
            }
            if (removed > 0)
                Debug.Log($"[Story] Removed {removed} extra village colliders (the village's own COL_ walls stay).");
        }

        /// <summary>Health and mana on the left wrist, set up like the Hub's (same prefab, offset and PlayerStats link).</summary>
        static void AddWristStatus(Unity.XR.CoreUtils.XROrigin origin)
        {
            if (origin == null)
                return;
            var left = origin.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Left Controller");
            var stats = Object.FindFirstObjectByType<LightSouls.Player.PlayerStats>(FindObjectsInactive.Include);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LightSouls/Prefabs/UI/WristStatus.prefab");
            if (left == null || stats == null || prefab == null)
            {
                Debug.LogWarning("[Story] Wrist status not added: Left Controller, PlayerStats or the WristStatus prefab is missing.");
                return;
            }
            if (left.GetComponentInChildren<LightSouls.UI.WristStatusView>(true) != null)
                return;

            var wrist = (GameObject)PrefabUtility.InstantiatePrefab(prefab, left);
            wrist.name = "WristStatus";
            wrist.transform.localPosition = new Vector3(0f, 0.0165f, -0.055f);
            wrist.transform.localRotation = new Quaternion(0.57357645f, 0f, 0f, 0.81915206f);
            var view = wrist.GetComponentInChildren<LightSouls.UI.WristStatusView>(true);
            var so = new SerializedObject(view);
            so.FindProperty("m_Stats").objectReferenceValue = stats;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddBodyCollider(Transform character)
        {
            if (character.GetComponent<Collider>() != null || !RendererBoundsUtility.TryGetBounds(character, character, out var b))
                return;
            var capsule = character.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = b.center;
            capsule.height = b.size.y;
            capsule.radius = Mathf.Max(0.1f, Mathf.Min(b.extents.x, b.extents.z));
        }

        static IEnumerable<Transform> FindModelInstances(string modelPath)
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    continue;
                var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                if (source != null && AssetDatabase.GetAssetPath(source) == modelPath)
                    yield return go.transform;
            }
        }

        static Transform FindModelInstance(string modelPath)
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    continue;
                var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                if (source != null && AssetDatabase.GetAssetPath(source) == modelPath)
                    return go.transform;
            }
            return null;
        }

        static void HidePlaceholder(Transform npc)
        {
            var affordance = npc.Find("Affordance");
            if (affordance != null)
                affordance.gameObject.SetActive(false);
            foreach (var r in npc.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TMP_Text>() != null || IsUnder(r.transform, "Dialogue Panel") || IsUnder(r.transform, "Talk Prompt"))
                    continue;
                r.enabled = false;
            }
        }

        // ------------------------------------------------------------------ hub
        static void BuildHub()
        {
            var scene = EditorSceneManager.OpenScene(k_HubScene, OpenSceneMode.Single);
            var giver = Object.FindFirstObjectByType<HubQuestGiver>(FindObjectsInactive.Include);
            if (giver == null)
            {
                Debug.LogError("[Story] HubQuestGiver not found in the Hub.");
                return;
            }

            var giverSo = new SerializedObject(giver);
            var usta = (NpcDialogue)giverSo.FindProperty("m_Dialogue").objectReferenceValue;
            SetStrings(giverSo.FindProperty("m_AwaitingGearLines"), k_UstaAwaitingGear);
            SetStrings(giverSo.FindProperty("m_ActiveLines"), k_UstaActive);
            SetStrings(giverSo.FindProperty("m_ClearedLines"), k_UstaCleared);
            SetStrings(giverSo.FindProperty("m_TurnedInLines"), k_UstaTurnedIn);
            giverSo.ApplyModifiedPropertiesWithoutUndo();

            var ustaSo = new SerializedObject(usta);
            SetStrings(ustaSo.FindProperty("m_Lines"), k_UstaIntro);
            ustaSo.ApplyModifiedPropertiesWithoutUndo();
            var viewer = ustaSo.FindProperty("m_Viewer").objectReferenceValue as Transform;
            SetSpeaker(usta.gameObject, "Bilge Usta");
            WorkshopRoomBuilder.Build(usta.transform);   // closed room, everything in walking order
            ReplaceVisual(usta.transform, $"{k_Characters}/Sorcerer/Sorcerer.fbx", $"{k_Characters}/Sorcerer/S_Idle.controller", $"{k_Characters}/Sorcerer/Sorcerer.mat");   // after the move: feet on this spot's floor

            DestroyNamed("Story_Villagers", "Story_TitleBanner", "Story_EndingBanner");
            // Title over Usta at the start, hidden when the quest is accepted. Ending banner shown on turn-in.
            var font = usta.GetComponentsInChildren<TMP_Text>(true).Select(t => t.font).FirstOrDefault(f => f != null);
            // Middle of the room under the ceiling, read from the entry side.
            var ending = CreateBanner("Story_EndingBanner", "Işık Geri Döndü\n<size=55%>Işıkköy kurtarıldı · Oynadığın için teşekkürler!</size>", font,
                new Vector3(0f, 2.5f, 5.5f), Quaternion.identity, new Color(0.7f, 1f, 0.75f));
            ending.GetComponent<TextMeshPro>().fontSize = 3f;
            ending.GetComponent<TextMeshPro>().rectTransform.sizeDelta = new Vector2(5f, 1.4f);
            ending.SetActive(false);

            CleanEvent(giver.Accepted, giver);
            CleanEvent(giver.TurnedIn, giver);
            UnityEventTools.AddBoolPersistentListener(giver.TurnedIn, new UnityAction<bool>(ending.SetActive), true);
            EditorUtility.SetDirty(giver);

            RenameSigns("Kurt Arenas", "Karanlık Orman");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Story] Hub saved: Bilge Usta's workshop dialogue and the ending banner.");
        }

        // ------------------------------------------------------------------ arena
        static void BuildArena()
        {
            var scene = EditorSceneManager.OpenScene(k_ArenaScene, OpenSceneMode.Single);
            var progress = Object.FindFirstObjectByType<WolfArenaProgress>(FindObjectsInactive.Include);
            if (progress == null)
            {
                Debug.LogError("[Story] WolfArenaProgress not found in WolfArena.");
                return;
            }

            var progressSo = new SerializedObject(progress);
            var entrySpawn = progressSo.FindProperty("m_Entry").objectReferenceValue as SpawnPoint;
            var status = progressSo.FindProperty("m_StatusMessage").objectReferenceValue as TMP_Text;
            var boundary = GameObject.Find("ArenaBoundary");
            var center = boundary != null ? boundary.transform.position : Vector3.zero;
            DestroyNamed("Story_Forest", "Story_AlphaWolf");
            PlaceArenaEntrance(center, entrySpawn);
            var entry = entrySpawn != null ? entrySpawn.transform.position : center - Vector3.forward * 6f;
            BuildForest(center);
            var boss = BuildBoss(center, entry, status != null ? status.font : null);

            progressSo.FindProperty("m_Boss").objectReferenceValue = boss;
            progressSo.ApplyModifiedPropertiesWithoutUndo();
            boss.gameObject.SetActive(false);

            RenameSigns("Kurt Arenas", "Karanlık Orman");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Story] WolfArena saved: forest, fog, Alpha Wolf boss (wakes after the last wave).");
        }

        const float k_ArenaHalf = 8.6f;   // ArenaBoundary walls; the floor reaches 9 m

        /// <summary>
        /// The way back to the workshop goes to the middle of the south edge (between two rocks, not in the open), and the
        /// player arrives just inside it facing the arena. The rack the carried gear appears on stands beside the arrival spot.
        /// </summary>
        static void PlaceArenaEntrance(Vector3 center, SpawnPoint entry)
        {
            var spawn = center + new Vector3(0f, 0f, -6.4f);
            if (entry != null)
                entry.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            if (origin != null)
            {
                origin.transform.SetPositionAndRotation(spawn, Quaternion.identity);
                if (origin.Camera != null && origin.Camera.clearFlags == CameraClearFlags.SolidColor)
                {
                    origin.Camera.clearFlags = CameraClearFlags.Skybox;   // the scene's HDRI sky (an earlier pass blacked it out)
                    EditorUtility.SetDirty(origin.Camera);
                }
            }

            var door = Object.FindObjectsByType<SceneTransitionDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(d => d.TargetScene == "Hub");
            if (door != null)
                door.transform.SetPositionAndRotation(center + new Vector3(0f, 0f, -k_ArenaHalf), Quaternion.Euler(0f, 180f, 0f));   // walk-in side (-Z) faces the arena

            var rack = GameObject.Find("Equipment Rack");
            if (rack != null)
            {
                var rackPos = spawn + new Vector3(1.4f, 0f, 0.9f);
                rack.transform.SetPositionAndRotation(rackPos, Quaternion.LookRotation(Flat(rackPos - spawn)));   // front (-Z) toward the player
            }
        }

        static readonly Color k_ForestFog = new Color(0.11f, 0.15f, 0.13f);

        static void BuildForest(Vector3 center)
        {
            var root = new GameObject("Story_Forest").transform;
            root.position = center;
            var rng = new System.Random(7);
            float Rand(float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());

            // The art pass (LightSouls/World/Build Wolf Arena Environment) owns the ground, sky, fog and baked light when it
            // has run: its "Environment" root is there. Then this pass only adds trees, the edge and undergrowth.
            var artPass = GameObject.Find("Environment") != null;

            // ---- ground: forest soil in the arena and beyond it
            if (!artPass)
            {
                var soil = EditorAssetUtility.GetOrCreateMaterial("M_Story_ForestGround", new Color(0.16f, 0.22f, 0.13f));
                SetGround(soil, new Color(0.4f, 0.44f, 0.3f), 45f);   // 90 m plane: a tile every 2 m
                var ground = EditorAssetUtility.CreatePart("Forest Ground", PrimitiveType.Plane, root, new Vector3(0f, -0.02f, 0f),
                    new Vector3(9f, 1f, 9f), soil, keepCollider: false);   // no collider: the NavMesh and teleport areas stay as they are
                ground.isStatic = true;
                var arenaFloor = GameObject.Find("Arena Floor");
                if (arenaFloor != null)
                {
                    var dirt = EditorAssetUtility.GetOrCreateMaterial("M_Story_ArenaGround", Color.white);
                    SetGround(dirt, new Color(0.5f, 0.46f, 0.36f), 9f);   // 18 m cube face
                    arenaFloor.GetComponent<Renderer>().sharedMaterial = dirt;
                }
            }

            // ---- edge: the grey stone walls become rocks and bushes; invisible walls keep the player in
            var boundary = GameObject.Find("ArenaBoundary");
            if (boundary != null)
                foreach (var r in boundary.GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;
            var walls = new GameObject("Edge Walls").transform;
            walls.SetParent(root, false);
            foreach (var (pos, size) in new[]
                     {
                         // 2 m thick: nothing can be pushed through to the far side.
                         (new Vector3(0f, 1.5f, k_ArenaHalf + 1f), new Vector3(2f * k_ArenaHalf + 4f, 3f, 2f)),
                         (new Vector3(0f, 1.5f, -k_ArenaHalf - 1f), new Vector3(2f * k_ArenaHalf + 4f, 3f, 2f)),
                         (new Vector3(k_ArenaHalf + 1f, 1.5f, 0f), new Vector3(2f, 3f, 2f * k_ArenaHalf + 4f)),
                         (new Vector3(-k_ArenaHalf - 1f, 1.5f, 0f), new Vector3(2f, 3f, 2f * k_ArenaHalf + 4f)),
                     })
            {
                var wall = new GameObject("Edge Wall").AddComponent<BoxCollider>();
                wall.transform.SetParent(walls, false);
                wall.transform.localPosition = pos;
                wall.size = size;
            }

            var trees = LoadPrefabs("Fol_TallTree_A", "Fol_TallTree_B", "Fol_Pine_A", "Fol_Pine_B");
            var bushes = LoadPrefabs("Fol_Bush_A", "Fol_Bush_A_Grouped", "Fol_BushFlower_A_Grouped", "Fol_BushFlower_D_Grouped", "Fol_BushFlower_E_Grouped");
            var flowers = LoadPrefabs("Fol_BushFlower_A", "Fol_BushFlower_B", "Fol_BushFlower_C", "Fol_BushFlower_D", "Fol_BushFlower_E");
            var rocks = LoadPrefabs("Rock_Boulder_A", "Rock_Boulder_B", "Rock_Boulder_C", "Rock_Facing_A", "Rock_Facing_B", "Rock_Facing_C", "Rock_Long", "Rock_Short");
            var pebbles = LoadPrefabs("Prop_Stone_Small_A", "Prop_Stone_Small_B", "Prop_Stone_Med_A", "Prop_Stone_Med_B", "Prop_Stone_Grouped_A", "Prop_Stone_Grouped_B", "Prop_Stone_Grouped_C");

            var doorPos = new Vector3(0f, 0f, -k_ArenaHalf);
            var spawnPos = new Vector3(0f, 0f, -6.4f);
            bool Blocked(Vector3 local, float clearance) =>
                Vector2.Distance(new Vector2(local.x, local.z), new Vector2(doorPos.x, doorPos.z)) < clearance ||
                Vector2.Distance(new Vector2(local.x, local.z), new Vector2(spawnPos.x, spawnPos.z)) < 1.6f;

            // Places a prefab at a local point, scaled to a height (the packs' sizes vary a lot), random yaw.
            void Put(List<GameObject> prefabs, Vector3 local, float minHeight, float maxHeight, bool keepColliders)
            {
                if (prefabs.Count == 0)
                    return;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[rng.Next(prefabs.Count)], root);
                go.transform.localPosition = local;
                go.transform.localRotation = Quaternion.Euler(0f, Rand(0f, 360f), 0f);
                if (RendererBoundsUtility.TryGetBounds(root, go.transform, out var b) && b.size.y > 0.01f)   // height in metres (root is unscaled)
                    go.transform.localScale *= Rand(minHeight, maxHeight) / b.size.y;
                if (!keepColliders)
                    foreach (var c in go.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(c);
                // Batched, but lit by light probes instead of the lightmap: they look right without re-baking the scene.
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                        StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }

            // Points along the square at a given distance from the centre, every `step` metres, with jitter.
            IEnumerable<Vector3> Ring(float half, float step, float jitter)
            {
                for (var side = 0; side < 4; side++)
                for (var t = -half; t < half; t += step)
                {
                    var along = t + Rand(-jitter, jitter);
                    var outward = half + Rand(-jitter, jitter);
                    yield return side switch
                    {
                        0 => new Vector3(along, 0f, outward),
                        1 => new Vector3(outward, 0f, -along),
                        2 => new Vector3(-along, 0f, -outward),
                        _ => new Vector3(-outward, 0f, along)
                    };
                }
            }

            // Rock-and-bush wall right on the edge (gap at the door), two rows of trees behind it.
            foreach (var p in Ring(k_ArenaHalf + 0.5f, 1.5f, 0.35f))
                if (!Blocked(p, 1.6f))
                    Put(rng.NextDouble() < 0.55 ? rocks : bushes, p, 1.1f, 2.2f, keepColliders: false);
            foreach (var p in Ring(k_ArenaHalf + 2f, 2.4f, 0.7f))
                if (!Blocked(p, 1.2f))
                    Put(trees, p, 8f, 13f, keepColliders: false);
            foreach (var p in Ring(k_ArenaHalf + 4.2f, 2.6f, 0.9f))
                Put(trees, p, 9f, 15f, keepColliders: false);
            // The door sits between two big rocks.
            Put(rocks, doorPos + new Vector3(-1.9f, 0f, -0.3f), 2.4f, 2.8f, keepColliders: false);
            Put(rocks, doorPos + new Vector3(1.9f, 0f, -0.3f), 2.4f, 2.8f, keepColliders: false);

            // Deep forest out into the fog: dense near the arena so the gaps between trunks are filled with more trunks
            // and undergrowth instead of bare ground and flat fog.
            for (var i = 0; i < 220; i++)
            {
                var a = Rand(0f, Mathf.PI * 2f);
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Lerp(14.5f, 32f, Mathf.Pow((float)rng.NextDouble(), 1.4f));
                Put(trees, p, 9f, 16f, keepColliders: false);
                Put(rng.NextDouble() < 0.8 ? bushes : rocks, p + new Vector3(Rand(-2.2f, 2.2f), 0f, Rand(-2.2f, 2.2f)), 0.9f, 2.4f, keepColliders: false);
            }

            // Inside the arena: undergrowth along the edge, a few trees in the corners, pebbles and flowers on the open ground.
            // No colliders here, so the fight space and the baked NavMesh stay as they are.
            for (var i = 0; i < 45; i++)
            {
                var p = new Vector3(Rand(-8.2f, 8.2f), 0f, Rand(-8.2f, 8.2f));
                if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 6.6f || Blocked(p, 2.2f))
                    continue;
                Put(rng.NextDouble() < 0.5 ? bushes : flowers, p, 0.5f, 1.1f, keepColliders: false);
            }
            foreach (var c in new[] { new Vector3(-7.6f, 0f, 7.6f), new Vector3(7.6f, 0f, 7.6f), new Vector3(-7.4f, 0f, -7.5f), new Vector3(7.5f, 0f, -7.4f) })
                Put(trees, c, 7f, 10f, keepColliders: false);
            for (var i = 0; i < 60; i++)
            {
                var p = new Vector3(Rand(-7f, 7f), 0f, Rand(-7f, 7f));
                if (Blocked(p, 2f))
                    continue;
                if (rng.NextDouble() < 0.6)
                    Put(pebbles, p, 0.12f, 0.35f, keepColliders: false);
                else
                    Put(flowers, p, 0.25f, 0.5f, keepColliders: false);
            }

            UseUrpMaterials(root);

            if (artPass)
                return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.045f;
            RenderSettings.fogColor = k_ForestFog;
            RenderSettings.ambientIntensity = 0.8f;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional)
                    continue;
                light.color = new Color(0.72f, 0.8f, 1f);
                light.intensity = 0.85f;
            }
        }

        static void SetGround(Material mat, Color tint, float tiling)
        {
            const string tex = "Assets/ThirdParty/Environments/SunTemple/Content/Textures/";
            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "ground_sediment_A.tif"));
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "ground_sediment_N.tif");
            mat.SetTexture("_BumpMap", normal);
            if (normal != null)
                mat.EnableKeyword("_NORMALMAP");
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            mat.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(mat);
        }

        const string k_UrpMaterialFolder = "Assets/LightSouls/Data/Materials/SunTempleURP";

        /// <summary>
        /// The SunTemple trees and rocks use built-in pipeline shaders (Foliage, VertexBlend) that URP draws pink.
        /// Gives every renderer under <paramref name="root"/> a URP Lit copy of its material: same albedo and normal map,
        /// alpha-clipped and two-sided for leaves. The SunTemple assets themselves are not changed.
        /// </summary>
        static void UseUrpMaterials(Transform root)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
                return;
            EditorAssetUtility.EnsureFolder(k_UrpMaterialFolder);
            var copies = new Dictionary<Material, Material>();
            var converted = 0;

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var src = materials[i];
                    if (src == null || src.shader == lit || src.shader.name.StartsWith("Universal Render Pipeline"))
                        continue;
                    if (!copies.TryGetValue(src, out var copy))
                    {
                        copy = UrpCopy(src);
                        copies[src] = copy;
                    }
                    materials[i] = copy;
                    changed = true;
                }
                if (changed)
                {
                    r.sharedMaterials = materials;
                    converted++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Story] Forest: {copies.Count} SunTemple materials converted to URP Lit on {converted} renderers.");
        }

        static Material UrpCopy(Material src)
        {
            var color = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            color.a = 1f;
            var mat = EditorAssetUtility.GetOrCreateLitMaterial($"{k_UrpMaterialFolder}/{src.name}_URP.mat", color);
            mat.SetColor("_BaseColor", color);

            var albedo = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            mat.SetTexture("_BaseMap", albedo);
            if (albedo != null && src.HasProperty("_MainTex"))
                mat.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
            var normal = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
            mat.SetTexture("_BumpMap", normal);
            if (normal != null)
                mat.EnableKeyword("_NORMALMAP");
            else
                mat.DisableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") * 0.5f : 0.1f);

            // Leaves and branch cards: cut out by the texture's alpha and visible from both sides.
            var leaves = src.name.Contains("Branch") || src.name.Contains("Leaf") || src.name.Contains("Grass");
            mat.SetFloat("_AlphaClip", leaves ? 1f : 0f);
            mat.SetFloat("_Cutoff", leaves && src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f);
            mat.SetFloat("_Cull", leaves ? 0f : 2f);
            if (leaves)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else
            {
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = -1;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static BossAI BuildBoss(Vector3 center, Vector3 entry, TMP_FontAsset font)
        {
            var away = Flat(center - entry);
            var pos = center + away * 4f;
            if (NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas))
                pos = hit.position;
            else
                Debug.LogWarning("[Story] No NavMesh under the boss spawn. Re-bake the WolfArena NavMesh.");

            var root = new GameObject("Story_AlphaWolf");
            root.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-away));

            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_WolfBossFolder}/Perfabs/Wolfboss_A.prefab");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            foreach (var c in model.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            // Normalise the size: about 1.7 m tall.
            if (RendererBoundsUtility.TryGetBounds(root.transform, model.transform, out var b) && b.size.y > 0.01f)
                model.transform.localScale *= 1.7f / b.size.y;
            RendererBoundsUtility.TryGetBounds(root.transform, model.transform, out b);

            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = BuildBossController();
            animator.applyRootMotion = false;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.center = b.center;
            capsule.radius = Mathf.Max(0.35f, Mathf.Min(b.size.x, b.size.y) * 0.5f);
            capsule.height = Mathf.Max(capsule.radius * 2f, b.size.z);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.7f;
            agent.height = b.size.y;
            agent.speed = 3.2f;
            agent.acceleration = 10f;
            agent.angularSpeed = 300f;

            var ai = root.AddComponent<BossAI>();
            var aiSo = new SerializedObject(ai);
            aiSo.FindProperty("agent").objectReferenceValue = agent;
            aiSo.FindProperty("animator").objectReferenceValue = animator;
            aiSo.FindProperty("maxHealth").floatValue = 220f;
            aiSo.FindProperty("meleeRange").floatValue = Mathf.Max(2.6f, b.size.z * 0.5f + 1.4f);
            aiSo.FindProperty("rangedRange").floatValue = Mathf.Max(2.2f, b.size.z * 0.5f + 1.0f);   // < melee range: walks up and bites
            aiSo.FindProperty("meleeDamage").floatValue = 12f;
            aiSo.FindProperty("meleeCooldown").floatValue = 2.2f;
            aiSo.FindProperty("telegraphDuration").floatValue = 0.6f;
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            BuildNameplate(root.transform, ai, font, b.max.y + 0.5f);
            return ai;
        }

        static void BuildNameplate(Transform boss, BossAI ai, TMP_FontAsset font, float height)
        {
            var plate = new GameObject("Nameplate").transform;
            plate.SetParent(boss, false);
            plate.localPosition = new Vector3(0f, height, 0f);

            var label = new GameObject("Name").AddComponent<TextMeshPro>();
            label.transform.SetParent(plate, false);
            label.text = "Alfa Kurt";
            if (font != null)
                label.font = font;
            label.fontSize = 3f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(1f, 0.55f, 0.45f);
            label.rectTransform.sizeDelta = new Vector2(3f, 0.6f);

            var back = EditorAssetUtility.CreatePart("Bar Back", PrimitiveType.Cube, plate, new Vector3(0f, -0.35f, 0.01f),
                new Vector3(1.65f, 0.14f, 0.02f), EditorAssetUtility.GetOrCreateMaterial("M_Story_BarBack", new Color(0.08f, 0.08f, 0.08f)), keepCollider: false);
            back.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pivot = EditorAssetUtility.CreateEmpty("Fill Pivot", plate, new Vector3(-0.8f, -0.35f, 0f));
            pivot.localScale = new Vector3(1.6f, 1f, 1f);
            var fillMat = EditorAssetUtility.GetOrCreateMaterial("M_Story_BarFill", new Color(0.85f, 0.12f, 0.1f));
            fillMat.EnableKeyword("_EMISSION");
            fillMat.SetColor("_EmissionColor", new Color(0.85f, 0.12f, 0.1f));
            var fill = EditorAssetUtility.CreatePart("Fill", PrimitiveType.Cube, pivot, new Vector3(0.5f, 0f, 0f), new Vector3(1f, 0.1f, 0.02f), fillMat, keepCollider: false);
            fill.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var nameplate = plate.gameObject.AddComponent<BossNameplate>();
            var so = new SerializedObject(nameplate);
            so.FindProperty("m_Boss").objectReferenceValue = ai;
            so.FindProperty("m_Fill").objectReferenceValue = pivot;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static AnimatorController BuildBossController()
        {
            var idle = LoadClip("battleidle", loop: true) ?? LoadClip("idle", loop: true);
            var run = LoadClip("run", loop: true);
            var bite = LoadClip("attack1", loop: false);
            var swipe = LoadClip("attack2", loop: false) ?? bite;
            var die = LoadClip("die", loop: false);

            AssetDatabase.DeleteAsset(k_BossController);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(k_BossController);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("MeleeAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("RangedAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            var sIdle = machine.AddState("Idle"); sIdle.motion = idle;
            var sRun = machine.AddState("Run"); sRun.motion = run;
            var sBite = machine.AddState("Bite"); sBite.motion = bite;
            var sSwipe = machine.AddState("Swipe"); sSwipe.motion = swipe;
            var sDie = machine.AddState("Die"); sDie.motion = die;
            machine.defaultState = sIdle;

            var go = sIdle.AddTransition(sRun); go.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving"); go.hasExitTime = false; go.duration = 0.15f;
            var stop = sRun.AddTransition(sIdle); stop.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving"); stop.hasExitTime = false; stop.duration = 0.15f;
            foreach (var (state, trigger) in new[] { (sBite, "MeleeAttack"), (sSwipe, "RangedAttack") })
            {
                var t = machine.AddAnyStateTransition(state);
                t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                t.canTransitionToSelf = false;
                t.duration = 0.1f;
                var back = state.AddTransition(sIdle);
                back.hasExitTime = true;
                back.exitTime = 0.95f;
                back.duration = 0.1f;
            }
            var toDie = machine.AddAnyStateTransition(sDie);
            toDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            toDie.canTransitionToSelf = false;
            toDie.duration = 0.1f;
            return controller;
        }

        static AnimationClip LoadClip(string name, bool loop)
        {
            var path = $"{k_WolfBossFolder}/Animation/Wolfboss@{name}.FBX";
            if (loop && AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
                if (clips.Any(c => !c.loopTime))
                {
                    foreach (var c in clips)
                        c.loopTime = true;
                    importer.clipAnimations = clips;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        // ------------------------------------------------------------------ helpers
        /// <summary>Hides the placeholder primitives of an NPC and puts a rigged character model in their place.</summary>
        static void ReplaceVisual(Transform npc, string modelPath, string controllerPath, string materialPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogWarning($"[Story] Model missing: {modelPath}. Keeping the placeholder body.");
                return;
            }

            var old = npc.Find("Story_Model");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);

            foreach (var r in npc.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TMP_Text>() != null || IsUnder(r.transform, "Dialogue Panel") || IsUnder(r.transform, "Talk Prompt"))
                    continue;
                r.enabled = false;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, npc);
            instance.name = "Story_Model";
            instance.transform.localPosition = Vector3.zero;
            // The NPC's readable side is its local -Z, so the character faces -Z (toward the player).
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var c in instance.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            // Feet on the NPC's floor, about 1.75 m tall. Measured on the baked skinned mesh: a SkinnedMeshRenderer's
            // own bounds are only a loose box around its bones and left the character floating.
            if (TryGetMeshBounds(npc, instance.transform, out var b) && b.size.y > 0.01f)
            {
                instance.transform.localScale *= 1.75f / b.size.y;
                TryGetMeshBounds(npc, instance.transform, out b);
                var floor = FloorOffset(npc);
                // Stand just behind the prompt and dialogue panel (they sit at local z = -0.17).
                instance.transform.localPosition = new Vector3(0f, floor - b.min.y, Mathf.Max(0.1f, b.extents.z));
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material != null)
            {
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
            }

            var animator = instance.GetComponent<Animator>();
            if (animator == null)
                animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            animator.applyRootMotion = false;
        }

        /// <summary>Bounds of the actual vertices under <paramref name="root"/> (skinned meshes baked in their current pose), in <paramref name="space"/>.</summary>
        static bool TryGetMeshBounds(Transform space, Transform root, out Bounds bounds)
        {
            bounds = default;
            var found = false;
            var baked = new Mesh();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                Vector3[] vertices;
                Matrix4x4 toSpace;
                if (r is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                {
                    skinned.BakeMesh(baked, true);   // vertices in the renderer's space, scale included
                    vertices = baked.vertices;
                    toSpace = space.worldToLocalMatrix * Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                }
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                {
                    vertices = filter.sharedMesh.vertices;
                    toSpace = space.worldToLocalMatrix * r.transform.localToWorldMatrix;
                }
                else
                    continue;

                foreach (var v in vertices)
                {
                    var p = toSpace.MultiplyPoint3x4(v);
                    if (found)
                        bounds.Encapsulate(p);
                    else
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        found = true;
                    }
                }
            }
            Object.DestroyImmediate(baked);
            return found;
        }

        /// <summary>Floor height below the NPC pivot, in NPC space: a raycast to the scene floor, else the bottom of its capsule.</summary>
        static float FloorOffset(Transform npc)
        {
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(npc.position + Vector3.up * 0.1f, Vector3.down, 5f)
                .Where(h => !h.collider.transform.IsChildOf(npc)).OrderBy(h => h.distance).ToArray();
            if (hits.Length > 0)
                return npc.InverseTransformPoint(hits[0].point).y;
            return -(k_NpcPivotHeight - 0.1f);
        }

        static bool IsUnder(Transform t, string name)
        {
            for (; t != null; t = t.parent)
                if (t.name == name)
                    return true;
            return false;
        }

        static void SetSpeaker(GameObject npc, string name)
        {
            foreach (var text in npc.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.gameObject.name != "Speaker")
                    continue;
                text.text = name;
                EditorUtility.SetDirty(text);
            }
        }

        static GameObject CreateBanner(string name, string text, TMP_FontAsset font, Vector3 position, Quaternion rotation, Color color)
        {
            var tmp = new GameObject(name).AddComponent<TextMeshPro>();
            tmp.transform.SetPositionAndRotation(position, rotation);
            tmp.text = text;
            if (font != null)
                tmp.font = font;
            tmp.fontSize = 4.5f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.rectTransform.sizeDelta = new Vector2(6f, 2f);
            return tmp.gameObject;
        }

        static void RenameSigns(string contains, string replacement)
        {
            foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (text.text == null || !text.text.Contains(contains))
                    continue;
                text.text = replacement;
                EditorUtility.SetDirty(text);
            }
        }

        static Transform FindEntry(string id)
        {
            var spawns = Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return (spawns.FirstOrDefault(s => s.Id == id) ?? spawns.FirstOrDefault())?.transform;
        }

        static List<GameObject> LoadPrefabs(params string[] names) =>
            names.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{k_Nature}/{n}.prefab")).Where(p => p != null).ToList();

        static void DestroyNamed(params string[] names)
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (names.Contains(root.name))
                    Object.DestroyImmediate(root);
        }

        /// <summary>Removes persistent listeners whose target was deleted (left over from an earlier run).</summary>
        static void CleanEvent(UnityEventBase evt, Object owner)
        {
            for (var i = evt.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                var target = evt.GetPersistentTarget(i);
                if (target == null || (target is GameObject go && go.name.StartsWith("Story_")))
                    UnityEventTools.RemovePersistentListener(evt, i);
            }
            EditorUtility.SetDirty(owner);
        }

        static void SetStrings(SerializedProperty array, IReadOnlyList<string> values)
        {
            array.arraySize = values.Count;
            for (var i = 0; i < values.Count; i++)
                array.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
