#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace LightSouls.Locomotion
{
    /// <summary>
    /// Editor-only loader for the XR Interaction Simulator that skips instantiation whenever a real VR headset
    /// or OpenXR subsystem is running, preventing <see cref="SimulatedDeviceLifecycleManager"/> from removing
    /// the real HMD and pinning the camera to the floor.
    /// </summary>
    static class AutoXRSimulator
    {
        const string k_SimulatorPrefabPath =
            "Assets/Samples/XR Interaction Toolkit/3.4.1/XR Interaction Simulator/XR Interaction Simulator.prefab";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.name.StartsWith("InitTestScene"))
                return;

            if (XRInteractionSimulator.instance != null || XRDeviceSimulator.instance != null)
                return;

            if (HasActiveRealHeadset())
            {
                Debug.Log("[AutoXRSimulator] Real VR headset active; skipping XR Interaction Simulator.");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_SimulatorPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[AutoXRSimulator] Simulator prefab not found at '{k_SimulatorPrefabPath}'.");
                return;
            }

            var instance = Object.Instantiate(prefab);
            instance.name = prefab.name;
            Object.DontDestroyOnLoad(instance);
        }

        static bool HasActiveRealHeadset()
        {
            var displaySubsystems = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displaySubsystems);
            for (var i = 0; i < displaySubsystems.Count; i++)
            {
                if (displaySubsystems[i].running)
                    return true;
            }

            var inputSubsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(inputSubsystems);
            for (var i = 0; i < inputSubsystems.Count; i++)
            {
                if (inputSubsystems[i].running)
                    return true;
            }

            foreach (var device in InputSystem.devices)
            {
                if (device is XRHMD && !(device is XRSimulatedHMD))
                    return true;
            }

            return false;
        }
    }
}
#endif
