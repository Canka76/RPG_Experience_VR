using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Graphics overhaul – Undoable scene operations shared by the environment builders: a rebuildable root object,
    /// placing prefabs / model parts by position + yaw + scale, resting them on the ground by their render bounds, and
    /// static flags. Everything a builder creates lives under one root, so running a builder again replaces it cleanly
    /// without touching the gameplay objects of the scene.
    /// </summary>
    public static class EnvironmentPlacer
    {
        /// <summary>Static flags for scenery that is lit by lightmaps and may be batched.</summary>
        public const StaticEditorFlags SceneryFlags =
            StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        /// <summary>
        /// Static flags for wind-animated or small props: no lightmap (light probes instead) and no static batching,
        /// which would move the pivot the wind and flicker shaders rely on.
        /// </summary>
        public const StaticEditorFlags DynamicLookFlags = StaticEditorFlags.OccludeeStatic;

        /// <summary>Deletes the scene's previous root called <paramref name="name"/> (if any) and creates an empty one.</summary>
        public static Transform ResetRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == name)
                    Undo.DestroyObjectImmediate(root);

            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            Undo.RegisterCreatedObjectUndo(created, $"Build {name}");
            return created.transform;
        }

        /// <summary>Creates a child group under <paramref name="parent"/>.</summary>
        public static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>
        /// Instantiates <paramref name="source"/> (a prefab asset keeps its prefab link; a model part is copied) under
        /// <paramref name="parent"/> at world <paramref name="position"/>, yaw in degrees and uniform scale.
        /// </summary>
        public static GameObject Place(GameObject source, Transform parent, Vector3 position, float yawDegrees, float scale = 1f)
        {
            if (source == null)
                return null;

            GameObject instance;
            if (PrefabUtility.IsPartOfPrefabAsset(source) && PrefabUtility.GetPrefabAssetType(source) != PrefabAssetType.Model)
                instance = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            else
                instance = Object.Instantiate(source, parent);

            instance.name = source.name;
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            instance.transform.localScale = Vector3.one * scale;
            return instance;
        }

        /// <summary>Places a model and puts <paramref name="material"/> on every renderer slot (single-material imports).</summary>
        public static GameObject PlaceWithMaterial(GameObject model, Material material, Transform parent, Vector3 position,
            float yawDegrees, float scale = 1f)
        {
            var instance = Place(model, parent, position, yawDegrees, scale);
            if (instance == null || material == null)
                return instance;

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                    materials[i] = material;
                renderer.sharedMaterials = materials;
            }

            return instance;
        }

        /// <summary>World-space render bounds of <paramref name="instance"/> (all child renderers). False when it renders nothing.</summary>
        public static bool TryGetWorldBounds(GameObject instance, out Bounds bounds)
        {
            bounds = default;
            var found = false;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer)
                    continue;

                if (found)
                    bounds.Encapsulate(renderer.bounds);
                else
                {
                    bounds = renderer.bounds;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>
        /// Scales <paramref name="instance"/> uniformly so the largest side of its render bounds is
        /// <paramref name="targetSize"/> metres. Poly Haven scans come at real but very different sizes (a "rock" may be
        /// 0.5 m), so builders ask for the size they want instead of a scale factor.
        /// </summary>
        public static void ScaleToSize(GameObject instance, float targetSize)
        {
            if (instance == null || !TryGetWorldBounds(instance, out var bounds))
                return;

            var largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (largest > 1e-4f)
                instance.transform.localScale *= targetSize / largest;
        }

        /// <summary>
        /// Moves <paramref name="instance"/> vertically so the bottom of its render bounds sits <paramref name="sink"/>
        /// metres below <paramref name="groundY"/> (sinking rocks and stumps hides their flat undersides).
        /// </summary>
        public static void RestOnGround(GameObject instance, float groundY, float sink = 0f)
        {
            if (instance == null || !TryGetWorldBounds(instance, out var bounds))
                return;

            instance.transform.position += Vector3.up * (groundY - sink - bounds.min.y);
        }

        /// <summary>
        /// Moves <paramref name="instance"/> horizontally so its render bounds touch the plane through
        /// <paramref name="planePoint"/> with inward normal <paramref name="inwardNormal"/> (axis-aligned XZ normals),
        /// leaving <paramref name="gap"/> metres free. Used to stand furniture against a wall.
        /// </summary>
        public static void PushAgainst(GameObject instance, Vector3 planePoint, Vector3 inwardNormal, float gap = 0.02f)
        {
            if (instance == null || !TryGetWorldBounds(instance, out var bounds))
                return;

            // Support point of the bounds furthest towards the wall (against the inward normal).
            var extentAlongNormal = Mathf.Abs(bounds.extents.x * inwardNormal.x) + Mathf.Abs(bounds.extents.z * inwardNormal.z);
            var centerDistance = Vector3.Dot(bounds.center - planePoint, inwardNormal);
            var shift = gap + extentAlongNormal - centerDistance;
            instance.transform.position += inwardNormal * shift;
        }

        /// <summary>Sets <paramref name="flags"/> on the instance and all its children.</summary>
        public static void SetStaticRecursive(GameObject instance, StaticEditorFlags flags)
        {
            if (instance == null)
                return;

            foreach (var transform in instance.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(transform.gameObject, flags);
        }

        /// <summary>Removes every collider under <paramref name="instance"/> (decor the player and wolves never touch).</summary>
        public static void RemoveColliders(GameObject instance)
        {
            if (instance == null)
                return;

            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(collider);
        }

        /// <summary>Hides <paramref name="renderer"/> with Undo (its collider and components keep working).</summary>
        public static void HideRenderer(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled)
                return;

            Undo.RecordObject(renderer, "Hide renderer");
            renderer.enabled = false;
        }

        /// <summary>Puts <paramref name="material"/> on <paramref name="renderer"/> with Undo.</summary>
        public static void SetMaterial(Renderer renderer, Material material)
        {
            if (renderer == null || material == null)
                return;

            Undo.RecordObject(renderer, "Set material");
            renderer.sharedMaterial = material;
        }

        /// <summary>First object called <paramref name="name"/> in <paramref name="scene"/> (roots first, then children), or null.</summary>
        public static GameObject FindByName(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                    return root;

                foreach (var child in root.GetComponentsInChildren<Transform>(true))
                    if (child.name == name)
                        return child.gameObject;
            }

            return null;
        }

        /// <summary>Marks the scene dirty and saves it.</summary>
        public static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
