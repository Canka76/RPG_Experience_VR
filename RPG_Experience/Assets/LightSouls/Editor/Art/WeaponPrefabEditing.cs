using System;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Small helpers shared by <see cref="SwordModelSwap"/> and <see cref="StaffModelSwap"/>: edit a prefab asset in
    /// isolation, find the children the runtime scripts reference, drop placeholder meshes, measure a visual.
    /// </summary>
    internal static class WeaponPrefabEditing
    {
        /// <summary>Loads the prefab's contents, runs <paramref name="edit"/> and saves only if it returns true.</summary>
        public static bool Edit(string prefabPath, Func<GameObject, bool> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (!edit(root))
                    return false;

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>The direct child <paramref name="name"/> of <paramref name="root"/>; logs an error when it is missing.</summary>
        public static Transform FindChild(Transform root, string name)
        {
            var child = root.Find(name);
            if (child == null)
                Debug.LogError($"[Weapons] '{root.name}' has no child '{name}': prefab left unchanged.", root);
            return child;
        }

        /// <summary>Removes the primitive placeholder mesh of a child but keeps the child (its collider, its name).</summary>
        public static void RemovePlaceholderMesh(Transform part)
        {
            if (part.TryGetComponent<MeshRenderer>(out var renderer))
                UnityEngine.Object.DestroyImmediate(renderer, true);
            if (part.TryGetComponent<MeshFilter>(out var filter))
                UnityEngine.Object.DestroyImmediate(filter, true);
        }

        /// <summary>Replaces the child <paramref name="name"/> (if any) with a new empty child at the root's origin.</summary>
        public static Transform RecreateChild(Transform root, string name)
        {
            var existing = root.Find(name);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing.gameObject, true);

            var child = new GameObject(name).transform;
            child.SetParent(root, false);
            return child;
        }

        /// <summary>Exact bounds of every mesh below <paramref name="visual"/>, in <paramref name="root"/>'s local space.</summary>
        public static Bounds MeshBoundsIn(Transform root, Transform visual)
        {
            var bounds = new Bounds();
            var hasPoint = false;
            var toRoot = root.worldToLocalMatrix;
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                    continue;

                var matrix = toRoot * filter.transform.localToWorldMatrix;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var point = matrix.MultiplyPoint3x4(vertex);
                    if (hasPoint)
                        bounds.Encapsulate(point);
                    else
                        bounds = new Bounds(point, Vector3.zero);
                    hasPoint = true;
                }
            }

            return bounds;
        }

        public static void SetLocalPose(Transform part, Vector3 localPosition)
        {
            part.localPosition = localPosition;
            part.localRotation = Quaternion.identity;
            part.localScale = Vector3.one;
        }
    }
}
