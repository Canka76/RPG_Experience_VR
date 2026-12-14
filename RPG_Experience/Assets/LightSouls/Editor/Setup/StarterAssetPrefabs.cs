using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.1 – Asset paths of the XR Interaction Toolkit 3.4.1 Starter Assets sample used by the setup menus.
    /// Update the paths here if the sample is re-imported for another XRI version.
    /// </summary>
    public static class StarterAssetPrefabs
    {
        const string k_SampleRoot = "Assets/Samples/XR Interaction Toolkit/3.4.1/Starter Assets/";

        public const string k_XRRig = k_SampleRoot + "Prefabs/XR Origin (XR Rig).prefab";
        public const string k_TunnelingVignette = k_SampleRoot + "TunnelingVignette/TunnelingVignette.prefab";

        /// <summary>Loads the prefab at <paramref name="path"/>; logs an error and returns null when it is missing.</summary>
        public static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                Debug.LogError($"[LightSouls Setup] Prefab not found at '{path}'. Import the XR Interaction Toolkit 3.4.1 'Starter Assets' sample (Package Manager > XR Interaction Toolkit > Samples).");

            return prefab;
        }
    }
}
