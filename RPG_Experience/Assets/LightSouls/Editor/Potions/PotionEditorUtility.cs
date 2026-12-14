using System.IO;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K5.4 – Shared layout conventions and helpers for the potion editor tools
    /// (<see cref="PotionAssetBuilder"/>, <see cref="PotionModelSwapper"/>):
    /// logic on the prefab root, the model under a child named "Visual", the bottle opening at "Spout".
    /// </summary>
    internal static class PotionEditorUtility
    {
        public const string DataFolder = "Assets/LightSouls/Data/Potions";
        public const string PrefabFolder = "Assets/LightSouls/Prefabs/Potions";
        public const string VisualName = "Visual";
        public const string SpoutName = "Spout";
        public const string LiquidKeyword = "liquid";

        const int k_BoxCorners = 8;
        const int k_CapsuleAxisY = 1;

        /// <summary>Creates the folder and any missing parents (e.g. "Assets/LightSouls/Prefabs/Potions").</summary>
        public static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return;

            var parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent))
                return;

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folderPath));
        }

        /// <summary>Assigns a private serialized object reference (e.g. "m_Spout") without Undo (asset editing).</summary>
        public static void SetReference(Object target, string propertyName, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[Potions] '{target.GetType().Name}' has no serialized field '{propertyName}'.", target);
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Sizes the root's CapsuleCollider (Y axis) around all renderers under <paramref name="visual"/>
        /// and moves the "Spout" child to the top centre of the model. Returns false if the visual has no renderers.
        /// </summary>
        public static bool FitToVisual(Transform root, Transform visual)
        {
            if (!TryGetBoundsInRootSpace(root, visual, out var bounds))
                return false;

            if (root.TryGetComponent<CapsuleCollider>(out var capsule))
            {
                capsule.direction = k_CapsuleAxisY;
                capsule.center = bounds.center;
                capsule.height = bounds.size.y;
                capsule.radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
            }

            var spout = root.Find(SpoutName);
            if (spout != null)
                spout.localPosition = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);

            return true;
        }

        static bool TryGetBoundsInRootSpace(Transform root, Transform visual, out Bounds bounds)
        {
            bounds = default;
            var found = false;

            foreach (var visualRenderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                var local = visualRenderer.localBounds;
                for (var i = 0; i < k_BoxCorners; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, CornerSign(i));
                    var point = root.InverseTransformPoint(visualRenderer.transform.TransformPoint(corner));

                    if (found)
                    {
                        bounds.Encapsulate(point);
                    }
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        found = true;
                    }
                }
            }

            return found;
        }

        static Vector3 CornerSign(int index) => new Vector3(
            (index & 1) == 0 ? -1f : 1f,
            (index & 2) == 0 ? -1f : 1f,
            (index & 4) == 0 ? -1f : 1f);
    }
}
