using LightSouls.Locomotion;
using LightSouls.Player;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.1 – One-click XR setup of the open scene:
    /// <list type="bullet">
    /// <item>Adds the Starter Assets "XR Origin (XR Rig)" when the scene has no XR Origin.</item>
    /// <item>Removes other cameras tagged MainCamera that are not part of the rig.</item>
    /// <item>Makes sure there is exactly one <see cref="XRInteractionManager"/>.</item>
    /// <item>Adds the player components (K9.1 stats, K1.3/K1.4 comfort locomotion) to the rig root.</item>
    /// <item>Adds the tunneling vignette under the rig camera and runs <see cref="ComfortLocomotionSetup"/>.</item>
    /// </list>
    /// Safe to run repeatedly: every step only changes what is missing. Everything is undoable as one step.
    /// </summary>
    public static class XRRigSetup
    {
        const string k_MenuPath = "LightSouls/Setup/Add XR Rig To Open Scene";
        const string k_UndoName = "Add XR Rig To Open Scene";
        const string k_MainCameraTag = "MainCamera";
        const string k_InteractionManagerName = "XR Interaction Manager";

        [MenuItem(k_MenuPath)]
        static void AddToOpenScene() => Run();

        /// <summary>
        /// Sets up the XR rig in the active scene and returns it,
        /// or null when the Starter Assets rig prefab could not be loaded.
        /// </summary>
        public static XROrigin Run()
        {
            var scene = SceneManager.GetActiveScene();
            var report = new SetupReport($"XR rig setup ({scene.name})");

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(k_UndoName);
            var undoGroup = Undo.GetCurrentGroup();

            var rig = EnsureRig(scene, report);
            if (rig != null)
            {
                // Cameras first: a kept interaction manager must not sit on a camera that gets removed.
                RemoveForeignMainCameras(scene, rig, report);
                EnsureSingleInteractionManager(scene, report);
                AddPlayerComponents(rig.gameObject, report);
                EnsureTunnelingVignette(rig, report);
                ComfortLocomotionSetup.Configure(rig, report);
                EditorSceneManager.MarkSceneDirty(scene);
            }

            Undo.CollapseUndoOperations(undoGroup);
            report.Log();
            return rig;
        }

        static XROrigin EnsureRig(Scene scene, SetupReport report)
        {
            var existing = SceneQuery.FindRig(scene);
            if (existing != null)
            {
                report.Add($"Using existing XR Origin '{existing.name}'.");
                return existing;
            }

            var prefab = StarterAssetPrefabs.Load(StarterAssetPrefabs.k_XRRig);
            if (prefab == null)
            {
                report.Warn("XR rig prefab missing; nothing was set up.");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(instance, k_UndoName);

            var rig = instance.GetComponent<XROrigin>();
            if (rig == null)
            {
                report.Warn($"'{prefab.name}' has no XROrigin on its root; check {StarterAssetPrefabs.k_XRRig}.", instance);
                return null;
            }

            report.Add($"Added '{instance.name}' from the Starter Assets.");
            return rig;
        }

        static void EnsureSingleInteractionManager(Scene scene, SetupReport report)
        {
            var managers = SceneQuery.FindAll<XRInteractionManager>(scene);
            if (managers.Count == 0)
            {
                var managerObject = new GameObject(k_InteractionManagerName);
                SceneManager.MoveGameObjectToScene(managerObject, scene);
                managerObject.AddComponent<XRInteractionManager>();
                Undo.RegisterCreatedObjectUndo(managerObject, k_UndoName);
                report.Add($"Created '{k_InteractionManagerName}'.");
                return;
            }

            for (var i = 1; i < managers.Count; i++)
            {
                report.Add($"Removed extra XRInteractionManager on '{managers[i].name}' (kept the one on '{managers[0].name}').");
                Undo.DestroyObjectImmediate(managers[i]);
            }
        }

        static void RemoveForeignMainCameras(Scene scene, XROrigin rig, SetupReport report)
        {
            foreach (var camera in SceneQuery.FindAll<Camera>(scene))
            {
                if (camera == null) // destroyed earlier in this loop (two cameras on one GameObject)
                    continue;

                var cameraObject = camera.gameObject;
                if (!cameraObject.CompareTag(k_MainCameraTag) || cameraObject.transform.IsChildOf(rig.transform))
                    continue;

                if (PrefabUtility.IsPartOfPrefabInstance(cameraObject) && !PrefabUtility.IsOutermostPrefabInstanceRoot(cameraObject))
                {
                    Undo.RecordObject(cameraObject, k_UndoName);
                    cameraObject.SetActive(false);
                    report.Warn($"Main camera '{cameraObject.name}' is inside a prefab instance and was only deactivated; remove it from that prefab.", cameraObject);
                    continue;
                }

                report.Add($"Removed main camera '{cameraObject.name}' (the rig brings its own).");
                Undo.DestroyObjectImmediate(cameraObject);
            }
        }

        static void AddPlayerComponents(GameObject rigRoot, SetupReport report)
        {
            // PlayerStats first: StatRegeneration requires it.
            UndoableComponents.AddIfMissing<PlayerStats>(rigRoot, report);
            UndoableComponents.AddIfMissing<StatRegeneration>(rigRoot, report);
            UndoableComponents.AddIfMissing<ComfortLocomotion>(rigRoot, report);
        }

        static void EnsureTunnelingVignette(XROrigin rig, SetupReport report)
        {
            if (rig.GetComponentInChildren<TunnelingVignetteController>(true) != null)
            {
                report.Add("Tunneling vignette already present.");
                return;
            }

            if (rig.Camera == null)
            {
                report.Warn($"'{rig.name}' has no camera assigned in XROrigin; tunneling vignette not added.", rig);
                return;
            }

            var prefab = StarterAssetPrefabs.Load(StarterAssetPrefabs.k_TunnelingVignette);
            if (prefab == null)
            {
                report.Warn("Tunneling vignette prefab missing; teleport and snap turn will have no vignette.");
                return;
            }

            var cameraTransform = rig.Camera.transform;
            var vignette = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cameraTransform);
            vignette.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Undo.RegisterCreatedObjectUndo(vignette, k_UndoName);
            report.Add($"Added '{vignette.name}' under '{cameraTransform.name}'.");
        }
    }
}
