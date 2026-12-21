using System.Collections.Generic;
using System.IO;
using System.Linq;
using LightSouls.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Minions – Builds the golem-spawn minion prefabs from the StoneGolem: a melee Brute and a ranged
    /// Caster per team (blue / red). The golem is scaled down, keeps only a few armour pieces, gets the
    /// team skins from Tools/GolemMinions, crystal growths on its bones and big-head proportions.
    /// Clips are looping copies of the golem's own animations, so the third-party pack is left untouched.
    /// Re-running overwrites the generated assets. Mirrors Tools/GolemMinions/minion_config.py.
    /// </summary>
    public static class MinionPrefabBuilder
    {
        const string k_BuildMenu = "LightSouls/Minions/Build Minion Prefabs";
        const string k_SpawnerMenu = "LightSouls/Minions/Add Wave Spawner To Scene (and bake NavMesh)";

        const string k_GolemRoot = "Assets/ThirdParty/Characters/StoneGolem";
        const string k_GolemModel = k_GolemRoot + "/Mesh/StoneGolem.fbx";
        const string k_GolemBodyMaterial = k_GolemRoot + "/Materials/M_StoneGolem_Body_Skin1.mat";
        const string k_GolemArmorMaterial = k_GolemRoot + "/Materials/M_StoneGolem_Armor_Skin1.mat";
        const string k_ArtRoot = "Assets/_Project/Art/Minions";
        const string k_TextureFolder = k_ArtRoot + "/Textures";
        const string k_MaterialFolder = k_ArtRoot + "/Materials";
        const string k_AnimationFolder = k_ArtRoot + "/Animation";
        const string k_CrystalModel = k_ArtRoot + "/Models/Minion_Crystals.fbx";
        const string k_ControllerPath = k_AnimationFolder + "/AC_Minion.controller";
        const string k_PrefabFolder = "Assets/LightSouls/Prefabs/Minions";

        const float k_MinionScale = 0.6f;
        const float k_AttackSpeed = 1.6f;        // attack1 is 3 s long; minions swing faster than the boss
        const float k_EmissionIntensity = 2.5f;
        const float k_MaxAttachmentDistance = 0.3f;

        static readonly string[] k_Teams = { "Blue", "Red" };
        static readonly Dictionary<string, Color> k_TeamGlow = new Dictionary<string, Color>
        {
            { "Blue", new Color(0.35f, 0.75f, 1f) },
            { "Red", new Color(1f, 0.45f, 0.18f) },
        };

        sealed class Attachment
        {
            public string Crystal;
            public string Bone;
            public Vector3 BlenderPosition;   // golem model space, Blender axes (Z up, faces -Y)
            public float Scale;
        }

        sealed class MinionKind
        {
            public string Name;
            public bool Ranged;
            public HashSet<string> Parts;
            public Dictionary<string, float> BoneScales;
            public Attachment[] Attachments;
            public float DetectionRange, AttackRange, AttackCooldown, AttackDamage, MaxHealth;
        }

        static readonly MinionKind k_Brute = new MinionKind
        {
            Name = "Brute",
            Parts = new HashSet<string> { "Body", "HandArmor", "Belt" },
            BoneScales = new Dictionary<string, float> { { "head", 1.45f }, { "hand_l", 1.4f }, { "hand_r", 1.4f }, { "spine_05", 1.12f } },
            Attachments = new[]
            {
                new Attachment { Crystal = "Crystal_Crown_Small", Bone = "head", BlenderPosition = new Vector3(0f, -0.03f, 1.79f), Scale = 1f },
                new Attachment { Crystal = "Crystal_Shoulder_L", Bone = "clavicle_l", BlenderPosition = new Vector3(0.25f, 0.02f, 1.48f), Scale = 1f },
                new Attachment { Crystal = "Crystal_Shoulder_R", Bone = "clavicle_r", BlenderPosition = new Vector3(-0.25f, 0.02f, 1.48f), Scale = 1f },
                new Attachment { Crystal = "Crystal_Back", Bone = "spine_05", BlenderPosition = new Vector3(0f, 0.18f, 1.42f), Scale = 1.1f },
            },
            DetectionRange = 10f, AttackRange = 1.4f, AttackCooldown = 2.2f, AttackDamage = 8f, MaxHealth = 40f,
        };

        static readonly MinionKind k_Caster = new MinionKind
        {
            Name = "Caster",
            Ranged = true,
            Parts = new HashSet<string> { "Body", "Bracers", "Belt" },
            BoneScales = new Dictionary<string, float> { { "head", 1.5f }, { "hand_l", 1.2f }, { "hand_r", 1.2f } },
            Attachments = new[]
            {
                new Attachment { Crystal = "Crystal_Crown_Tall", Bone = "head", BlenderPosition = new Vector3(0f, -0.03f, 1.79f), Scale = 1f },
                new Attachment { Crystal = "Crystal_Shard", Bone = "hand_r", BlenderPosition = new Vector3(-0.5f, -0.2f, 0.99f), Scale = 1f },
                new Attachment { Crystal = "Crystal_Shard", Bone = "hand_l", BlenderPosition = new Vector3(0.5f, -0.2f, 0.99f), Scale = 0.8f },
            },
            DetectionRange = 12f, AttackRange = 7f, AttackCooldown = 2.6f, AttackDamage = 6f, MaxHealth = 25f,
        };

        [MenuItem(k_BuildMenu)]
        public static void BuildAll()
        {
            var golem = AssetDatabase.LoadAssetAtPath<GameObject>(k_GolemModel);
            var crystals = AssetDatabase.LoadAssetAtPath<GameObject>(k_CrystalModel);
            if (golem == null || crystals == null)
            {
                Debug.LogError($"[Minions] Missing '{k_GolemModel}' or '{k_CrystalModel}'.");
                return;
            }

            var controller = BuildAnimatorController();
            foreach (string team in k_Teams)
            {
                var materials = BuildTeamMaterials(team);
                var projectile = BuildProjectile(team, crystals, materials.Crystal);
                foreach (var kind in new[] { k_Brute, k_Caster })
                    BuildMinion(kind, team, golem, crystals, controller, materials, projectile);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Minions] Minion prefabs written to {k_PrefabFolder}.");
        }

        // ---------------- materials ----------------
        sealed class TeamMaterials
        {
            public Material Body, Armor, Crystal;
        }

        static TeamMaterials BuildTeamMaterials(string team)
        {
            EditorAssetUtility.EnsureFolder(k_MaterialFolder);
            Color glow = k_TeamGlow[team];
            return new TeamMaterials
            {
                Body = SkinMaterial($"M_Minion_Body_{team}", k_GolemBodyMaterial, $"T_Minion_Body_Albedo_{team}", $"T_Minion_Body_Emission_{team}"),
                Armor = SkinMaterial($"M_Minion_Armor_{team}", k_GolemArmorMaterial, $"T_Minion_Armor_Albedo_{team}", $"T_Minion_Armor_Emission_{team}"),
                Crystal = CrystalMaterial($"M_Minion_Crystal_{team}", glow),
            };
        }

        /// <summary>Copies the golem's URP material (normal, metallic/gloss, occlusion) and swaps in the team maps.</summary>
        static Material SkinMaterial(string name, string golemMaterialPath, string albedo, string emission)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(golemMaterialPath);
            var material = new Material(source) { name = name };
            material.SetTexture("_BaseMap", LoadTexture(albedo));
            material.SetTexture("_EmissionMap", LoadTexture(emission));
            material.SetColor("_EmissionColor", Color.white * k_EmissionIntensity);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return SaveMaterial(material);
        }

        static Material CrystalMaterial(string name, Color glow)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", new Color(0.1f + 0.6f * glow.r, 0.1f + 0.6f * glow.g, 0.1f + 0.6f * glow.b));
            material.SetFloat("_Smoothness", 0.85f);
            material.SetColor("_EmissionColor", glow * 1.5f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return SaveMaterial(material);
        }

        static Material SaveMaterial(Material material)
        {
            string path = $"{k_MaterialFolder}/{material.name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(material, path);
                return material;
            }

            existing.shader = material.shader;
            existing.CopyPropertiesFromMaterial(material);
            existing.shaderKeywords = material.shaderKeywords;
            existing.globalIlluminationFlags = material.globalIlluminationFlags;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(material);
            return existing;
        }

        static Texture2D LoadTexture(string name)
        {
            string path = $"{k_TextureFolder}/{name}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                Debug.LogError($"[Minions] Missing texture '{path}'. Run Tools/GolemMinions/recolor_golem_skins.py.");
            return texture;
        }

        // ---------------- animation ----------------
        static AnimatorController BuildAnimatorController()
        {
            EditorAssetUtility.EnsureFolder(k_AnimationFolder);
            var idle = CopyClip("idle1", "Minion_Idle", loop: true);
            var walk = CopyClip("walkF", "Minion_Walk", loop: true);
            var attack = CopyClip("attack1", "Minion_Attack", loop: false);
            var death = CopyClip("death1", "Minion_Death", loop: false);

            AssetDatabase.DeleteAsset(k_ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(k_ControllerPath);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            var walkState = machine.AddState("Walk");
            walkState.motion = walk;
            var attackState = machine.AddState("Attack");
            attackState.motion = attack;
            attackState.speed = k_AttackSpeed;
            var deathState = machine.AddState("Death");
            deathState.motion = death;
            machine.defaultState = idleState;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
            Quick(toWalk, 0.15f);
            var toIdle = walkState.AddTransition(idleState);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
            Quick(toIdle, 0.15f);

            var toAttack = machine.AddAnyStateTransition(attackState);
            toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            toAttack.canTransitionToSelf = false;
            Quick(toAttack, 0.1f);
            var attackDone = attackState.AddTransition(idleState);
            attackDone.hasExitTime = true;
            attackDone.exitTime = 0.95f;
            attackDone.duration = 0.1f;

            var toDeath = machine.AddAnyStateTransition(deathState);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            toDeath.canTransitionToSelf = false;
            Quick(toDeath, 0.1f);
            return controller;
        }

        static void Quick(AnimatorStateTransition transition, float duration)
        {
            transition.hasExitTime = false;
            transition.duration = duration;
        }

        /// <summary>Copies a golem clip into the project with its loop setting (the pack's clips do not loop).</summary>
        static AnimationClip CopyClip(string golemClip, string name, bool loop)
        {
            string sourcePath = $"{k_GolemRoot}/Animations/StoneGolem@{golemClip}.fbx";
            var source = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>()
                .First(c => !c.name.StartsWith("__preview__"));
            var copy = Object.Instantiate(source);
            copy.name = name;
            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(copy, settings);

            string path = $"{k_AnimationFolder}/{name}.anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(copy, path);
                return copy;
            }

            EditorUtility.CopySerialized(copy, existing);
            existing.name = name;
            Object.DestroyImmediate(copy);
            return existing;
        }

        // ---------------- prefabs ----------------
        static BossProjectile BuildProjectile(string team, GameObject crystals, Material material)
        {
            var root = new GameObject($"MinionProjectile_{team}");
            var shard = InstantiateCrystal(crystals, "Crystal_Shard");
            shard.transform.SetParent(root.transform, false);
            // The shard grows along +Y; tip it forward so it flies point first along +Z.
            shard.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * shard.transform.rotation;
            shard.transform.localScale *= 1.4f;
            SetMaterial(shard, material);

            var collider = root.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 0.12f;
            var body = root.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var projectile = root.AddComponent<BossProjectile>();
            SetFields(projectile, ("projectileBody", body), ("lifetime", 6f));

            var prefab = EditorAssetUtility.SaveAsPrefab(root, $"{k_PrefabFolder}/MinionProjectile_{team}.prefab");
            return prefab.GetComponent<BossProjectile>();
        }

        static void BuildMinion(MinionKind kind, string team, GameObject golem, GameObject crystals,
            AnimatorController controller, TeamMaterials materials, BossProjectile projectile)
        {
            var root = new GameObject($"Minion_{kind.Name}_{team}");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(golem, root.transform);
            model.name = "Model";
            model.transform.localScale *= k_MinionScale;

            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                string part = PartName(renderer.name);
                if (!kind.Parts.Contains(part))
                {
                    renderer.gameObject.SetActive(false);
                    continue;
                }

                var material = part == "Body" ? materials.Body : materials.Armor;
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            }

            var animator = model.GetComponent<Animator>();
            if (animator == null)   // not ??: Unity's fake-null would skip the fallback
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var bones = model.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            AddProportions(model, kind, bones);
            foreach (var attachment in kind.Attachments)
                Attach(model.transform, crystals, attachment, bones, materials.Crystal);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.15f;
            agent.speed = 1.8f;
            agent.angularSpeed = 360f;
            agent.acceleration = 8f;
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.6f, 0f);
            capsule.height = 1.2f;
            capsule.radius = 0.32f;

            var enemy = root.AddComponent<EnemyAI>();
            SetFields(enemy, ("agent", agent), ("animator", animator), ("detectionRange", kind.DetectionRange),
                ("attackRange", kind.AttackRange), ("attackCooldown", kind.AttackCooldown),
                ("attackDamage", kind.AttackDamage), ("maxHealth", kind.MaxHealth), ("destroyOnDeath", false));
            // Flash, punch, stagger and a health bar; Grukk is unpacked from the brute and keeps the reaction.
            CombatFeedbackSetup.AddHitFeedback(root, healthBar: true);

            if (kind.Ranged)
            {
                var spawn = new GameObject("ProjectileSpawn").transform;
                spawn.position = model.transform.TransformPoint(ToUnity(new Vector3(-0.5f, -0.26f, 1.02f)));
                spawn.SetParent(bones["hand_r"], true);
                var attack = root.AddComponent<ProjectileAttack>();
                SetFields(attack, ("m_ProjectilePrefab", projectile), ("m_SpawnPoint", spawn),
                    ("m_Damage", kind.AttackDamage), ("m_ReleaseDelay", 0.45f * 3f / k_AttackSpeed));
            }

            EditorAssetUtility.SaveAsPrefab(root, $"{k_PrefabFolder}/Minion_{kind.Name}_{team}.prefab");
        }

        static void AddProportions(GameObject model, MinionKind kind, Dictionary<string, Transform> bones)
        {
            var proportions = model.AddComponent<MinionBoneProportions>();
            var serialized = new SerializedObject(proportions);
            var list = serialized.FindProperty("m_Bones");
            list.arraySize = kind.BoneScales.Count;
            int i = 0;
            foreach (var pair in kind.BoneScales)
            {
                var element = list.GetArrayElementAtIndex(i++);
                element.FindPropertyRelative("bone").objectReferenceValue = bones[pair.Key];
                element.FindPropertyRelative("scale").floatValue = pair.Value;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Places a crystal at its bind-pose spot in model space, then parents it to the bone.</summary>
        static void Attach(Transform model, GameObject crystals, Attachment attachment,
            Dictionary<string, Transform> bones, Material material)
        {
            var crystal = InstantiateCrystal(crystals, attachment.Crystal);
            crystal.transform.SetPositionAndRotation(model.TransformPoint(ToUnity(attachment.BlenderPosition)),
                model.rotation * crystal.transform.rotation);
            crystal.transform.localScale = crystal.transform.localScale * (model.lossyScale.x * attachment.Scale);
            crystal.transform.SetParent(bones[attachment.Bone], true);
            SetMaterial(crystal, material);

            // The Blender-to-Unity placement is computed, not seen: flag a crystal that lands far from its bone.
            float distance = Vector3.Distance(crystal.transform.position, bones[attachment.Bone].position);
            if (distance > k_MaxAttachmentDistance)
                Debug.LogWarning($"[Minions] {attachment.Crystal} is {distance:0.00} m from bone '{attachment.Bone}'.");
        }

        /// <summary>
        /// Clones one cluster of the crystal model, keeping its import rotation and scale (the FBX axis
        /// conversion lives on the objects, not in the mesh), at the origin with no parent.
        /// </summary>
        static GameObject InstantiateCrystal(GameObject crystals, string name)
        {
            var source = crystals.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
            var crystal = Object.Instantiate(source.gameObject);
            crystal.name = name;
            crystal.transform.SetPositionAndRotation(Vector3.zero, source.rotation);
            crystal.transform.localScale = source.lossyScale;
            return crystal;
        }

        static void SetMaterial(GameObject target, Material material)
        {
            foreach (var renderer in target.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
        }

        /// <summary>Blender (Z up, golem faces -Y, its right side is -X) to Unity model space (Y up, faces +Z).</summary>
        static Vector3 ToUnity(Vector3 blender) => new Vector3(-blender.x, blender.z, -blender.y);

        /// <summary>"Armor_HandArmor_geo" → "HandArmor", "Body_geo" → "Body".</summary>
        static string PartName(string rendererName) =>
            rendererName.Replace("_geo", string.Empty).Replace("Armor_", string.Empty);

        static void SetFields(Object target, params (string name, object value)[] fields)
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

                switch (value)
                {
                    case float f: property.floatValue = f; break;
                    case bool b: property.boolValue = b; break;
                    case Object o: property.objectReferenceValue = o; break;
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- scene ----------------
        [MenuItem(k_SpawnerMenu)]
        public static void AddWaveSpawner()
        {
            var melee = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_PrefabFolder}/Minion_Brute_Blue.prefab");
            var ranged = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_PrefabFolder}/Minion_Caster_Blue.prefab");
            if (melee == null || ranged == null)
            {
                Debug.LogError($"[Minions] Run '{k_BuildMenu}' first.");
                return;
            }

            var spawner = new GameObject("MinionWaveSpawner").AddComponent<MinionWaveSpawner>();
            Undo.RegisterCreatedObjectUndo(spawner.gameObject, "Add Minion Wave Spawner");
            if (SceneView.lastActiveSceneView != null)
                spawner.transform.position = SceneView.lastActiveSceneView.pivot;
            SetFields(spawner, ("m_MeleePrefab", melee), ("m_RangedPrefab", ranged));
            EnsureBakedNavMesh();
            EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
            Selection.activeObject = spawner.gameObject;
        }

        /// <summary>
        /// Minions only move on a NavMesh. Adds a scene-wide NavMeshSurface (from colliders, so the
        /// minions themselves and decorative meshes do not block it) if the scene has none, then bakes.
        /// </summary>
        static void EnsureBakedNavMesh()
        {
            var surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (surface == null)
            {
                surface = new GameObject("NavMeshSurface").AddComponent<NavMeshSurface>();
                Undo.RegisterCreatedObjectUndo(surface.gameObject, "Add NavMeshSurface");
                surface.collectObjects = CollectObjects.All;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            }

            NavMeshBaking.BakeAndSave(surface);
            Debug.Log("[Minions] NavMesh baked. Re-bake (NavMeshSurface > Bake) after changing the level.");
        }
    }
}
