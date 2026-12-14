using LightSouls.World;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 – Menu "LightSouls/World/Create Transition Door": (re)builds the Workshop → Dungeon door prefab with its
    /// components wired. The look is Poly Haven's castle double door (<see cref="CastleDoorBuilder"/>) when it is in the
    /// project, otherwise the primitive placeholder (<see cref="PlaceholderDoorBuilder"/>). The trigger volume is sized to
    /// whichever doorway was built and reaches in front of the door.
    /// </summary>
    public static class TransitionDoorMenu
    {
        const string k_MenuPath = "LightSouls/World/Create Transition Door";
        const string k_PrefabPath = "Assets/LightSouls/Prefabs/World/TransitionDoor.prefab";
        const string k_FadeMaterialPath = "Assets/LightSouls/Data/Materials/ScreenFade.mat";

        // Trigger depth in metres. The player approaches from -Z.
        const float k_TriggerDepth = 1.0f;
        const float k_TriggerDepthBehindDoor = 0.25f;

        [MenuItem(k_MenuPath)]
        static void CreateTransitionDoor()
        {
            var root = BuildDoor(out var usedCastleModel);
            var prefab = EditorAssetUtility.SaveAsPrefab(root, k_PrefabPath);

            if (prefab != null)
            {
                var look = usedCastleModel ? "castle door model" : "placeholder (castle door FBX not found)";
                Debug.Log($"[LightSouls] Transition door prefab saved to '{k_PrefabPath}' using the {look}. Place it in the workshop, " +
                          "set the target scene and add that scene (with a SpawnPoint) to the build scene list.", prefab);
            }
        }

        static GameObject BuildDoor(out bool usedCastleModel)
        {
            var root = new GameObject("TransitionDoor");

            // Trigger volume: covers the doorway and reaches in front of it, so walking up to the (closed) door counts.
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;

            // Kinematic body: trigger events fire against the player's CharacterController however the rig moved.
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var door = root.AddComponent<SceneTransitionDoor>();
            var fadeMaterial = GetOrCreateFadeMaterial();
            if (fadeMaterial != null)
            {
                var serializedDoor = new SerializedObject(door);
                serializedDoor.FindProperty("m_Fade.m_FadeMaterial").objectReferenceValue = fadeMaterial;
                serializedDoor.ApplyModifiedPropertiesWithoutUndo();
            }

            var castleModel = ThirdPartyArt.LoadModel(ThirdPartyArt.CastleDoorModelPath);
            usedCastleModel = castleModel != null;
            var visual = usedCastleModel
                ? CastleDoorBuilder.Build(root.transform, castleModel)
                : PlaceholderDoorBuilder.Build(root.transform);

            FitTrigger(trigger, visual.Opening);
            foreach (var swing in visual.Swings)
                UnityEventTools.AddPersistentListener(door.Opened, swing.Open);

            EditorUtility.SetDirty(door);
            return root;
        }

        /// <summary>Covers the opening from the floor up, from slightly behind the door plane to k_TriggerDepth in front of it.</summary>
        static void FitTrigger(BoxCollider trigger, Bounds opening)
        {
            trigger.size = new Vector3(opening.size.x, opening.max.y, k_TriggerDepth);
            trigger.center = new Vector3(opening.center.x, opening.max.y * 0.5f,
                opening.center.z + k_TriggerDepthBehindDoor - k_TriggerDepth * 0.5f);
        }

        static Material GetOrCreateFadeMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_FadeMaterialPath);
            if (material == null)
            {
                var shader = Shader.Find(ScreenFader.DefaultShaderName);
                if (shader == null)
                {
                    Debug.LogError($"[LightSouls] Shader '{ScreenFader.DefaultShaderName}' not found; cannot create '{k_FadeMaterialPath}'.");
                    return null;
                }

                material = new Material(shader) { name = "ScreenFade" };
                material.SetColor("_BaseColor", Color.black);
                EditorAssetUtility.EnsureFolder(EditorAssetUtility.MaterialFolder);
                AssetDatabase.CreateAsset(material, k_FadeMaterialPath);
            }

            // Configure after CreateAsset as well so URP asset validation does not reset renderQueue to 3000.
            ScreenFader.ConfigureFadeMaterial(material);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
