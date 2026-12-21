using LightSouls.Spells;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu "LightSouls/Combat/Set Up Staff Attacks": gives the quest staff its two attacks.
    ///   • Basic shot: a trigger tap fires StaffBolt.prefab (small, fast, single target) along the staff.
    ///   • Special move: an inverted-triangle rune fires FireballProjectile.prefab, now a big fireball that explodes
    ///     on impact and damages everything in its radius except the player.
    /// Creates StaffBolt.prefab if missing, tunes both projectiles and wires StaffBoltCaster on QuestStaff.prefab.
    /// Safe to run again.
    /// </summary>
    public static class StaffAttackSetup
    {
        const string k_Menu = "LightSouls/Combat/Set Up Staff Attacks";
        public const string FireballPath = "Assets/LightSouls/Prefabs/FireballProjectile.prefab";
        public const string BoltPath = "Assets/LightSouls/Prefabs/StaffBolt.prefab";
        const string k_StaffPath = "Assets/LightSouls/Prefabs/Gear/QuestStaff.prefab";

        // Basic shot: weaker than the big fireball, free, quick.
        const float k_BoltScale = 0.07f;
        const float k_BoltSpeed = 24f;
        const float k_BoltDamage = 10f;
        static readonly Color s_BoltColor = new Color(1f, 0.85f, 0.45f);

        // Special move.
        const float k_FireballScale = 0.32f;
        const float k_FireballSpeed = 11f;
        const float k_ExplosionRadius = 4f;
        const float k_ExplosionDamage = 45f;
        const float k_FireballMana = 25f;
        static readonly Color s_FireColor = new Color(1f, 0.42f, 0.08f);

        [MenuItem(k_Menu)]
        public static void Apply()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FireballPath) == null)
            {
                Debug.LogError($"[Staff] '{FireballPath}' not found.");
                return;
            }

            TuneFireball();
            var bolt = CreateOrTuneBolt();
            WireStaff(bolt);
            AssetDatabase.SaveAssets();
            Debug.Log("[Staff] Staff attacks ready: trigger tap = light bolt, inverted triangle = big fireball " +
                $"({k_ExplosionRadius} m, {k_ExplosionDamage} damage, {k_FireballMana} mana, never hurts the player).");
        }

        static void TuneFireball()
        {
            var root = PrefabUtility.LoadPrefabContents(FireballPath);
            try
            {
                root.transform.localScale = Vector3.one * k_FireballScale;
                SetFields(root.GetComponent<FireballProjectile>(),
                    ("speed", k_FireballSpeed), ("lifetime", 5f), ("explosionRadius", k_ExplosionRadius),
                    ("explosionDamage", k_ExplosionDamage), ("explosionEdgeDamage", 0.5f));
                SetColor(root.GetComponent<FireballProjectile>(), "explosionColor", s_FireColor);
                SetLook(root, "M_Spell_Fireball", s_FireColor, 3f, trailWidth: 0.25f, trailTime: 0.25f);
                SetBody(root, colliderRadius: 0.5f);
                PrefabUtility.SaveAsPrefabAsset(root, FireballPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static FireballProjectile CreateOrTuneBolt()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BoltPath) == null && !AssetDatabase.CopyAsset(FireballPath, BoltPath))
            {
                Debug.LogError($"[Staff] Could not create '{BoltPath}'.");
                return null;
            }

            var root = PrefabUtility.LoadPrefabContents(BoltPath);
            try
            {
                root.name = "StaffBolt";
                root.transform.localScale = Vector3.one * k_BoltScale;
                SetFields(root.GetComponent<FireballProjectile>(),
                    ("speed", k_BoltSpeed), ("lifetime", 3f), ("damage", k_BoltDamage), ("explosionRadius", 0f));
                SetLook(root, "M_Spell_Bolt", s_BoltColor, 4f, trailWidth: 0.06f, trailTime: 0.12f);
                SetBody(root, colliderRadius: 1.5f);   // ~10 cm hit sphere around the 7 cm bolt: forgiving aim in VR
                var glow = root.transform.Find("Glow");
                if (glow != null)
                    Object.DestroyImmediate(glow.gameObject);   // dozens of bolts: no light per bolt
                PrefabUtility.SaveAsPrefabAsset(root, BoltPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return AssetDatabase.LoadAssetAtPath<FireballProjectile>(BoltPath);
        }

        static void WireStaff(FireballProjectile bolt)
        {
            if (bolt == null)
                return;
            var root = PrefabUtility.LoadPrefabContents(k_StaffPath);
            try
            {
                var gesture = root.GetComponentInChildren<SpellGestureInput>(true);
                var fireball = root.GetComponentInChildren<FireballSpellCaster>(true);
                var tip = root.transform.Find("Staff Tip");
                if (gesture == null || tip == null)
                {
                    Debug.LogError("[Staff] QuestStaff needs a SpellGestureInput and a 'Staff Tip' child.");
                    return;
                }

                var caster = AddIfMissing<StaffBoltCaster>(gesture.gameObject);
                SetFields(caster, ("gestureInput", gesture), ("projectilePrefab", bolt), ("spawnPoint", tip));
                if (fireball != null)
                    SetFields(fireball, ("manaCost", k_FireballMana), ("usePlayerMana", true));
                PrefabUtility.SaveAsPrefabAsset(root, k_StaffPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Continuous collisions so a fast projectile cannot tunnel through a target between physics steps.</summary>
        static void SetBody(GameObject root, float colliderRadius)
        {
            if (root.TryGetComponent<Rigidbody>(out var body))
            {
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            if (root.TryGetComponent<SphereCollider>(out var sphere))
                sphere.radius = colliderRadius;
        }

        /// <summary>Glowing unlit-looking material on the sphere, a fading trail behind it and (fireball only) a light.</summary>
        static void SetLook(GameObject root, string materialName, Color color, float emission, float trailWidth, float trailTime)
        {
            var material = EditorAssetUtility.GetOrCreateMaterial(materialName, color);
            material.SetColor("_BaseColor", color);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);

            var renderer = root.GetComponentInChildren<MeshRenderer>(true);
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var trail = AddIfMissing<TrailRenderer>(root);
            trail.sharedMaterial = material;
            trail.time = trailTime;
            trail.widthMultiplier = trailWidth;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var glow = root.transform.Find("Glow");
            if (glow == null)
            {
                glow = new GameObject("Glow").transform;
                glow.SetParent(root.transform, false);
            }
            var light = AddIfMissing<Light>(glow.gameObject);
            light.type = LightType.Point;
            light.color = color;
            light.range = 3f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;
        }

        // Not "GetComponent() ?? AddComponent()": a missing component is a fake null in the Editor.
        static T AddIfMissing<T>(GameObject go) where T : Component =>
            go.TryGetComponent<T>(out var existing) ? existing : go.AddComponent<T>();

        static void SetFields(Object target, params (string name, object value)[] fields)
        {
            if (target == null)
                return;
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = so.FindProperty(name);
                if (property == null)
                {
                    Debug.LogWarning($"[Staff] '{target.GetType().Name}' has no field '{name}'.");
                    continue;
                }
                switch (value)
                {
                    case float f: property.floatValue = f; break;
                    case bool b: property.boolValue = b; break;
                    case Object o: property.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetColor(Object target, string name, Color color)
        {
            var so = new SerializedObject(target);
            so.FindProperty(name).colorValue = color;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
