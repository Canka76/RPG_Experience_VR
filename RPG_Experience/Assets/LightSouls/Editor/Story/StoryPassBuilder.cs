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
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Story pass for the delivery build: "Işıkköy'ün Son Işığı".
    /// MainMenu = the VR main menu (build index 0, <see cref="MainMenuBuilder"/>): Başla starts a fresh run at the village start.
    /// AnaScene = the village (Bilge Usta and three villagers talk; door to Usta's courtyard; forest gate). Hub = Usta's courtyard
    /// (quest, gear, dummy; the ending plays there when the mine quest is turned in; its gate leads back to the village).
    /// WolfArena = the Dark Forest (trees, fog) with the Alpha Wolf boss after the last wave, reached through the village forest gate.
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
            "Avluma hoş geldin. Seni burada ormana hazırlayacağım.",
            "Karanlık kurtları çıldırttı. Başlarında gölgeye bürünmüş bir Alfa Kurt var.",
            "Soldaki raftan kılıcı ve Işık Asası'nı al. Kurtlar hızlıdır, yakından saldırır; onlara en iyi cevap keskin bir kılıçtır. İksirler de aynı rafta.",
            "Kılıcı bıraktığında sol kalçana, asayı bıraktığında sağ kalçana yerleşir. Çekmek için elini kalçana götür ve kavra; geri koymak için oraya getir ve bırak. Düşürürsen kendiliğinden geri gelir.",
            "Asayla tetiği basılı tutup ters üçgen çiz ve bırak: ateş topu. Önce sağdaki kuklada dene.",
            "İksirleri de al. Karnının önüne getirip bırak: kemerine takılır ve seninle gelir. İçmek için kemerden kavra, ağzına götür ve eğ.",
            "Hazır olduğunda arkandaki kapıdan köye çık. Köyün kenarındaki orman kapısı artık sana açık. Alfa'yı yen ve ışığı geri getir."
        };
        static readonly string[] k_UstaAwaitingGear = { "Önce raftan kılıcı ve asayı al. Yolda ikisine de ihtiyacın olacak." };
        static readonly string[] k_UstaActive = { "Köyün orman kapısı artık açık. Avludan çık, tabelayı takip et. Kurtları dağıt, Alfa'yı yen ve bana dön." };

        // Bilge Usta in the village, once the quest has moved on (QuestStageLines swaps them in when the village loads).
        static readonly string[] k_VillageUstaActive =
        {
            "Hazırsın. Orman kapısı köyün kenarında, üstünde tabelası var.",
            "Kurtları dağıt, Alfa'yı yen. Sonra avluma dön."
        };
        static readonly string[] k_VillageUstaCleared =
        {
            "Ormandan uluma gelmiyor artık. Başardın!",
            "Ama gökyüzü hâlâ kapalı, fark ettin mi? Avluma gel, anlatmam gereken bir şey var."
        };
        static readonly string[] k_VillageUstaDungeon =
        {
            "Eski madenin kapısı köyün öbür ucunda, üstünde tabelası var. Asanı yanından ayırma.",
            "Unutma: koridorda dövüş, kristal fırlatanları uzaktan ateşle indir. Grukk vurmadan önce durur, o an geri çekil.",
            "Gölge Kalbi'ni kır. Hem goblinler hem ışık geri döner."
        };
        static readonly string[] k_VillageUstaDungeonCleared =
        {
            "Hissediyor musun? Güneş bulutları yırtıyor!",
            "Avluma gel, kahraman. Son sözüm seni orada bekliyor."
        };
        static readonly string[] k_VillageUstaFinished = { "Işık geri döndü, goblinler de kendine geldi. Işıkköy seni hiç unutmayacak." };

        const string k_CourtyardName = "Usta'nın Avlusu";
        public const string VillageSceneName = "AnaScene";
        /// <summary>Where a new run from the main menu starts: the village rig's own place.</summary>
        public const string VillageStartSpawn = "village-start";
        const string k_VillageStartRoot = "Story_VillageStart";
        const string k_EndingRoot = "Story_Ending";
        const string k_ForestGateRoot = "Story_ForestGate";
        const string k_FromForestSpawn = "village-from-forest";
        const string k_MineGateRoot = "Story_MineGate";
        public const string FromDungeonSpawn = "village-from-dungeon";
        public const string DungeonEntrySpawn = "dungeon-entry";
        public const string DungeonSceneName = "Dungeon";
        // The wolf turn-in: reward, the goblins' story and Usta's tactics for the mine. Finishing it opens the mine gate.
        static readonly string[] k_UstaCleared =
        {
            "Alfa Kurt düştü! Işıkköy sana borçlu, kahraman. Ama gökyüzü hâlâ kapalı.",
            "Kurtları çıldırtan Alfa değildi. Karanlık daha derinden, köyün eski madeninden geliyor.",
            "Madende goblinler yaşar. Yıllarca bize kristal getirdiler, ekmek götürdüler. İyi komşulardı.",
            "Reisleri Grukk fazla derin kazdı ve kara bir kristal buldu: Gölge Kalbi. Karanlığı ormana sızdı, kurtları çıldırttı.",
            "Goblinleri ise taşa çevirdi, sırtlarında kristal büyüttü. Kurtlar köye dayanınca bunu bizim işimiz sandılar. Artık bizi düşman biliyorlar.",
            "Kristali kılıç kırmaz, ancak ışık kırar. Orada Işık Asası en büyük silahın olacak.",
            "Asa sağ kalçanda: elini sağ kalçana götür ve kavra. Tetiği basılı tutup ters üçgen çiz ve bırak: ateş topu.",
            "Dinle: dar koridorlarda dövüş, tek tek gelsinler. İri yumruklular ağır vurur; yaklaşmadan ateşle, yaklaşırlarsa geri çekil.",
            "Kristal fırlatanları önce yak, uzaktan seni yıpratırlar. Grukk vurmadan önce bir an durur: o an geri çekil, sütunların arkasına saklan ve oradan ateş et.",
            "Gölge Kalbi'ni kırarsan karanlık dağılır, goblinler uyanır ve güneş geri döner. Maden kapısı artık açık. Asanı hazırla ve git, kahraman."
        };
        static readonly string[] k_UstaTurnedIn = { "Maden kapısı köyün öbür ucunda. Gölge Kalbi'ni kır, ışığı geri getir." };
        static readonly string[] k_UstaDungeonActive =
        {
            "Maden kapısı köyün öbür ucunda, tabelayı takip et. Ateş topunu kuklada denemeyi unutma.",
            "Koridorda dövüş, kristal fırlatanları önce yak. Grukk durunca geri çekil, sütunların arkasından ateş et."
        };
        // The mine turn-in, the last conversation: Usta takes the player on as his apprentice, then the ending plays (StoryEnding).
        static readonly string[] k_UstaDungeonCleared =
        {
            "Gölge Kalbi kırıldı... Güneşi görüyor musun? Yıllardır bu kadar parlak olmamıştı.",
            "Grukk'un taş kabuğu çatladı. Altından yorgun, yaşlı bir goblin çıktı. Bu sabah özür dilemeye geldiler.",
            "Seni avlumda ilk gördüğümde elinde bir kılıç bile yoktu. Şimdi ateşi çiziyor, karanlığı kırıyorsun.",
            "Yıllardır bir çırak arıyordum: sabırlı elli, cesur yürekli biri. Aradığım sensin.",
            "Kabul edersen bu avlu artık senin de evin. Bugünden sonra benim çırağımsın.",
            "Işıkköy'ün ışığı sensin, çırağım. Teşekkürler. Şimdi dinlen; ilk dersimiz yarın, gün doğarken."
        };
        static readonly string[] k_UstaFinished = { "Işık geri döndü, çırağım. Köyümüz de, madendeki dostlarımız da artık güvende." };

        struct Villager
        {
            public string Name, Model;
            public string[] Lines;
            // After the wolves (back from the forest), once the mine is open, and at the end (each in their own voice).
            public string[] WolfCleared, Dungeon, Finished;
        }

        const string k_VillageScene = "Assets/Sahne Dosyaları/AnaScene.unity";
        const string k_VillageModel = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Baslangic_Koyu.fbx";
        const float k_NpcPivotHeight = 1.45f;   // WorkshopNpc's pivot sits at head height (its capsule reaches 1.35 m below it)
        // How far in front of the character's chest the talk point sits. Its panel is a further 0.17 m out, so the box
        // floats just in front of the body (it must not cut into the character) without standing in the middle of the street.
        const float k_NpcTalkGap = 0.06f;

        static readonly Villager[] k_Villagers =
        {
            new Villager
            {
                Name = "Bilge Usta", Model = "Sorcerer/Sorcerer.fbx",
                Lines = new[]
                {
                    "Sonunda geldin, yolcu! Işıkköy'e hoş geldin.",
                    "Ormanın ışığı her gece biraz daha sönüyor. Kurtlar köyümüzün kapısına dayandı.",
                    "Önce köylülerle konuş, sonra avluma gel. Seni orada savaşa hazırlayacağım.",
                    "Avlumun kapısı şurada, üstünde tabelası var. Tokmağı tut, kapıyı aç ve geç.",
                    "Ormana köyün kenarındaki kapıdan gidilir. Ama seni hazırlamadan o kapı açılmaz."
                }
                // Bilge Usta's later lines are k_VillageUsta*.
            },
            new Villager
            {
                Name = "Demirci", Model = "Black Smith/BlackSmith.fbx",
                Lines = new[]
                {
                    "Ustanın avlusundaki kılıcı ben dövdüm. Kurt dişinden serttir, merak etme.",
                    "Kılıcı kavra ve güçlü savur. Hafif dokunuş kurdu durdurmaz.",
                    "Alfa Kurt'un derisi kalındır. Vur ve geri çekil, sakın arkanı dönme."
                },
                WolfCleared = new[]
                {
                    "Ha! Alfa'nın derisi kalındı ama benim kılıcım daha sertmiş!",
                    "Usta seni avlusunda bekliyor. Yüzünden anladım, iş daha bitmedi."
                },
                Dungeon = new[]
                {
                    "Goblinler mi? Yıllarca bana madenden cevher getirdiler. Şimdi taşa dönmüşler, öyle diyorlar.",
                    "Usta sana asa vermiş, iyi. Ama kılıcımı da yanında taşı; iri olanlar dibine girerse güçlü savur ve çekil.",
                    "Git de şu kara kristali paramparça et. Örsüm seni bekliyor!"
                },
                Finished = new[] { "Madenden yine cevher geliyor. Sana yeni bir kılıç dövmeye başladım bile!" }
            },
            new Villager
            {
                Name = "Tüccar", Model = "Merchant/Merchant.fbx",
                Lines = new[]
                {
                    "Ustanın rafında iksirler var. Kırmızı şişe can, mavi şişe mana verir.",
                    "Şişeyi kavra, ağzına götür ve eğ. Biraz bekle, etkisini hissedeceksin.",
                    "Işık geri dönerse dükkânım yine açılır. Sana güveniyoruz!"
                },
                WolfCleared = new[]
                {
                    "Kurtlar gitti mi? Harika! Yollar açılınca kervanlar da döner.",
                    "Ama Usta'nın yüzü hâlâ asık. Önce avluya uğra."
                },
                Dungeon = new[]
                {
                    "Goblinler en iyi müşterilerimdi. Kristal verirler, ekmekle ip alırlardı.",
                    "Asa mana yer, unutma: mavi şişeler seni ateşte tutar. Can azalınca geri çekil, kırmızıyı iç, sonra yeniden dal.",
                    "Gölge Kalbi'ni kırarsan sana ömür boyu indirim! Söz."
                },
                Finished = new[] { "Dükkânım yeniden açıldı, ilk müşterilerim de goblinler! Senin sayende, kahraman." }
            },
            new Villager
            {
                Name = "Terzi", Model = "Tailor/Tailor.fbx",
                Lines = new[]
                {
                    "Dün gece ormandan korkunç bir uluma geldi. Herkes kapısını kilitledi.",
                    "Eskiden orman geceleri parlardı. Şimdi Alfa Kurt o ışığı yutuyor.",
                    "Sol bileğine bak: can ve mana orada. Kırmızı biterse geri çekil!"
                },
                WolfCleared = new[]
                {
                    "Dün gece ilk kez rahat uyudum. Uluma kesildi, teşekkür ederim!",
                    "Ama bulutlar hâlâ dağılmadı. Bilge Usta seni avlusunda arıyordu."
                },
                Dungeon = new[]
                {
                    "Goblin çocukları eskiden kapıma gelir, kumaş artığı isterdi. Kötü değiller, inan bana.",
                    "Kristal fırlatanlar uzaktan vurur. Siper al ve önce onları ateşinle sustur.",
                    "Onları kurtar. Ve kendine dikkat et, olur mu?"
                },
                Finished = new[] { "Gökyüzü masmavi! Sana güneş renginde bir pelerin dikiyorum." }
            },
        };

        // ------------------------------------------------------------------ menu
        [MenuItem("LightSouls/Story/Build Full Story Pass (Village + Hub + Forest + Mine + Menu)")]
        static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildQuestText();
            BuildVillage();
            BuildHub();
            BuildArena();
            DungeonBuilder.Build();
            MainMenuBuilder.Build();
            SetBuildScenes();
            PlayFromMainMenu.Enabled = true;   // Play starts in the main menu, like the built game
            // The rebuilt mine has no lightmaps: its torches are baked lights, so without a bake it is lit by the violet
            // ambient alone (everything pink). Bake it now; the scene saves itself when the bake finishes.
            DungeonBuilder.OpenAndBake();
            Debug.Log("[Story] Done. MainMenu, AnaScene (village), Hub (workshop), WolfArena (forest) and Dungeon (old mine) were saved. " +
                      "The mine's lighting is baking now (progress bar bottom right): keep the Dungeon scene open until it finishes. " +
                      "MainMenu is build index 0, and Play starts there from any scene (switch it off with 'LightSouls/Story/Play From Main Menu').");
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
                "Usta'nın avlusunda Bilge Usta'yla konuş ve raftan kılıcını ve asanı al.",
                "Köyün orman kapısından geç ve kurt sürüsünü kılıcınla dağıt.",
                "Alfa Kurt'u yen.",
                "Avluya dön ve Bilge Usta'ya haber ver."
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

            DestroyNamed("Story_VillageNpcs", "Story_WorkshopDoor", "Story_TitleBanner", k_ForestGateRoot, k_MineGateRoot, k_VillageStartRoot);
            RemoveExtraVillageColliders();
            AddWristStatus(origin);
            AddVillageStart(origin);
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
                // Measured on the baked mesh: a SkinnedMeshRenderer's own bounds are a loose box around its bones
                // (the sorcerer's reached well past his robe and staff).
                if (TryGetMeshBounds(character, character, out var cb))
                    depth = Mathf.Max(0.15f, cb.max.z * character.lossyScale.z);
                var npc = (GameObject)PrefabUtility.InstantiatePrefab(npcPrefab, root);
                npc.name = "Talk_" + v.Name;
                npc.transform.SetPositionAndRotation(
                    character.position + front * (depth + k_NpcTalkGap) + Vector3.up * k_NpcPivotHeight,
                    Quaternion.LookRotation(-front));
                HidePlaceholder(npc.transform);

                var dialogue = npc.GetComponentInChildren<NpcDialogue>(true);
                var so = new SerializedObject(dialogue);
                SetStrings(so.FindProperty("m_Lines"), v.Lines);
                so.FindProperty("m_Viewer").objectReferenceValue = viewer;
                so.ApplyModifiedPropertiesWithoutUndo();
                SetSpeaker(npc, v.Name);
                var isUsta = v.Name == "Bilge Usta";
                if (isUsta)
                    usta = character;
                // Every villager moves on with the story (their Intro lines are the dialogue's own).
                var stageLines = new SerializedObject(npc.AddComponent<QuestStageLines>());
                stageLines.FindProperty("m_Dialogue").objectReferenceValue = dialogue;
                if (isUsta)
                    SetStrings(stageLines.FindProperty("m_ActiveLines"), k_VillageUstaActive);
                SetStrings(stageLines.FindProperty("m_ClearedLines"), isUsta ? k_VillageUstaCleared : v.WolfCleared ?? v.Lines);
                SetStrings(stageLines.FindProperty("m_DungeonActiveLines"), isUsta ? k_VillageUstaDungeon : v.Dungeon ?? v.Lines);
                SetStrings(stageLines.FindProperty("m_DungeonClearedLines"), isUsta ? k_VillageUstaDungeonCleared : v.Finished ?? v.Lines);
                SetStrings(stageLines.FindProperty("m_FinishedLines"), isUsta ? k_VillageUstaFinished : v.Finished ?? v.Lines);
                stageLines.ApplyModifiedPropertiesWithoutUndo();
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
            BuildQuestGate(usta, "Orman", k_ForestGateRoot, "WolfArena", "wolf-entry", k_FromForestSpawn, QuestStageGate.Route.Forest, "Orman Yolu", null);
            BuildQuestGate(usta, "Zindan", k_MineGateRoot, DungeonSceneName, DungeonEntrySpawn, FromDungeonSpawn, QuestStageGate.Route.Mine, "Eski Maden", QuestStageGate.MineTexts);
            var gate = GameObject.Find(k_ForestGateRoot);
            VillageSurroundingsBuilder.BuildMountains(gate != null ? gate.transform.position : (Vector3?)null);
            VillageSurroundingsBuilder.AddWeather("VillageGloomSkybox");

            // Old prototype props: the real sword, staff and training target are in Usta's workshop.
            foreach (var name in new[] { "SwordPlaceholder", "TargetDummy", "Spell System" })
            {
                var go = GameObject.Find(name);
                if (go != null)
                    go.SetActive(false);
            }

            Debug.Log(VillageGroundBuilder.Build(scene));       // blended meadow and roads instead of the stretched quad
            Debug.Log(SceneLookDirector.ApplyToActiveScene());   // graphics look (sky, light, fog, grade); survives rebuilds
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Story] AnaScene saved: 4 talking villagers, Usta's courtyard door and the forest gate.");
        }

        const string k_HouseDoorName = "Story_UstaHouseDoor";

        /// <summary>A spawn point where the village rig stands, facing its way: a new run from the main menu starts there.</summary>
        static void AddVillageStart(Unity.XR.CoreUtils.XROrigin origin)
        {
            if (origin == null)
                return;
            var spawn = new GameObject(k_VillageStartRoot).AddComponent<SpawnPoint>();
            spawn.transform.SetPositionAndRotation(origin.transform.position, Quaternion.LookRotation(Flat(origin.transform.forward)));
            var so = new SerializedObject(spawn);
            so.FindProperty("m_Id").stringValue = VillageStartSpawn;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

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
            var sign = CreateBanner("Sign", k_CourtyardName, font, doorCenter + Vector3.up * (db.size.y + 0.45f) + normal * 0.15f,
                facePlayer, new Color(1f, 0.85f, 0.45f));
            sign.transform.SetParent(root, true);
            sign.GetComponent<TextMeshPro>().fontSize = 2.5f;

            // Knocker on the latch side (opposite the hinge), just outside the wall.
            AddOpenHandle(door, root, doorCenter + widthAxis * (halfWidth + 0.45f) + normal * 0.2f + Vector3.up * 1.15f, facePlayer, font);

            // Leaving the courtyard puts the player on the street in front of this door, facing away from it.
            AddSpawnPoint(root, WorkshopRoomBuilder.CourtyardReturnSpawn, doorCenter + normal * 2.2f, Quaternion.LookRotation(normal));

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeTransform = root;
            Debug.Log($"[Story] '{(houses.Length > 0 ? house.name : "house")}' is now the door to Usta's courtyard. Door panel: {panel.name} at {panel.bounds.center}.");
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

        /// <summary>
        /// The village's own forest gate (Gate_Orman beam and board, Exit_Orman trigger in the village model) becomes the way
        /// to the Dark Forest: a SceneTransitionDoor that QuestStageGate opens once Usta has given the quest and a weapon was
        /// taken. An invisible barrier just past it keeps the player in the village while it is shut, and the player comes
        /// back from the forest just inside it.
        /// </summary>
        static void BuildQuestGate(Transform usta, string exitSuffix, string rootName, string targetScene, string targetSpawn,
            string returnSpawn, QuestStageGate.Route route, string signTitle, string[] texts)
        {
            var exit = GameObject.Find("Exit_" + exitSuffix);
            if (exit == null)
            {
                Debug.LogWarning($"[Story] 'Exit_{exitSuffix}' (a village exit) not found: no {signTitle} gate built.");
                return;
            }

            var exitPos = exit.transform.position;
            var fountain = GameObject.Find("Fountain_Basin");
            var villageCenter = fountain != null ? fountain.transform.position : usta != null ? usta.position : Vector3.zero;
            var outward = Flat(exitPos - villageCenter);
            if (outward == Vector3.zero)
                outward = Vector3.forward;

            // Square the gate up with the Gate_Orman beam: it spans the road, so the way out is along its short side.
            var width = 3.2f;
            var gateParts = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.name.StartsWith("Gate_" + exitSuffix)).ToArray();
            if (gateParts.Length > 0)
            {
                var gb = gateParts.Skip(1).Aggregate(gateParts[0].bounds, (b, r) => { b.Encapsulate(r.bounds); return b; });
                var across = gb.size.x >= gb.size.z ? Vector3.forward : Vector3.right;
                outward = Vector3.Dot(outward, across) >= 0f ? across : -across;
                width = Mathf.Clamp(Mathf.Max(gb.size.x, gb.size.z), 2.5f, 6f);
                exitPos = new Vector3(gb.center.x, exitPos.y, gb.center.z);
            }
            var side = Vector3.Cross(Vector3.up, outward);

            var root = new GameObject(rootName).transform;
            root.SetPositionAndRotation(FloorAt(exitPos), Quaternion.LookRotation(outward));   // local -Z faces the village

            var trigger = root.gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            // Tall and deep: from below the road to well over the head, so the body and the headset both get in.
            trigger.center = new Vector3(0f, 1f, -0.2f);
            trigger.size = new Vector3(width, 4f, 1.8f);

            var door = root.gameObject.AddComponent<SceneTransitionDoor>();
            var doorSo = new SerializedObject(door);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LightSouls/Prefabs/World/TransitionDoor.prefab");
            var templateDoor = template != null ? template.GetComponent<SceneTransitionDoor>() : null;
            if (templateDoor != null)
                doorSo.CopyFromSerializedProperty(new SerializedObject(templateDoor).FindProperty("m_Fade"));
            doorSo.FindProperty("m_TargetScene").stringValue = targetScene;
            doorSo.FindProperty("m_SpawnPointId").stringValue = targetSpawn;
            doorSo.FindProperty("m_RequireOpen").boolValue = true;
            doorSo.ApplyModifiedPropertiesWithoutUndo();

            var barrier = new GameObject("Barrier").AddComponent<BoxCollider>();
            barrier.transform.SetParent(root, false);
            barrier.center = new Vector3(0f, 1.5f, 1.0f);
            barrier.size = new Vector3(width + 1f, 5f, 0.3f);

            // A sign post beside the gate, on the village side: what the gate is and why it is shut.
            var font = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(t => t.font).FirstOrDefault(f => f != null);
            var postPos = FloorAt(root.position + side * (width * 0.5f + 0.7f) - outward * 0.5f);
            var wood = EditorAssetUtility.GetOrCreateMaterial("M_Story_Handle", new Color(0.55f, 0.35f, 0.15f));
            var post = new GameObject("Sign Post").transform;
            post.SetParent(root, false);
            post.SetPositionAndRotation(postPos, root.rotation);
            EditorAssetUtility.CreatePart("Post", PrimitiveType.Cube, post, new Vector3(0f, 0.8f, 0.04f), new Vector3(0.1f, 1.6f, 0.1f), wood, keepCollider: true);
            EditorAssetUtility.CreatePart("Board", PrimitiveType.Cube, post, new Vector3(0f, 1.6f, 0f), new Vector3(1.5f, 0.6f, 0.04f), wood, keepCollider: false);
            var label = CreateBanner("Gate Sign", signTitle, font, postPos + Vector3.up * 1.6f - outward * 0.03f,
                Quaternion.LookRotation(outward), new Color(1f, 0.85f, 0.45f)).GetComponent<TextMeshPro>();
            label.transform.SetParent(post, true);
            label.fontSize = 1.4f;
            label.rectTransform.sizeDelta = new Vector2(1.4f, 0.55f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.5f;
            label.fontSizeMax = 1.4f;

            var gate = new SerializedObject(root.gameObject.AddComponent<QuestStageGate>());
            gate.FindProperty("m_Door").objectReferenceValue = door;
            gate.FindProperty("m_Label").objectReferenceValue = label;
            gate.FindProperty("m_Route").enumValueIndex = (int)route;
            if (texts != null && texts.Length == 4)
            {
                gate.FindProperty("m_LockedText").stringValue = texts[0];
                gate.FindProperty("m_NoGearText").stringValue = texts[1];
                gate.FindProperty("m_OpenText").stringValue = texts[2];
                gate.FindProperty("m_DoneText").stringValue = texts[3];
            }
            gate.ApplyModifiedPropertiesWithoutUndo();

            // Back from beyond the gate: inside it, facing the village. The roads to the gates run at a slant between
            // fences, so the spawn goes toward the village centre (along the road), not straight in from the gate.
            var inward = Flat(villageCenter - root.position);
            if (inward == Vector3.zero)
                inward = -outward;
            AddSpawnPoint(root, returnSpawn, PickReturnSpot(root.position, inward), Quaternion.LookRotation(inward));
            Debug.Log($"[Story] {signTitle} gate built at {root.position} (faces {outward}, {width:0.#} m wide) → {targetScene}.");
        }

        /// <summary>
        /// A fixed spot just inside a gate for the player coming back: on the village side of every fence (a clear line at
        /// knee height to a point just inside the gate, so not out beyond the lane's fence), as far from fences and walls as
        /// the lane allows, about 3.5 m in. The gates sit in fenced lanes at a slant: straight in from the gate, the spawn
        /// stood on the lane's fence, and the game's search for clear ground then put the player outside the fence.
        /// </summary>
        static Vector3 PickReturnSpot(Vector3 gate, Vector3 inward)
        {
            Physics.SyncTransforms();
            var side = Vector3.Cross(Vector3.up, inward);
            var inner = FloorAt(gate + inward * 1.2f) + Vector3.up * 0.5f;
            var best = FloorAt(gate + inward * 3.5f);
            var bestScore = float.NegativeInfinity;
            for (var f = 2f; f <= 6f; f += 0.5f)
            {
                for (var s = -4f; s <= 4f; s += 0.5f)
                {
                    var p = FloorAt(gate + inward * f + side * s);
                    var knee = p + Vector3.up * 0.5f;
                    if (Physics.Linecast(inner, knee, out _, ~0, QueryTriggerInteraction.Ignore) ||
                        Physics.Linecast(knee, inner, out _, ~0, QueryTriggerInteraction.Ignore))
                        continue;   // a fence or wall in between: the other side of it
                    var score = Mathf.Min(Clearance(p), 1.5f) * 4f - Mathf.Abs(f - 3.5f) - Mathf.Abs(s) * 0.3f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = p;
                    }
                }
            }
            if (float.IsNegativeInfinity(bestScore))
                Debug.LogWarning($"[Story] No clear spot found inside the gate at {gate}; the return spawn goes 3.5 m in.");
            return best;
        }

        /// <summary>How far (up to 2 m) a standing body at <paramref name="floor"/> is from the nearest solid collider.</summary>
        static float Clearance(Vector3 floor)
        {
            for (var r = 0.25f; r <= 2f; r += 0.25f)
                if (Physics.CheckCapsule(floor + Vector3.up * (r + 0.1f), floor + Vector3.up * Mathf.Max(r + 0.1f, 1.7f), r, ~0, QueryTriggerInteraction.Ignore))
                    return r - 0.25f;
            return 2f;
        }

        /// <summary>The walkable floor under <paramref name="point"/> (the village Ground or any solid collider), else the point itself.</summary>
        static Vector3 FloorAt(Vector3 point)
        {
            Physics.SyncTransforms();
            if (TryFloor(point, out var y))
                return new Vector3(point.x, y, point.z);

            // Nothing straight below (a road strip without its own collider): take the ground around it.
            var found = new List<float>();
            for (var ring = 1; ring <= 3; ++ring)
            {
                for (var i = 0; i < 8; ++i)
                {
                    var a = i * Mathf.PI / 4f;
                    if (TryFloor(point + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.5f * ring), out var around))
                        found.Add(around);
                }
                if (found.Count > 0)
                    break;
            }
            if (found.Count == 0)
                return point;
            found.Sort();
            return new Vector3(point.x, found[found.Count / 2], point.z);
        }

        static bool TryFloor(Vector3 point, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(point + Vector3.up * 6f, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore);
            // The highest surface that is not overhead (gate beams, branches): at most 2 m above the guess. The village's
            // COL_* colliders are fences, walls and trunks, never floors: the forest gate stands on a fence, and taking
            // its top put the gate and the return spawn 1.4 m up, on the fence.
            var best = float.NegativeInfinity;
            foreach (var hit in hits)
            {
                if (hit.collider.name.StartsWith("COL_"))
                    continue;
                if (hit.point.y <= point.y + 2f && hit.point.y > best && hit.normal.y > 0.5f)
                    best = hit.point.y;
            }
            if (float.IsNegativeInfinity(best))
                return false;
            y = best;
            return true;
        }

        static void AddSpawnPoint(Transform parent, string id, Vector3 position, Quaternion rotation)
        {
            var spawn = new GameObject("Spawn " + id).AddComponent<SpawnPoint>();
            spawn.transform.SetParent(parent, true);
            spawn.transform.SetPositionAndRotation(position, rotation);
            var so = new SerializedObject(spawn);
            so.FindProperty("m_Id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetBuildScenes()
        {
            // The main menu first: a build starts there. Only the story's scenes: test and sample scenes stay out of the build.
            var wanted = new[] { MainMenuBuilder.ScenePath, k_VillageScene, k_HubScene, k_ArenaScene, DungeonBuilder.ScenePath }.Where(p => AssetDatabase.LoadAssetAtPath<SceneAsset>(p) != null).ToArray();
            EditorBuildSettings.scenes = wanted.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            AssetDatabase.SaveAssets();   // writes ProjectSettings/EditorBuildSettings.asset now
            Debug.Log("[Story] Build scene list: " + string.Join(" → ", wanted.Select(System.IO.Path.GetFileNameWithoutExtension)));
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

        /// <summary>
        /// A slim body capsule so the player bumps into the villager. Rebuilt every run, from the baked mesh: the loose
        /// skinned-mesh bounds made the sorcerer's a fat ball that swallowed his talk point, so the ray hit his body instead.
        /// </summary>
        static void AddBodyCollider(Transform character)
        {
            foreach (var old in character.GetComponents<CapsuleCollider>())
                Object.DestroyImmediate(old);
            if (!TryGetMeshBounds(character, character, out var b))
                return;
            var scale = Mathf.Max(0.0001f, Mathf.Abs(character.lossyScale.x));
            var capsule = character.gameObject.AddComponent<CapsuleCollider>();
            // The capsule runs along whichever local axis points up in the world (the models are not all Y-up).
            var up = character.InverseTransformDirection(Vector3.up);
            var axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) && Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : Mathf.Abs(up.y) >= Mathf.Abs(up.z) ? 1 : 2;
            var across = new List<float>();
            for (var i = 0; i < 3; ++i)
                if (i != axis)
                    across.Add(b.extents[i]);
            capsule.direction = axis;
            capsule.center = b.center;
            capsule.radius = Mathf.Clamp(Mathf.Min(across[0], across[1]) * 0.8f, 0.1f / scale, 0.25f / scale);
            capsule.height = Mathf.Max(b.size[axis], capsule.radius * 2f);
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
            SetStrings(giverSo.FindProperty("m_DungeonActiveLines"), k_UstaDungeonActive);
            SetStrings(giverSo.FindProperty("m_DungeonClearedLines"), k_UstaDungeonCleared);
            SetStrings(giverSo.FindProperty("m_FinishedLines"), k_UstaFinished);
            giverSo.FindProperty("m_WolfDoor").objectReferenceValue = null;   // the courtyard gate leads to the village and is always open
            // Sword and staff are both starting gear: the staff waits on the rack next to the sword, not as the wolves' reward.
            giverSo.FindProperty("m_RewardGear").arraySize = 0;
            var gearList = giverSo.FindProperty("m_Gear");
            for (var i = 0; i < gearList.arraySize; ++i)
                if (gearList.GetArrayElementAtIndex(i).objectReferenceValue is Component gear)
                    gear.gameObject.SetActive(true);
            giverSo.ApplyModifiedPropertiesWithoutUndo();

            var ustaSo = new SerializedObject(usta);
            SetStrings(ustaSo.FindProperty("m_Lines"), k_UstaIntro);
            ustaSo.ApplyModifiedPropertiesWithoutUndo();
            var viewer = ustaSo.FindProperty("m_Viewer").objectReferenceValue as Transform;
            SetSpeaker(usta.gameObject, "Bilge Usta");
            WorkshopRoomBuilder.Build(usta.transform);   // closed room, everything in walking order
            ReplaceVisual(usta.transform, $"{k_Characters}/Sorcerer/Sorcerer.fbx", $"{k_Characters}/Sorcerer/S_Idle.controller", $"{k_Characters}/Sorcerer/Sorcerer.mat");   // after the move: feet on this spot's floor

            DestroyNamed("Story_Villagers", "Story_TitleBanner", "Story_EndingBanner", k_EndingRoot);
            // The ending (closing words, credits, back to the main menu) plays when the mine quest is turned in.
            var ending = BuildEnding();

            CleanEvent(giver.Accepted, giver);
            CleanEvent(giver.TurnedIn, giver);
            CleanEvent(giver.Finished, giver);
            UnityEventTools.AddVoidPersistentListener(giver.Finished, ending.Play);
            EditorUtility.SetDirty(giver);

            RenameSigns("Kurt Arenas", "Karanlık Orman");
            VillageSurroundingsBuilder.AddWeather("HubGloomSkybox");   // open sky: the same overcast as the village until the turn-in
            Debug.Log(SceneLookDirector.ApplyToActiveScene());   // graphics look (sky, light, fog, grade); survives rebuilds

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Story] Hub saved: Bilge Usta's workshop dialogue and the ending (closing words, credits, main menu).");
        }

        /// <summary>The ending's stage and sequence (<see cref="StoryEnding"/>); it finds the player's head when it plays.</summary>
        static StoryEnding BuildEnding()
        {
            var ending = new GameObject(k_EndingRoot).AddComponent<StoryEnding>();
            var so = new SerializedObject(ending);
            TransitionFadeTemplate.CopyInto(so, fadeOutSeconds: 2f, fadeInSeconds: 1.2f);
            so.FindProperty("m_MenuScene").stringValue = MainMenuBuilder.SceneName;
            so.ApplyModifiedPropertiesWithoutUndo();
            StoryEndingLayout.Build(ending, WorldUiStyles.Create(), WorldUiStyles.LoadCredits());
            return ending;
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
            RenameSigns("Atölyeye Dön", "Köye Dön");
            CombatFeedbackSetup.AddPlayerDamageFeedback(Object.FindFirstObjectByType<LightSouls.Player.PlayerStats>(FindObjectsInactive.Include));
            Debug.Log(SceneLookDirector.ApplyToActiveScene());   // graphics look (sky, light, fog, grade); survives rebuilds

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Story] WolfArena saved: forest, fog, Alpha Wolf boss (wakes after the last wave).");
        }

        const float k_ArenaHalf = 8.6f;   // ArenaBoundary walls; the floor reaches 9 m
        // The way in and out: a short path south out of the clearing, with a fence gate at its end (like the village's).
        const float k_PathGateZ = -14.6f;
        const float k_PathSpawnZ = -6.4f;   // in the clearing: the path stays barred until the wolves are dead
        const float k_PathHalfWidth = 1.4f;

        /// <summary>
        /// The way back to the village goes to the middle of the south edge (between two rocks, not in the open), and the
        /// player arrives just inside it facing the arena. Carried gear arrives in the player's holsters, so the rack is hidden.
        /// </summary>
        static void PlaceArenaEntrance(Vector3 center, SpawnPoint entry)
        {
            var spawn = center + new Vector3(0f, 0f, k_PathSpawnZ);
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
                .FirstOrDefault(d => d.TargetScene == "Hub" || d.TargetScene == "AnaScene");
            if (door != null)
            {
                // The forest path leads back to the village's forest gate (the player came in through it), not into the courtyard.
                var doorSo = new SerializedObject(door);
                doorSo.FindProperty("m_TargetScene").stringValue = "AnaScene";
                doorSo.FindProperty("m_SpawnPointId").stringValue = k_FromForestSpawn;
                doorSo.ApplyModifiedPropertiesWithoutUndo();
                door.gameObject.name = "Köy Yolu";
                // At the end of the forest path, in the fence gate BuildForestPath puts there; walk-in side (-Z) faces the arena.
                door.transform.SetPositionAndRotation(center + new Vector3(0f, 0f, k_PathGateZ), Quaternion.Euler(0f, 180f, 0f));
                // The castle door does not belong in a forest: only its trigger and sign are used.
                foreach (Transform child in door.transform)
                    if (child.name == "Visual" || child.name == "FrameColliders")
                        child.gameObject.SetActive(false);
                foreach (var text in door.GetComponentsInChildren<TMP_Text>(true))
                {
                    text.text = "Köye Dön";
                    text.transform.localPosition = new Vector3(0f, 1.95f, -0.06f);   // on the gate's hanging board
                    text.transform.localRotation = Quaternion.identity;
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 0.5f;
                    text.fontSizeMax = 2f;
                    text.rectTransform.sizeDelta = new Vector2(1.35f, 0.36f);
                    text.color = new Color(1f, 0.88f, 0.6f);
                    EditorUtility.SetDirty(text);
                }
            }

            // No table in the middle of the forest: the player's weapons come along in the inventory on the left hand (PlayerInventory).
            var rack = GameObject.Find("Equipment Rack");
            if (rack != null)
                rack.SetActive(false);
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
                         // South side: open where the path leaves; the path has its own walls (BuildForestPath).
                         (new Vector3(-(k_ArenaHalf + 2f + k_PathHalfWidth + 0.2f) * 0.5f, 1.5f, -k_ArenaHalf - 1f), new Vector3(k_ArenaHalf + 2f - k_PathHalfWidth - 0.2f, 3f, 2f)),
                         (new Vector3((k_ArenaHalf + 2f + k_PathHalfWidth + 0.2f) * 0.5f, 1.5f, -k_ArenaHalf - 1f), new Vector3(k_ArenaHalf + 2f - k_PathHalfWidth - 0.2f, 3f, 2f)),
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

            // Nothing on the path or right beside it (clearance = extra margin on each side).
            bool Blocked(Vector3 local, float clearance) =>
                Mathf.Abs(local.x) < k_PathHalfWidth + clearance && local.z < -k_ArenaHalf + 1.2f && local.z > k_PathGateZ - 2.5f;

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
                if (!Blocked(p, 0.4f))
                    Put(rng.NextDouble() < 0.55 ? rocks : bushes, p, 1.1f, 2.2f, keepColliders: false);
            foreach (var p in Ring(k_ArenaHalf + 2f, 2.4f, 0.7f))
                if (!Blocked(p, 1f))
                    Put(trees, p, 8f, 13f, keepColliders: false);
            foreach (var p in Ring(k_ArenaHalf + 4.2f, 2.6f, 0.9f))
                if (!Blocked(p, 1f))
                    Put(trees, p, 9f, 15f, keepColliders: false);
            // The path leaves the clearing between two big rocks.
            Put(rocks, new Vector3(-k_PathHalfWidth - 1f, 0f, -k_ArenaHalf - 0.4f), 2.2f, 2.6f, keepColliders: false);
            Put(rocks, new Vector3(k_PathHalfWidth + 1f, 0f, -k_ArenaHalf - 0.4f), 2.2f, 2.6f, keepColliders: false);
            // Ferns and stones along its edges.
            for (var z = -k_ArenaHalf - 0.6f; z > k_PathGateZ + 0.4f; z -= 0.9f)
            {
                foreach (var side in new[] { -1f, 1f })
                {
                    var p = new Vector3(side * (k_PathHalfWidth - 0.15f + Rand(0f, 0.5f)), 0f, z + Rand(-0.3f, 0.3f));
                    if (rng.NextDouble() < 0.6)
                        Put(flowers, p, 0.3f, 0.7f, keepColliders: false);
                    else
                        Put(pebbles, p, 0.15f, 0.35f, keepColliders: false);
                }
            }
            BuildForestPath(root);

            // Deep forest out into the fog: dense near the arena so the gaps between trunks are filled with more trunks
            // and undergrowth instead of bare ground and flat fog.
            for (var i = 0; i < 220; i++)
            {
                var a = Rand(0f, Mathf.PI * 2f);
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Lerp(14.5f, 32f, Mathf.Pow((float)rng.NextDouble(), 1.4f));
                if (Blocked(p, 1.5f))
                    continue;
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

        /// <summary>
        /// The forest end of the way to the village: a dirt path south out of the clearing to a wooden fence gate, like the
        /// one the player left the village through. The gate leaf swings open when the return door opens (after the Alpha).
        /// Invisible walls keep the player on the path; it has its own floor, since the arena floor stops at the clearing.
        /// </summary>
        static void BuildForestPath(Transform forest)
        {
            var root = new GameObject("Forest Path").transform;
            root.SetParent(forest, false);
            var pathLength = k_PathGateZ - 0.6f - (-k_ArenaHalf + 0.8f);   // negative: runs south
            var pathMidZ = (-k_ArenaHalf + 0.8f + k_PathGateZ - 0.6f) * 0.5f;

            // Dirt strip (no collider) and the floor under it.
            var dirt = EditorAssetUtility.GetOrCreateMaterial("M_Story_ForestPath", Color.white);
            dirt.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Textures/rocky_trail_diff_2k.jpg"));
            dirt.SetColor("_BaseColor", new Color(0.62f, 0.56f, 0.46f));
            dirt.SetTextureScale("_BaseMap", new Vector2(1f, Mathf.Abs(pathLength) / 2.4f));
            dirt.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(dirt);
            var strip = EditorAssetUtility.CreatePart("Path", PrimitiveType.Plane, root, new Vector3(0f, 0.015f, pathMidZ),
                new Vector3(k_PathHalfWidth * 2f * 0.75f / 10f, 1f, Mathf.Abs(pathLength) / 10f), dirt, keepCollider: false);
            strip.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var floor = new GameObject("Path Floor").AddComponent<BoxCollider>();
            floor.transform.SetParent(root, false);
            floor.center = new Vector3(0f, -0.1f, (-k_ArenaHalf + 0.6f + k_PathGateZ - 1.4f) * 0.5f);
            floor.size = new Vector3(k_PathHalfWidth * 2f + 1f, 0.2f, Mathf.Abs(k_PathGateZ - 1.4f - (-k_ArenaHalf + 0.6f)));

            // Walls along both sides and behind the gate.
            void Wall(string name, Vector3 c, Vector3 size)
            {
                var wall = new GameObject(name).AddComponent<BoxCollider>();
                wall.transform.SetParent(root, false);
                wall.center = c;
                wall.size = size;
            }
            var wallLength = Mathf.Abs(k_PathGateZ - 1f - (-k_ArenaHalf));
            var wallMidZ = (k_PathGateZ - 1f - k_ArenaHalf) * 0.5f;
            Wall("Path Wall L", new Vector3(-k_PathHalfWidth - 0.6f, 1.5f, wallMidZ), new Vector3(1f, 3f, wallLength));
            Wall("Path Wall R", new Vector3(k_PathHalfWidth + 0.6f, 1.5f, wallMidZ), new Vector3(1f, 3f, wallLength));
            Wall("Path Wall End", new Vector3(0f, 1.5f, k_PathGateZ - 1.2f), new Vector3(k_PathHalfWidth * 2f + 2f, 3f, 1f));

            // Fence gate: two posts, a cross beam with a hanging board (the door's "Köye Dön" sign sits on it), a picket leaf.
            var wood = EditorAssetUtility.GetOrCreateMaterial("M_Story_FenceWood", new Color(0.5f, 0.36f, 0.24f));
            wood.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Environments/SunTemple/Content/Textures/wood_tiling_A.tif"));
            wood.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(wood);
            var gate = new GameObject("Fence Gate").transform;
            gate.SetParent(root, false);
            gate.localPosition = new Vector3(0f, 0f, k_PathGateZ);
            const float post = 1.3f;
            foreach (var x in new[] { -post, post })
                EditorAssetUtility.CreatePart("Post", PrimitiveType.Cube, gate, new Vector3(x, 1.25f, 0f), new Vector3(0.16f, 2.5f, 0.16f), wood, keepCollider: true);
            EditorAssetUtility.CreatePart("Beam", PrimitiveType.Cube, gate, new Vector3(0f, 2.38f, 0f), new Vector3(post * 2f + 0.5f, 0.17f, 0.17f), wood, keepCollider: false);
            foreach (var x in new[] { -0.55f, 0.55f })
                EditorAssetUtility.CreatePart("Chain", PrimitiveType.Cube, gate, new Vector3(x, 2.23f, 0f), new Vector3(0.025f, 0.14f, 0.025f), wood, keepCollider: false);
            EditorAssetUtility.CreatePart("Board", PrimitiveType.Cube, gate, new Vector3(0f, 1.95f, 0f), new Vector3(1.5f, 0.42f, 0.05f), wood, keepCollider: false);

            // The leaf hangs on the left post and swings away from the clearing.
            var hinge = new GameObject("Gate Leaf").transform;
            hinge.SetParent(gate, false);
            hinge.localPosition = new Vector3(-post + 0.1f, 0f, 0f);
            var leafWidth = post * 2f - 0.2f;
            foreach (var y in new[] { 0.32f, 0.98f })
                EditorAssetUtility.CreatePart("Rail", PrimitiveType.Cube, hinge, new Vector3(leafWidth * 0.5f, y, 0.03f), new Vector3(leafWidth, 0.09f, 0.045f), wood, keepCollider: false);
            for (var x = 0.08f; x < leafWidth; x += 0.26f)
                EditorAssetUtility.CreatePart("Slat", PrimitiveType.Cube, hinge, new Vector3(x, 0.68f, 0f), new Vector3(0.09f, 1.08f + (Mathf.Abs(x - leafWidth * 0.5f) < 0.5f ? 0.08f : 0f), 0.03f), wood, keepCollider: false);
            var leafBlock = hinge.gameObject.AddComponent<BoxCollider>();
            leafBlock.center = new Vector3(leafWidth * 0.5f, 0.65f, 0f);
            leafBlock.size = new Vector3(leafWidth, 1.3f, 0.12f);

            // Rail fences running off into the trees on both sides.
            foreach (var side in new[] { -1f, 1f })
            {
                for (var i = 0; i < 4; ++i)
                {
                    var x0 = side * (post + 1.7f * i);
                    var x1 = side * (post + 1.7f * (i + 1));
                    var z1 = Mathf.Sin(i + side) * 0.25f;
                    EditorAssetUtility.CreatePart("Fence Post", PrimitiveType.Cube, gate, new Vector3(x1, 0.6f, z1), new Vector3(0.12f, 1.2f, 0.12f), wood, keepCollider: false);
                    var mid = new Vector3((x0 + x1) * 0.5f, 0f, z1 * 0.5f);
                    var dir = new Vector3(x1 - x0, 0f, z1);
                    var rot = Quaternion.LookRotation(Vector3.Cross(dir.normalized, Vector3.up));
                    foreach (var y in new[] { 0.45f, 0.92f })
                        EditorAssetUtility.CreatePart("Fence Rail", PrimitiveType.Cube, gate, mid + Vector3.up * y, new Vector3(dir.magnitude + 0.1f, 0.08f, 0.06f), wood, keepCollider: false, rot);
                }
            }

            // Barricade across the mouth of the path: the way out opens only when the wolves are dead.
            var barricade = new GameObject("Path Barricade").transform;
            barricade.SetParent(root, false);
            barricade.localPosition = new Vector3(0f, 0f, -k_ArenaHalf - 0.2f);
            var barricadeBlock = barricade.gameObject.AddComponent<BoxCollider>();
            barricadeBlock.center = new Vector3(0f, 1.5f, 0f);
            barricadeBlock.size = new Vector3(k_PathHalfWidth * 2f + 0.4f, 3f, 0.4f);
            foreach (var (tilt, y) in new[] { (22f, 0.55f), (-22f, 0.55f), (4f, 1.05f) })
                EditorAssetUtility.CreatePart("Branch", PrimitiveType.Cylinder, barricade, new Vector3(0f, y, 0f),
                    new Vector3(0.11f, k_PathHalfWidth + 0.35f, 0.11f), wood, keepCollider: false, Quaternion.Euler(0f, 0f, 90f + tilt));
            foreach (var x in new[] { -k_PathHalfWidth - 0.05f, k_PathHalfWidth + 0.05f })
                EditorAssetUtility.CreatePart("Stake", PrimitiveType.Cube, barricade, new Vector3(x, 0.6f, 0f), new Vector3(0.12f, 1.2f, 0.12f), wood, keepCollider: false, Quaternion.Euler(0f, 0f, x > 0f ? -8f : 8f));

            // Swing the leaf open and clear the barricade together with the return door.
            var door = Object.FindObjectsByType<SceneTransitionDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(d => d.TargetScene == "AnaScene");
            if (door != null)
            {
                var swing = hinge.gameObject.AddComponent<HingeSwing>();
                var swingSo = new SerializedObject(swing);
                swingSo.FindProperty("m_Panel").objectReferenceValue = hinge;
                swingSo.FindProperty("m_HingeWorld").vector3Value = hinge.position;
                swingSo.FindProperty("m_OpenAngle").floatValue = 100f;   // the free end turns toward -Z: away from the clearing
                swingSo.ApplyModifiedPropertiesWithoutUndo();
                for (var i = door.Opened.GetPersistentEventCount() - 1; i >= 0; --i)
                    if (door.Opened.GetPersistentTarget(i) == null || door.Opened.GetPersistentTarget(i) is HingeSwing || door.Opened.GetPersistentTarget(i) is GameObject)
                        UnityEventTools.RemovePersistentListener(door.Opened, i);
                UnityEventTools.AddVoidPersistentListener(door.Opened, swing.Open);
                UnityEventTools.AddBoolPersistentListener(door.Opened, barricade.gameObject.SetActive, false);
                EditorUtility.SetDirty(door);
            }

            // The art pass's rocks and bushes must not stand on the path.
            var env = GameObject.Find("Environment");
            if (env != null)
            {
                var corridor = new Bounds(forest.TransformPoint(new Vector3(0f, 1f, pathMidZ)), new Vector3(k_PathHalfWidth * 2f + 1f, 4f, Mathf.Abs(pathLength) + 2f));
                var hidden = 0;
                foreach (var r in env.GetComponentsInChildren<Renderer>())
                {
                    if (r.bounds.size.x > 20f || r.bounds.size.z > 20f || !r.bounds.Intersects(corridor))
                        continue;
                    r.gameObject.SetActive(false);
                    hidden++;
                }
                if (hidden > 0)
                    Debug.Log($"[Story] Forest path: hid {hidden} art-pass props that stood on the path.");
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
            color = MaterialFixes.LiftDarkTint(color);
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
            HitReactionSetup.AddHitState(controller, HitReactionSetup.LoadClip(HitReactionSetup.WolfHitClip), 1.3f);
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
                // Stand just behind the prompt and dialogue panel (they sit at local z = -0.17): chest k_NpcTalkGap behind the pivot.
                instance.transform.localPosition = new Vector3(0f, floor - b.min.y, Mathf.Max(0.05f, k_NpcTalkGap - b.min.z));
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
