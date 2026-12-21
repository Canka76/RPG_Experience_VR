using System.Linq;
using LightSouls.Combat;
using LightSouls.Interaction;
using LightSouls.Spells;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Minions – Builds and saves a combat test scene: a teleportable arena with a baked NavMesh,
    /// the XR rig (<see cref="XRRigSetup"/>), a table with a placeholder sword (<see cref="SwordDamage"/>)
    /// and a placeholder staff (draw the inverted-triangle rune with the right trigger to cast a fireball),
    /// a blue minion wave spawner and a StoneGolem boss (<see cref="BossAI"/>).
    /// Builds the minion prefabs first when they are missing. Re-running overwrites the scene.
    /// </summary>
    public static class CombatTestSceneBuilder
    {
        const string k_MenuPath = "LightSouls/Minions/Build Minion+Boss Test Scene";
        const string k_UndoName = "Build Minion+Boss Test Scene";

        const string k_ScenesParentFolder = "Assets/LightSouls";
        const string k_ScenesFolderName = "Scenes";
        const string k_ScenePath = k_ScenesParentFolder + "/" + k_ScenesFolderName + "/MinionBossTest.unity";

        const string k_MinionPrefabFolder = "Assets/LightSouls/Prefabs/Minions";
        const string k_FireballPrefab = "Assets/LightSouls/Prefabs/FireballProjectile.prefab";
        const string k_GolemModel = "Assets/ThirdParty/Characters/StoneGolem/Mesh/StoneGolem.fbx";
        const string k_MinionAnimationFolder = "Assets/_Project/Art/Minions/Animation";
        const string k_BossControllerPath = "Assets/_Project/Art/Boss/AC_Boss.controller";
        const string k_InputActions = "Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/XRI Default Input Actions.inputactions";
        const string k_CastActionMap = "XRI Right Interaction";
        const string k_CastAction = "Activate";

        const string k_TeleportLayerName = "Teleport";
        const int k_FallbackTeleportLayer = 31;

        const float k_FloorSize = 40f;
        const float k_PlaneMeshSize = 10f;
        const float k_TableHeight = 0.75f;
        const float k_TableDistance = 1f;
        const float k_SpawnerDistance = 9f;   // inside the minions' 10-12 m detection range
        const float k_BossDistance = 16f;

        [MenuItem(k_MenuPath)]
        static void BuildScene()
        {
            var fireball = AssetDatabase.LoadAssetAtPath<FireballProjectile>(k_FireballPrefab);
            var castAction = LoadCastAction();
            var golem = AssetDatabase.LoadAssetAtPath<GameObject>(k_GolemModel);
            if (fireball == null || castAction == null || golem == null)
            {
                Debug.LogError($"[Minions] Missing '{k_FireballPrefab}', '{k_GolemModel}' or the '{k_CastActionMap}/{k_CastAction}' action in '{k_InputActions}'.");
                return;
            }

            if (!ConfirmOverwrite() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            // New scene first: building the minion prefabs creates (and removes) temporary objects in the open scene.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EnsureMinionPrefabs(out var melee, out var ranged, out var bossProjectile))
                return;
            var bossController = BuildBossController();

            CreateSun();
            var level = CreateLevel();
            var rig = XRRigSetup.Run();
            var head = rig != null && rig.Camera != null ? rig.Camera.transform : null;

            // Both weapons are built along +Z; lay them across the table's 1.2 m width (+X), sword in front.
            var acrossTable = Quaternion.Euler(0f, 90f, 0f);
            CreateSword(new Vector3(-0.35f, k_TableHeight + 0.03f, k_TableDistance - 0.15f), acrossTable);
            CreateStaff(new Vector3(-0.2f, k_TableHeight + 0.06f, k_TableDistance + 0.15f), acrossTable, fireball, castAction, head);

            CreateSpawner(melee, ranged);
            CreateBoss(golem, bossController, bossProjectile);

            EditorAssetUtility.EnsureFolder(k_ScenesParentFolder + "/" + k_ScenesFolderName);
            if (!EditorSceneManager.SaveScene(scene, k_ScenePath))
            {
                Debug.LogError($"[Minions] Could not save the combat test scene to {k_ScenePath}.");
                return;
            }

            // The NavMesh asset goes next to the saved scene, so bake after the first save and save again.
            NavMeshBaking.BakeAndSave(level);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Minions] Saved combat test scene to {k_ScenePath}. Grab the sword or the staff; with the staff in the right hand, hold the trigger and draw an inverted triangle.");
        }

        static bool EnsureMinionPrefabs(out GameObject melee, out GameObject ranged, out BossProjectile bossProjectile)
        {
            LoadMinionPrefabs(out melee, out ranged, out bossProjectile);
            if (melee == null || ranged == null || bossProjectile == null)
            {
                MinionPrefabBuilder.BuildAll();
                LoadMinionPrefabs(out melee, out ranged, out bossProjectile);
            }

            if (melee != null && ranged != null && bossProjectile != null)
                return true;

            Debug.LogError($"[Minions] Minion prefabs are missing in {k_MinionPrefabFolder} after building them; see the errors above.");
            return false;
        }

        static void LoadMinionPrefabs(out GameObject melee, out GameObject ranged, out BossProjectile bossProjectile)
        {
            melee = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionPrefabFolder}/Minion_Brute_Blue.prefab");
            ranged = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_MinionPrefabFolder}/Minion_Caster_Blue.prefab");
            bossProjectile = AssetDatabase.LoadAssetAtPath<BossProjectile>($"{k_MinionPrefabFolder}/MinionProjectile_Red.prefab");
        }

        static InputActionReference LoadCastAction() =>
            AssetDatabase.LoadAllAssetsAtPath(k_InputActions).OfType<InputActionReference>().FirstOrDefault(r =>
                r.action != null && r.action.name == k_CastAction && r.action.actionMap?.name == k_CastActionMap);

        static bool ConfirmOverwrite()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(k_ScenePath) == null)
                return true;

            return EditorUtility.DisplayDialog("Build Minion+Boss Test Scene",
                $"{k_ScenePath} already exists. Overwrite it?", "Overwrite", "Cancel");
        }

        // ---------------- level ----------------
        static void CreateSun()
        {
            var sun = new GameObject("Directional Light");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            Undo.RegisterCreatedObjectUndo(sun, k_UndoName);
        }

        /// <summary>Floor and table under one root whose NavMeshSurface bakes only them (not the rig or props).</summary>
        static NavMeshSurface CreateLevel()
        {
            var level = new GameObject("Level");
            Undo.RegisterCreatedObjectUndo(level, k_UndoName);

            var planeScale = k_FloorSize / k_PlaneMeshSize;
            var floor = CreatePrimitive(PrimitiveType.Plane, "Teleport Floor", level.transform, Vector3.zero, new Vector3(planeScale, 1f, planeScale));
            floor.GetComponent<Renderer>().sharedMaterial = EditorAssetUtility.GetOrCreateMaterial("M_CombatTest_Floor", new Color(0.32f, 0.34f, 0.3f));
            var area = floor.AddComponent<TeleportationArea>();
            area.interactionLayers = TeleportInteractionLayers();
            area.matchDirectionalInput = true;

            var table = CreatePrimitive(PrimitiveType.Cube, "Table", level.transform,
                new Vector3(0f, k_TableHeight * 0.5f, k_TableDistance), new Vector3(1.2f, k_TableHeight, 0.6f));
            table.GetComponent<Renderer>().sharedMaterial = EditorAssetUtility.GetOrCreateMaterial("M_CombatTest_Table", new Color(0.45f, 0.3f, 0.18f));

            var surface = level.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            return surface;
        }

        static InteractionLayerMask TeleportInteractionLayers()
        {
            var mask = InteractionLayerMask.GetMask(k_TeleportLayerName);
            return mask != 0 ? mask : (InteractionLayerMask)(1 << k_FallbackTeleportLayer);
        }

        // ---------------- weapons ----------------
        /// <summary>
        /// Placeholder sword along +Z, lying on the table. The blade is a trigger, so it registers hits even
        /// while the held sword is kinematic and the minions/boss have no Rigidbody; the hilt is the solid collider.
        /// </summary>
        static void CreateSword(Vector3 position, Quaternion rotation)
        {
            var steel = EditorAssetUtility.GetOrCreateMaterial("M_CombatTest_Steel", new Color(0.78f, 0.8f, 0.85f));
            var leather = EditorAssetUtility.GetOrCreateMaterial("M_CombatTest_Leather", new Color(0.3f, 0.18f, 0.1f));

            var sword = new GameObject("Sword");
            sword.transform.SetPositionAndRotation(position, rotation);
            Undo.RegisterCreatedObjectUndo(sword, k_UndoName);

            EditorAssetUtility.CreatePart("Grip", PrimitiveType.Cube, sword.transform, new Vector3(0f, 0f, -0.08f), new Vector3(0.035f, 0.035f, 0.18f), leather, keepCollider: true);
            EditorAssetUtility.CreatePart("Guard", PrimitiveType.Cube, sword.transform, new Vector3(0f, 0f, 0.02f), new Vector3(0.2f, 0.03f, 0.03f), steel, keepCollider: true);
            var blade = EditorAssetUtility.CreatePart("Blade", PrimitiveType.Cube, sword.transform, new Vector3(0f, 0f, 0.46f), new Vector3(0.06f, 0.012f, 0.85f), steel, keepCollider: true);
            var bladeCollider = blade.GetComponent<Collider>();
            bladeCollider.isTrigger = true;
            var bladeBase = EditorAssetUtility.CreateEmpty("BladeBase", sword.transform, new Vector3(0f, 0f, 0.04f));
            var bladeTip = EditorAssetUtility.CreateEmpty("BladeTip", sword.transform, new Vector3(0f, 0f, 0.88f));
            var attach = EditorAssetUtility.CreateEmpty("GripAttach", sword.transform, new Vector3(0f, 0f, -0.08f));

            var grab = GrabbableSetup.MakeGrabbable(sword);
            grab.attachTransform = attach;
            var body = sword.GetComponent<Rigidbody>();
            body.mass = 1.2f;

            var damage = sword.AddComponent<SwordDamage>();
            SetFields(damage, ("hitCollider", bladeCollider), ("bladeBase", bladeBase), ("bladeTip", bladeTip), ("swordBody", body));
        }

        /// <summary>
        /// Placeholder staff along +Z with an orb at the tip. A right-trigger tap fires the light bolt; holding the trigger
        /// samples the tip and an inverted-triangle rune fires the big fireball along the tip's forward (+Z).
        /// </summary>
        static void CreateStaff(Vector3 position, Quaternion rotation, FireballProjectile fireball, InputActionReference castAction, Transform projectionFrame)
        {
            var wood = EditorAssetUtility.GetOrCreateMaterial("M_CombatTest_Wood", new Color(0.36f, 0.22f, 0.12f));
            var orbMaterial = EditorAssetUtility.GetOrCreateMaterial("M_CombatTest_StaffOrb", new Color(1f, 0.45f, 0.1f));
            orbMaterial.EnableKeyword("_EMISSION");
            orbMaterial.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.1f) * 2f);
            EditorUtility.SetDirty(orbMaterial);

            var staff = new GameObject("Staff");
            staff.transform.SetPositionAndRotation(position, rotation);
            Undo.RegisterCreatedObjectUndo(staff, k_UndoName);

            // The built-in cylinder is 2 units tall along Y; rotate it onto Z.
            EditorAssetUtility.CreatePart("Shaft", PrimitiveType.Cylinder, staff.transform, new Vector3(0f, 0f, 0.15f),
                new Vector3(0.035f, 0.55f, 0.035f), wood, keepCollider: true, Quaternion.Euler(90f, 0f, 0f));
            EditorAssetUtility.CreatePart("Orb", PrimitiveType.Sphere, staff.transform, new Vector3(0f, 0f, 0.74f),
                Vector3.one * 0.09f, orbMaterial, keepCollider: true);
            var tip = EditorAssetUtility.CreateEmpty("StaffTip", staff.transform, new Vector3(0f, 0f, 0.92f));   // clear of the orb, so the fireball does not hit its own staff
            var attach = EditorAssetUtility.CreateEmpty("GripAttach", staff.transform, new Vector3(0f, 0f, -0.15f));

            var grab = GrabbableSetup.MakeGrabbable(staff);
            grab.attachTransform = attach;

            var gesture = staff.AddComponent<SpellGestureInput>();
            SetFields(gesture, ("castGestureAction", castAction), ("samplePoint", tip));
            var recognizer = staff.AddComponent<UnistrokeRuneRecognizer>();
            SetFields(recognizer, ("gestureInput", gesture), ("projectionFrame", projectionFrame));
            var caster = staff.AddComponent<FireballSpellCaster>();
            SetFields(caster, ("recognizer", recognizer), ("projectilePrefab", fireball), ("spawnPoint", tip));
            // Basic shot on a trigger tap (StaffBolt.prefab comes from LightSouls/Combat/Set Up Staff Attacks).
            var bolt = AssetDatabase.LoadAssetAtPath<FireballProjectile>(StaffAttackSetup.BoltPath);
            if (bolt != null)
                SetFields(staff.AddComponent<StaffBoltCaster>(), ("gestureInput", gesture), ("projectilePrefab", bolt), ("spawnPoint", tip));
        }

        // ---------------- enemies ----------------
        static void CreateSpawner(GameObject melee, GameObject ranged)
        {
            var spawner = new GameObject("MinionWaveSpawner").AddComponent<MinionWaveSpawner>();
            spawner.transform.SetPositionAndRotation(new Vector3(0f, 0f, k_SpawnerDistance), Quaternion.Euler(0f, 180f, 0f));
            Undo.RegisterCreatedObjectUndo(spawner.gameObject, k_UndoName);
            SetFields(spawner, ("m_MeleePrefab", melee), ("m_RangedPrefab", ranged));
        }

        static void CreateBoss(GameObject golem, AnimatorController controller, BossProjectile projectile)
        {
            var boss = new GameObject("Boss_StoneGolem");
            boss.transform.SetPositionAndRotation(new Vector3(0f, 0f, k_BossDistance), Quaternion.Euler(0f, 180f, 0f));
            Undo.RegisterCreatedObjectUndo(boss, k_UndoName);

            var model = (GameObject)PrefabUtility.InstantiatePrefab(golem, boss.transform);
            model.name = "Model";
            var animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            var agent = boss.AddComponent<NavMeshAgent>();
            agent.radius = 0.6f;
            agent.height = 2.2f;
            agent.speed = 1.4f;
            agent.angularSpeed = 240f;
            var capsule = boss.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 1.1f, 0f);
            capsule.height = 2.2f;
            capsule.radius = 0.55f;

            var spawn = EditorAssetUtility.CreateEmpty("ProjectileSpawn", boss.transform, new Vector3(0f, 1.6f, 0.9f));
            var ai = boss.AddComponent<BossAI>();
            SetFields(ai, ("agent", agent), ("animator", animator), ("projectileSpawnPoint", spawn),
                ("rangedProjectilePrefab", projectile));
        }

        /// <summary>Boss controller with BossAI's parameters, reusing the looping clips the minion builder copied.</summary>
        static AnimatorController BuildBossController()
        {
            var idle = LoadClip("Minion_Idle");
            var walk = LoadClip("Minion_Walk");
            var attack = LoadClip("Minion_Attack");
            var death = LoadClip("Minion_Death");

            EditorAssetUtility.EnsureFolder(k_BossControllerPath.Substring(0, k_BossControllerPath.LastIndexOf('/')));
            AssetDatabase.DeleteAsset(k_BossControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(k_BossControllerPath);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("MeleeAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("RangedAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            var walkState = machine.AddState("Walk");
            walkState.motion = walk;
            var attackState = machine.AddState("Attack");
            attackState.motion = attack;
            var deathState = machine.AddState("Death");
            deathState.motion = death;
            machine.defaultState = idleState;

            AddTransition(idleState, walkState, AnimatorConditionMode.If, "IsMoving");
            AddTransition(walkState, idleState, AnimatorConditionMode.IfNot, "IsMoving");
            foreach (var trigger in new[] { "MeleeAttack", "RangedAttack" })
            {
                var toAttack = machine.AddAnyStateTransition(attackState);
                toAttack.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                toAttack.canTransitionToSelf = false;
                toAttack.duration = 0.1f;
            }
            var attackDone = attackState.AddTransition(idleState);
            attackDone.hasExitTime = true;
            attackDone.exitTime = 0.95f;
            attackDone.duration = 0.1f;
            var toDeath = machine.AddAnyStateTransition(deathState);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            toDeath.canTransitionToSelf = false;
            toDeath.duration = 0.1f;
            return controller;
        }

        static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, string parameter)
        {
            var transition = from.AddTransition(to);
            transition.AddCondition(mode, 0f, parameter);
            transition.hasExitTime = false;
            transition.duration = 0.15f;
        }

        static AnimationClip LoadClip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{k_MinionAnimationFolder}/{name}.anim");
            if (clip == null)
                Debug.LogWarning($"[Minions] Missing clip '{name}'; run 'LightSouls/Minions/Build Minion Prefabs'.");
            return clip;
        }

        // ---------------- helpers ----------------
        static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = position;
            primitive.transform.localScale = scale;
            return primitive;
        }

        static void SetFields(Object target, params (string name, Object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = serialized.FindProperty(name);
                if (property == null)
                {
                    Debug.LogError($"[Minions] {target.GetType().Name} has no field '{name}'.");
                    continue;
                }

                property.objectReferenceValue = value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
