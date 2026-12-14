using System;
using LightSouls.Locomotion;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.3 + K1.4 – Configures the Starter Assets <see cref="ControllerInputActionManager"/>s of the rig
    /// for the LIGHTSOULS comfort scheme: LEFT stick = teleport only, RIGHT stick = snap turn only.
    /// <list type="bullet">
    /// <item>Both hands: smooth motion and smooth turn off, so the manager enables teleport + snap turn actions.</item>
    /// <item>Right hand: teleport mode actions cleared, so the right stick can never start a teleport.</item>
    /// </list>
    /// Left-hand snap turn is switched off at runtime by <c>LightSouls.Locomotion.ComfortLocomotion</c>.
    /// </summary>
    public static class ComfortLocomotionSetup
    {
        const string k_MenuPath = "LightSouls/Setup/Configure Comfort Locomotion";

        // Serialized field names in Starter Assets 3.4.1 ControllerInputActionManager.cs.
        const string k_SmoothMotionField = "m_SmoothMotionEnabled";
        const string k_SmoothTurnField = "m_SmoothTurnEnabled";
        const string k_TeleportModeField = "m_TeleportMode";
        const string k_TeleportModeCancelField = "m_TeleportModeCancel";

        const string k_LeftKeyword = "Left";
        const string k_RightKeyword = "Right";

        enum Hand
        {
            Unknown,
            Left,
            Right,
        }

        [MenuItem(k_MenuPath)]
        static void ConfigureOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            var rig = SceneQuery.FindRig(scene);
            if (rig == null)
            {
                EditorUtility.DisplayDialog("Configure Comfort Locomotion",
                    "The open scene has no XR Origin. Use 'LightSouls/Setup/Add XR Rig To Open Scene' first.", "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Configure Comfort Locomotion");
            var undoGroup = Undo.GetCurrentGroup();

            var report = new SetupReport($"Configure Comfort Locomotion ({scene.name})");
            Configure(rig, report);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(scene);
            report.Log();
        }

        /// <summary>Applies the left-teleport / right-snap-turn scheme to every controller manager under <paramref name="rig"/>.</summary>
        public static void Configure(XROrigin rig, SetupReport report)
        {
            var leftCount = 0;
            var rightCount = 0;

            foreach (var manager in rig.GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                switch (DetectHand(manager.transform, rig.transform))
                {
                    case Hand.Left:
                        Apply(manager, allowTeleport: true, report);
                        report.Add($"'{manager.name}': teleport + (unused) snap turn, smooth move/turn off.");
                        leftCount++;
                        break;

                    case Hand.Right:
                        Apply(manager, allowTeleport: false, report);
                        report.Add($"'{manager.name}': snap turn only, teleport actions cleared.");
                        rightCount++;
                        break;

                    default:
                        report.Warn($"Could not tell if '{manager.name}' is the left or right controller (name contains neither '{k_LeftKeyword}' nor '{k_RightKeyword}'); left unchanged.", manager);
                        break;
                }
            }

            if (leftCount != 1 || rightCount != 1)
                report.Warn($"Expected one left and one right ControllerInputActionManager under '{rig.name}', found {leftCount} left / {rightCount} right.", rig);

            // Without it the left stick would snap turn as well as teleport.
            if (rig.GetComponent<ComfortLocomotion>() == null)
                report.Warn($"'{rig.name}' has no ComfortLocomotion component; run 'LightSouls/Setup/Add XR Rig To Open Scene' so left-hand snap turn gets disabled.", rig);
        }

        static Hand DetectHand(Transform start, Transform rigRoot)
        {
            for (var current = start; current != null && current != rigRoot; current = current.parent)
            {
                if (ContainsWord(current.name, k_LeftKeyword))
                    return Hand.Left;

                if (ContainsWord(current.name, k_RightKeyword))
                    return Hand.Right;
            }

            return Hand.Unknown;
        }

        static bool ContainsWord(string text, string word) => text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;

        static void Apply(ControllerInputActionManager manager, bool allowTeleport, SetupReport report)
        {
            var serialized = new SerializedObject(manager);

            SetBool(serialized, k_SmoothMotionField, false, report);
            SetBool(serialized, k_SmoothTurnField, false, report);

            if (!allowTeleport)
            {
                ClearReference(serialized, k_TeleportModeField, report);
                ClearReference(serialized, k_TeleportModeCancelField, report);
            }

            // Records Undo and, on a prefab instance, the property overrides.
            serialized.ApplyModifiedProperties();
            if (PrefabUtility.IsPartOfPrefabInstance(manager))
                PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
        }

        static void SetBool(SerializedObject serialized, string field, bool value, SetupReport report)
        {
            var property = FindProperty(serialized, field, report);
            if (property != null)
                property.boolValue = value;
        }

        static void ClearReference(SerializedObject serialized, string field, SetupReport report)
        {
            var property = FindProperty(serialized, field, report);
            if (property != null)
                property.objectReferenceValue = null;
        }

        static SerializedProperty FindProperty(SerializedObject serialized, string field, SetupReport report)
        {
            var property = serialized.FindProperty(field);
            if (property == null)
                report.Warn($"Field '{field}' not found on {serialized.targetObject.GetType().Name}; the Starter Assets version may have changed.", serialized.targetObject);

            return property;
        }
    }
}
