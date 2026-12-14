using System;
using LightSouls.Interaction;
using LightSouls.Potions;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K5.4 – Menu "LightSouls/Potions/Create Potion Assets": creates (only if missing) the health and mana
    /// potion data assets and bottle prefabs. The bottle is the Poly Haven chemistry-set reagent bottle
    /// (<see cref="ChemistrySetBottleFactory"/>) when it is in the project, otherwise primitives. Existing assets are never
    /// overwritten, so designer tweaks survive running it again ("LightSouls/Potions/Use Chemistry Set Bottle" updates
    /// the look of existing prefabs).
    /// </summary>
    public static class PotionAssetBuilder
    {
        const string k_MenuPath = "LightSouls/Potions/Create Potion Assets";

        // Placeholder bottle: ~0.08 m wide, 0.2 m tall, pivot at the bottom.
        const float k_BodyHeight = 0.15f;
        const float k_BodyDiameter = 0.08f;
        const float k_NeckHeight = 0.05f;
        const float k_NeckDiameter = 0.03f;
        const float k_BottleMass = 0.4f;
        const float k_RestoreAmount = 40f;

        static readonly Color s_HealthColor = new Color(0.85f, 0.08f, 0.1f);
        static readonly Color s_ManaColor = new Color(0.12f, 0.35f, 0.95f);
        static readonly Color s_GlassColor = new Color(0.75f, 0.85f, 0.85f);

        [MenuItem(k_MenuPath)]
        public static void CreatePotionAssets()
        {
            EditorAssetUtility.EnsureFolder(PotionEditorUtility.DataFolder);
            EditorAssetUtility.EnsureFolder(PotionEditorUtility.PrefabFolder);

            var glass = LoadOrCreateMaterial("PotionGlass", s_GlassColor);
            var burst = LoadOrCreateBurstMaterial();

            var healthEffect = LoadOrCreateAsset<RestoreHealthEffect>("RestoreHealth40", e => e.Amount = k_RestoreAmount);
            var healthPotion = LoadOrCreateAsset<PotionDefinition>("HealthPotion",
                d => d.Configure("Health Potion", s_HealthColor, healthEffect));
            CreatePrefabIfMissing("HealthPotion", healthPotion, LoadOrCreateLiquidMaterial("HealthPotionLiquid", s_HealthColor), glass, burst);

            var manaEffect = LoadOrCreateAsset<RestoreManaEffect>("RestoreMana40", e => e.Amount = k_RestoreAmount);
            var manaPotion = LoadOrCreateAsset<PotionDefinition>("ManaPotion",
                d => d.Configure("Mana Potion", s_ManaColor, manaEffect));
            CreatePrefabIfMissing("ManaPotion", manaPotion, LoadOrCreateLiquidMaterial("ManaPotionLiquid", s_ManaColor), glass, burst);

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(PotionEditorUtility.PrefabFolder));
            Debug.Log($"[Potions] Potion assets ready in {PotionEditorUtility.DataFolder} and {PotionEditorUtility.PrefabFolder}.");
        }

        static T LoadOrCreateAsset<T>(string assetName, Action<T> initialize) where T : ScriptableObject
        {
            var path = $"{PotionEditorUtility.DataFolder}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
                return existing;

            var asset = ScriptableObject.CreateInstance<T>();
            initialize(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static Material LoadOrCreateMaterial(string materialName, Color color) =>
            EditorAssetUtility.GetOrCreateLitMaterial($"{PotionEditorUtility.DataFolder}/{materialName}.mat", color);

        static Material LoadOrCreateLiquidMaterial(string materialName, Color color)
        {
            var path = $"{PotionEditorUtility.DataFolder}/{materialName}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var material = EditorAssetUtility.GetOrCreateLitMaterial(path, color);
            PotionEditorUtility.ConfigureLiquidMaterial(material, color);
            return material;
        }

        // Saved as an asset so the particle shader is referenced and therefore included in builds.
        static Material LoadOrCreateBurstMaterial()
        {
            var path = $"{PotionEditorUtility.DataFolder}/PotionBurst.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var material = PotionBurstFactory.CreateDefaultMaterial();
            if (material != null)
                AssetDatabase.CreateAsset(material, path);

            return material;
        }

        static void CreatePrefabIfMissing(string prefabName, PotionDefinition definition, Material liquid, Material glass, Material burst)
        {
            var path = $"{PotionEditorUtility.PrefabFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                Debug.Log($"[Potions] {path} already exists – skipped.");
                return;
            }

            var root = BuildPotion(prefabName, definition, liquid, glass, burst);
            try
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static GameObject BuildPotion(string prefabName, PotionDefinition definition, Material liquid, Material glass, Material burst)
        {
            var root = new GameObject(prefabName);

            Renderer liquidRenderer;
            var visual = ChemistrySetBottleFactory.IsAvailable
                ? ChemistrySetBottleFactory.CreateVisual(root.transform, liquid, out liquidRenderer)
                : CreatePlaceholderVisual(root.transform, liquid, glass, out liquidRenderer);

            var spout = new GameObject(PotionEditorUtility.SpoutName).transform;
            spout.SetParent(root.transform, false);

            root.AddComponent<CapsuleCollider>();
            PotionEditorUtility.FitToVisual(root.transform, visual); // sizes the collider, puts the spout on top

            var body = root.AddComponent<Rigidbody>();
            body.mass = k_BottleMass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var grab = root.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            grab.throwOnDetach = true;
            grab.predictedVisualsTransform = visual;

            root.AddComponent<GrabHaptics>();
            root.AddComponent<RespawnWhenLost>();

            root.AddComponent<PotionBottle>().Definition = definition;
            PotionEditorUtility.SetReference(root.AddComponent<PotionLiquidTint>(), "m_LiquidRenderer", liquidRenderer);
            PotionEditorUtility.SetReference(root.AddComponent<PotionDrinkDetector>(), "m_Spout", spout);

            var feedback = root.AddComponent<PotionConsumeFeedback>();
            PotionEditorUtility.SetReference(feedback, "m_EffectOrigin", spout);
            if (burst != null)
                PotionEditorUtility.SetReference(feedback, "m_BurstMaterial", burst);

            root.AddComponent<SpentPotionDespawner>();
            return root;
        }

        /// <summary>Two primitive cylinders (liquid body + glass neck), used when the chemistry set model is not in the project.</summary>
        static Transform CreatePlaceholderVisual(Transform root, Material liquid, Material glass, out Renderer liquidRenderer)
        {
            var visual = EditorAssetUtility.CreateEmpty(PotionEditorUtility.VisualName, root, Vector3.zero);
            liquidRenderer = CreateCylinderPart("Liquid", visual, 0f, k_BodyHeight, k_BodyDiameter, liquid);
            CreateCylinderPart("Neck", visual, k_BodyHeight, k_NeckHeight, k_NeckDiameter, glass);
            return visual;
        }

        /// <summary>A cylinder from <paramref name="bottomY"/> up by <paramref name="height"/>, without collider.</summary>
        static Renderer CreateCylinderPart(string partName, Transform parent, float bottomY, float height, float diameter, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = partName;
            Object.DestroyImmediate(part.GetComponent<Collider>()); // colliders live on the root only

            // Unity's cylinder primitive is 2 m tall and 1 m wide.
            part.transform.SetParent(parent, false);
            part.transform.localPosition = new Vector3(0f, bottomY + height * 0.5f, 0f);
            part.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);

            var partRenderer = part.GetComponent<MeshRenderer>();
            partRenderer.sharedMaterial = material;
            return partRenderer;
        }
    }
}
