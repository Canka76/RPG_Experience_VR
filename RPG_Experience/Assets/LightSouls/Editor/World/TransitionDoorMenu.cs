using LightSouls.World;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 – Menu "LightSouls/World/Create Transition Door": (re)builds the placeholder Workshop → Dungeon door prefab
    /// (stone frame, swinging wooden panel, trigger volume in front of the door) with its components wired.
    /// </summary>
    public static class TransitionDoorMenu
    {
        const string k_MenuPath = "LightSouls/World/Create Transition Door";
        const string k_PrefabPath = "Assets/LightSouls/Prefabs/World/TransitionDoor.prefab";
        const string k_FadeMaterialPath = "Assets/LightSouls/Data/Materials/ScreenFade.mat";

        // Placeholder dimensions in metres. Pivot = floor, centre of the doorway; the player approaches from -Z.
        const float k_OpeningWidth = 1.05f;
        const float k_OpeningHeight = 2.2f;
        const float k_PostWidth = 0.15f;
        const float k_FrameDepth = 0.2f;
        const float k_PanelThickness = 0.06f;
        const float k_PanelGap = 0.035f;
        const float k_TriggerDepth = 1.0f;
        const float k_TriggerDepthBehindDoor = 0.25f;

        static readonly Color s_StoneColor = new Color(0.45f, 0.45f, 0.48f);
        static readonly Color s_DoorWoodColor = new Color(0.32f, 0.2f, 0.11f);

        [MenuItem(k_MenuPath)]
        static void CreateTransitionDoor()
        {
            var root = BuildDoor();
            var prefab = EditorAssetUtility.SaveAsPrefab(root, k_PrefabPath);

            if (prefab != null)
            {
                Debug.Log($"[LightSouls] Transition door prefab saved to '{k_PrefabPath}'. Place it in the workshop, set the target scene " +
                          "and add that scene (with a SpawnPoint) to the build scene list.", prefab);
            }
        }

        static GameObject BuildDoor()
        {
            var stone = EditorAssetUtility.GetOrCreateMaterial("Placeholder_Stone", s_StoneColor);
            var doorWood = EditorAssetUtility.GetOrCreateMaterial("Placeholder_DoorWood", s_DoorWoodColor);

            var root = new GameObject("TransitionDoor");

            // Trigger volume: covers the doorway and reaches in front of it, so walking up to the (closed) door counts.
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(k_OpeningWidth + k_PostWidth, k_OpeningHeight, k_TriggerDepth);
            trigger.center = new Vector3(0f, k_OpeningHeight * 0.5f, k_TriggerDepthBehindDoor - k_TriggerDepth * 0.5f);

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

            // Frame (solid colliders).
            var frame = EditorAssetUtility.CreateEmpty("Frame", root.transform, Vector3.zero);
            var postHeight = k_OpeningHeight + k_PostWidth;
            var postX = (k_OpeningWidth + k_PostWidth) * 0.5f;
            var postScale = new Vector3(k_PostWidth, postHeight, k_FrameDepth);
            EditorAssetUtility.CreatePart("PostLeft", PrimitiveType.Cube, frame, new Vector3(-postX, postHeight * 0.5f, 0f),
                postScale, stone, keepCollider: true);
            EditorAssetUtility.CreatePart("PostRight", PrimitiveType.Cube, frame, new Vector3(postX, postHeight * 0.5f, 0f),
                postScale, stone, keepCollider: true);
            EditorAssetUtility.CreatePart("Lintel", PrimitiveType.Cube, frame,
                new Vector3(0f, k_OpeningHeight + k_PostWidth * 0.5f, 0f),
                new Vector3(k_OpeningWidth + 2f * k_PostWidth, k_PostWidth, k_FrameDepth), stone, keepCollider: true);

            // Panel on a hinge at the left edge of the opening; DoorSwing rotates the hinge.
            var hinge = EditorAssetUtility.CreateEmpty("Hinge", root.transform, new Vector3(-k_OpeningWidth * 0.5f, 0f, 0f));
            var panelWidth = k_OpeningWidth - k_PanelGap;
            var panelHeight = k_OpeningHeight - k_PanelGap;
            EditorAssetUtility.CreatePart("Panel", PrimitiveType.Cube, hinge,
                new Vector3(panelWidth * 0.5f, panelHeight * 0.5f, 0f),
                new Vector3(panelWidth, panelHeight, k_PanelThickness), doorWood, keepCollider: true);
            var swing = hinge.gameObject.AddComponent<DoorSwing>();

            UnityEventTools.AddPersistentListener(door.Opened, swing.Open);
            EditorUtility.SetDirty(door);

            return root;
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
