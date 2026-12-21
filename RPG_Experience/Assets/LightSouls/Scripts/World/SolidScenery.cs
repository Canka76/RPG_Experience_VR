using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.World
{
    /// <summary>
    /// The forest's scattered rocks, stumps and trees were placed as decoration without colliders, so the player walked
    /// through them. When a scene loads, every such prop under the art roots ("Environment", "Story_Forest") gets a simple
    /// collider: a box around a rock or stump, a slim capsule around a tree trunk. Small stones, bushes, ferns and flowers
    /// stay walk-through. Primitive colliders are used because the meshes are not readable for runtime mesh colliders.
    /// </summary>
    public static class SolidScenery
    {
        static readonly string[] k_Roots = { "Environment", "Story_Forest" };
        static readonly string[] k_Rocks = { "rock", "boulder", "stone", "stump", "log", "trunk", "barrel", "crate", "firepit", "fire_pit" };
        static readonly string[] k_Trees = { "tree", "pine" };
        static readonly string[] k_SoftWords = { "bush", "flower", "fern", "grass", "branch", "leaf", "leaves", "mushroom", "small", "pebble", "decal" };
        const float k_MinHeight = 0.4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (var i = 0; i < SceneManager.sceneCount; i++)
                Apply(SceneManager.GetSceneAt(i));
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);

        static void Apply(Scene scene)
        {
            if (!scene.isLoaded)
                return;
            var added = 0;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(k_Roots, go.name) < 0)
                    continue;
                var done = new HashSet<Transform>();
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
                    if (TryAddCollider(renderer, go.transform, done))
                        added++;
            }
            if (added > 0)
                Debug.Log($"[SolidScenery] {scene.name}: added colliders to {added} rocks, stumps and trees.");
        }

        static bool TryAddCollider(MeshRenderer renderer, Transform root, HashSet<Transform> done)
        {
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
                return false;

            // Only the most detailed level of a LOD group, once per prop.
            var lod = renderer.GetComponentInParent<LODGroup>();
            if (lod != null)
            {
                var lods = lod.GetLODs();
                if (lods.Length > 0 && System.Array.IndexOf(lods[0].renderers, renderer) < 0)
                    return false;
            }
            var owner = lod != null ? lod.transform : renderer.transform;
            if (!done.Add(owner) || renderer.GetComponent<Collider>() != null || (lod != null && lod.GetComponent<Collider>() != null))
                return false;

            var name = NameChain(renderer.transform, root);
            if (renderer.bounds.size.y < k_MinHeight)
                return false;
            bool rock = ContainsAny(name, k_Rocks);
            bool tree = !rock && ContainsAny(name, k_Trees);
            if (!rock && !tree)
                return false;
            if (!rock && ContainsAny(name, k_SoftWords))
                return false;
            if (rock && ContainsAny(name, k_SoftWords) && !name.Contains("moss"))
                return false;

            var bounds = filter.sharedMesh.bounds;   // local to the renderer
            if (rock)
            {
                var box = renderer.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size * 0.9f;   // a little inside the silhouette, so it never feels bigger than it looks
            }
            else
            {
                var scale = renderer.transform.lossyScale;
                float flatScale = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
                var capsule = renderer.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                // A trunk is a fraction of the crown's width: 12 %, between 15 and 40 cm.
                float radiusWorld = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z) * flatScale * 0.12f, 0.15f, 0.4f);
                capsule.radius = radiusWorld / flatScale;
                capsule.height = bounds.size.y;
                capsule.center = new Vector3(0f, bounds.center.y, 0f);
            }
            return true;
        }

        static string NameChain(Transform t, Transform root)
        {
            var name = "";
            for (var p = t; p != null && p != root; p = p.parent)
                name += p.name.ToLowerInvariant() + "/";
            return name;
        }

        static bool ContainsAny(string text, string[] words)
        {
            foreach (var word in words)
                if (text.Contains(word))
                    return true;
            return false;
        }
    }
}
