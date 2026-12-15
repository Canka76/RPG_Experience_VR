using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.1 – Read-only lookups in an open scene, shared by the setup menus.
    /// Searches only the given scene (not other loaded scenes) and includes inactive objects.
    /// </summary>
    public static class SceneQuery
    {
        /// <summary>All components of type <typeparamref name="T"/> in <paramref name="scene"/>, inactive ones included.</summary>
        public static List<T> FindAll<T>(Scene scene) where T : Component
        {
            var results = new List<T>();
            foreach (var root in scene.GetRootGameObjects())
                results.AddRange(root.GetComponentsInChildren<T>(true));

            return results;
        }

        /// <summary>The XR Origin of <paramref name="scene"/>, or null when the scene has none.</summary>
        public static XROrigin FindRig(Scene scene)
        {
            var rigs = FindAll<XROrigin>(scene);
            if (rigs.Count > 1)
                Debug.LogWarning($"[LightSouls Setup] Scene '{scene.name}' has {rigs.Count} XR Origins; using '{rigs[0].name}'. Remove the extra rigs.", rigs[0]);

            return rigs.Count > 0 ? rigs[0] : null;
        }
    }
}
