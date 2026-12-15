using LightSouls.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.2 – Turns scene objects into grabbable props (Grip to grab, release to drop / throw):
    /// collider, <see cref="Rigidbody"/>, <see cref="XRGrabInteractable"/> (throw on detach),
    /// <see cref="GrabHaptics"/> and <see cref="RespawnWhenLost"/>. Only adds what is missing.
    /// </summary>
    public static class GrabbableSetup
    {
        const string k_MenuPath = "LightSouls/Setup/Make Selected Grabbable";
        const string k_UndoName = "Make Selected Grabbable";

        [MenuItem(k_MenuPath, true)]
        static bool CanMakeSelectionGrabbable() => Selection.gameObjects.Length > 0;

        [MenuItem(k_MenuPath)]
        static void MakeSelectionGrabbable()
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(k_UndoName);
            var undoGroup = Undo.GetCurrentGroup();

            var report = new SetupReport(k_UndoName);
            foreach (var target in Selection.gameObjects)
            {
                if (EditorUtility.IsPersistent(target))
                {
                    report.Warn($"Skipped '{target.name}': it is an asset. Select objects in the scene (or open the prefab).", target);
                    continue;
                }

                MakeGrabbable(target);
                EditorSceneManager.MarkSceneDirty(target.scene);
                report.Add($"'{target.name}' is grabbable.");
            }

            Undo.CollapseUndoOperations(undoGroup);
            report.Log();
        }

        /// <summary>Adds everything <paramref name="target"/> needs to be grabbed and thrown (undoable).</summary>
        public static XRGrabInteractable MakeGrabbable(GameObject target)
        {
            EnsureDynamicCollider(target);

            // Order matters: XRGrabInteractable and RespawnWhenLost require a Rigidbody, GrabHaptics an interactable.
            UndoableComponents.AddIfMissing<Rigidbody>(target);
            var grab = UndoableComponents.AddIfMissing<XRGrabInteractable>(target);
            UndoableComponents.AddIfMissing<GrabHaptics>(target);
            UndoableComponents.AddIfMissing<RespawnWhenLost>(target);

            Undo.RecordObject(grab, k_UndoName);
            grab.throwOnDetach = true;
            if (PrefabUtility.IsPartOfPrefabInstance(grab))
                PrefabUtility.RecordPrefabInstancePropertyModifications(grab);

            return grab;
        }

        static void EnsureDynamicCollider(GameObject target)
        {
            if (target.GetComponentInChildren<Collider>(true) == null)
            {
                Undo.AddComponent<BoxCollider>(target);
                return;
            }

            // A non-kinematic Rigidbody only works with convex mesh colliders.
            foreach (var meshCollider in target.GetComponentsInChildren<MeshCollider>(true))
            {
                if (meshCollider.convex)
                    continue;

                Undo.RecordObject(meshCollider, k_UndoName);
                meshCollider.convex = true;
            }
        }
    }
}
