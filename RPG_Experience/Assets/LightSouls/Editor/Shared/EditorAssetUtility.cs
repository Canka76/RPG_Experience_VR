using System.IO;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Shared editor asset and placeholder-prefab helpers used by potion, quest and world builders:
    /// recursive folder creation, get-or-create Lit materials, primitive parts and saving prefabs.
    /// </summary>
    public static class EditorAssetUtility
    {
        public const string MaterialFolder = "Assets/LightSouls/Data/Materials";

        const string k_LitShaderName = "Universal Render Pipeline/Lit";
        const string k_FallbackShaderName = "Standard";

        /// <summary>Creates every missing folder of an "Assets/..." path (e.g. "Assets/LightSouls/Prefabs/Potions").</summary>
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

        /// <summary>Loads <c>MaterialFolder/assetName.mat</c>, or creates it as a URP Lit material with <paramref name="color"/>. Existing materials are not changed.</summary>
        public static Material GetOrCreateMaterial(string assetName, Color color) =>
            GetOrCreateLitMaterial($"{MaterialFolder}/{assetName}.mat", color);

        /// <summary>Loads the material at <paramref name="assetPath"/>, or creates it as a URP Lit material with <paramref name="color"/>. Existing materials are not changed.</summary>
        public static Material GetOrCreateLitMaterial(string assetPath, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material != null)
                return material;

            var shader = Shader.Find(k_LitShaderName);
            if (shader == null)
                shader = Shader.Find(k_FallbackShaderName);

            EnsureFolder(Path.GetDirectoryName(assetPath)?.Replace('\\', '/'));
            material = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        /// <summary>Creates a primitive child. Its collider is removed unless <paramref name="keepCollider"/> is true.</summary>
        public static GameObject CreatePart(string name, PrimitiveType type, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material, bool keepCollider, Quaternion? localRotation = null)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = localRotation ?? Quaternion.identity;
            part.transform.localScale = localScale;

            if (!keepCollider)
                Object.DestroyImmediate(part.GetComponent<Collider>());

            if (material != null)
                part.GetComponent<Renderer>().sharedMaterial = material;

            return part;
        }

        /// <summary>Creates an empty child transform.</summary>
        public static Transform CreateEmpty(string name, Transform parent, Vector3 localPosition)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = localPosition;
            return child;
        }

        /// <summary>
        /// Saves <paramref name="root"/> as a prefab at <paramref name="prefabPath"/> (overwriting a previous one, which keeps
        /// its GUID so scene instances update), destroys the temporary scene object and selects the asset.
        /// </summary>
        public static GameObject SaveAsPrefab(GameObject root, string prefabPath)
        {
            EnsureFolder(prefabPath.Substring(0, prefabPath.LastIndexOf('/')));

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out var success);
            Object.DestroyImmediate(root);

            if (!success)
            {
                Debug.LogError($"[LightSouls] Could not save prefab at '{prefabPath}'.");
                return null;
            }

            AssetDatabase.SaveAssets();
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            return prefab;
        }
    }
}
