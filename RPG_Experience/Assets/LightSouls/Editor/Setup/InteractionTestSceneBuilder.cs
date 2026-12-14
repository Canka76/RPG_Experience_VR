using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.1 – K1.4 – Builds and saves a small test scene for grab/release, teleport and snap turn:
    /// light, 20 x 20 m teleportable floor, a table with two grabbable cubes and a grabbable cylinder,
    /// and the fully configured XR rig (<see cref="XRRigSetup"/>).
    /// </summary>
    public static class InteractionTestSceneBuilder
    {
        const string k_MenuPath = "LightSouls/Setup/Create Interaction Test Scene";
        const string k_UndoName = "Create Interaction Test Scene";

        const string k_ScenesParentFolder = "Assets/LightSouls";
        const string k_ScenesFolderName = "Scenes";
        const string k_ScenesFolder = k_ScenesParentFolder + "/" + k_ScenesFolderName;
        const string k_ScenePath = k_ScenesFolder + "/InteractionTest.unity";

        // Starter Assets teleport interactor and "Teleport Area" prefab both use interaction layer 31 named "Teleport".
        const string k_TeleportLayerName = "Teleport";
        const int k_FallbackTeleportLayer = 31;

        const float k_FloorSize = 20f;
        const float k_PlaneMeshSize = 10f; // Unity's built-in plane is 10 x 10 units at scale 1.

        const float k_TableWidth = 1.2f;
        const float k_TableHeight = 0.75f;
        const float k_TableDepth = 0.6f;
        const float k_TableDistance = 1f; // in front of the rig (+Z)

        const float k_PropSize = 0.1f;
        const float k_PropSpacing = 0.3f;
        const float k_PropDropGap = 0.01f; // spawn slightly above the table top so nothing starts intersecting
        const float k_CylinderMeshHeight = 2f; // Unity's built-in cylinder is 2 units tall at scale 1.

        const float k_SunPitch = 50f;
        const float k_SunYaw = -30f;

        [MenuItem(k_MenuPath)]
        static void CreateScene()
        {
            if (!ConfirmOverwrite() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            // Empty setup: the default one adds a Main Camera that the rig would replace anyway.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateSun();
            CreateTeleportFloor();
            CreateTable();
            CreateProps();
            XRRigSetup.Run();

            EnsureScenesFolder();
            if (EditorSceneManager.SaveScene(scene, k_ScenePath))
                Debug.Log($"[LightSouls Setup] Saved interaction test scene to {k_ScenePath}.");
            else
                Debug.LogError($"[LightSouls Setup] Could not save the interaction test scene to {k_ScenePath}.");
        }

        static bool ConfirmOverwrite()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(k_ScenePath) == null)
                return true;

            return EditorUtility.DisplayDialog("Create Interaction Test Scene",
                $"{k_ScenePath} already exists. Overwrite it?", "Overwrite", "Cancel");
        }

        static void EnsureScenesFolder()
        {
            if (!AssetDatabase.IsValidFolder(k_ScenesFolder))
                AssetDatabase.CreateFolder(k_ScenesParentFolder, k_ScenesFolderName);
        }

        static void CreateSun()
        {
            var sun = new GameObject("Directional Light");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(k_SunPitch, k_SunYaw, 0f);
            Undo.RegisterCreatedObjectUndo(sun, k_UndoName);
        }

        static void CreateTeleportFloor()
        {
            var planeScale = k_FloorSize / k_PlaneMeshSize;
            var floor = CreatePrimitive(PrimitiveType.Plane, "Teleport Floor", Vector3.zero, new Vector3(planeScale, 1f, planeScale));

            // The plane's MeshCollider is picked up automatically by the interactable at runtime.
            var area = Undo.AddComponent<TeleportationArea>(floor);
            area.interactionLayers = TeleportInteractionLayers();
            area.matchDirectionalInput = true; // same as the Starter Assets "Teleport Area" prefab
        }

        static InteractionLayerMask TeleportInteractionLayers()
        {
            var mask = InteractionLayerMask.GetMask(k_TeleportLayerName);
            if (mask != 0)
                return mask;

            Debug.LogWarning($"[LightSouls Setup] Interaction layer '{k_TeleportLayerName}' not found; using layer {k_FallbackTeleportLayer} like the Starter Assets.");
            return 1 << k_FallbackTeleportLayer;
        }

        static void CreateTable()
        {
            var center = new Vector3(0f, k_TableHeight * 0.5f, k_TableDistance);
            CreatePrimitive(PrimitiveType.Cube, "Table", center, new Vector3(k_TableWidth, k_TableHeight, k_TableDepth));
        }

        static void CreateProps()
        {
            var propY = k_TableHeight + k_PropSize * 0.5f + k_PropDropGap;
            var cubeScale = Vector3.one * k_PropSize;

            var cubeA = CreatePrimitive(PrimitiveType.Cube, "Grabbable Cube A", new Vector3(-k_PropSpacing, propY, k_TableDistance), cubeScale);
            GrabbableSetup.MakeGrabbable(cubeA);

            var cubeB = CreatePrimitive(PrimitiveType.Cube, "Grabbable Cube B", new Vector3(0f, propY, k_TableDistance), cubeScale);
            GrabbableSetup.MakeGrabbable(cubeB);

            var cylinderScale = new Vector3(k_PropSize, k_PropSize / k_CylinderMeshHeight, k_PropSize);
            var cylinder = CreatePrimitive(PrimitiveType.Cylinder, "Grabbable Cylinder", new Vector3(k_PropSpacing, propY, k_TableDistance), cylinderScale);
            ReplaceCapsuleWithConvexMesh(cylinder);
            GrabbableSetup.MakeGrabbable(cylinder);
        }

        /// <summary>
        /// The cylinder primitive comes with a CapsuleCollider; at this size the capsule is a sphere
        /// and the prop would roll off the table, so use the real (convex) cylinder shape instead.
        /// </summary>
        static void ReplaceCapsuleWithConvexMesh(GameObject cylinder)
        {
            var capsule = cylinder.GetComponent<CapsuleCollider>();
            if (capsule != null)
                Undo.DestroyObjectImmediate(capsule);

            var meshCollider = Undo.AddComponent<MeshCollider>(cylinder);
            meshCollider.sharedMesh = cylinder.GetComponent<MeshFilter>().sharedMesh;
            meshCollider.convex = true;
        }

        static GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 position, Vector3 scale)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetPositionAndRotation(position, Quaternion.identity);
            primitive.transform.localScale = scale;
            Undo.RegisterCreatedObjectUndo(primitive, k_UndoName);
            return primitive;
        }
    }
}
