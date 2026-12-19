using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Minions – Bakes a <see cref="NavMeshSurface"/> from code and stores the result as an asset next to
    /// its scene ("Scene/NavMesh-Surface.asset"), like the inspector's Bake button. A bare
    /// <see cref="NavMeshSurface.BuildNavMesh"/> keeps the data in memory only, so it is lost on reload.
    /// </summary>
    public static class NavMeshBaking
    {
        const string k_SceneExtension = ".unity";

        /// <summary>Bakes <paramref name="surface"/>; the scene must already be saved. Save the scene again afterwards.</summary>
        public static void BakeAndSave(NavMeshSurface surface)
        {
            surface.BuildNavMesh();

            var scene = surface.gameObject.scene;
            if (string.IsNullOrEmpty(scene.path))
            {
                Debug.LogWarning("[Minions] NavMesh baked in memory only: save the scene, then bake again (NavMeshSurface > Bake).");
                return;
            }

            var folder = scene.path.Substring(0, scene.path.Length - k_SceneExtension.Length);
            EditorAssetUtility.EnsureFolder(folder);
            var path = $"{folder}/NavMesh-{surface.name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);

            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}
