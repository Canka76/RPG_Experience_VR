using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.World
{
    /// <summary>
    /// The forest's scattered rocks, stumps and trees were placed as decoration without colliders, so the player walked
    /// through them. When a scene loads, every such prop under the art roots ("Environment", "Story_Forest") gets a simple
    /// collider: a box around a rock or stump, a slim capsule around a tree trunk. Small stones, bushes, ferns and flowers
    /// stay walk-through. Primitive colliders are used because the meshes are not readable for runtime mesh colliders; they are
    /// sized from each prop's world bounds, as static batching replaces the mesh with the scene's combined one.
    /// </summary>
    public static class SolidScenery
    {
        static readonly string[] k_Roots = { "Environment", "Story_Forest" };
        static readonly string[] k_Rocks = { "rock", "boulder", "stone", "stump", "log", "trunk", "barrel", "crate", "firepit", "fire_pit" };
        static readonly string[] k_Trees = { "tree", "pine" };
        static readonly string[] k_SoftWords = { "bush", "flower", "fern", "grass", "branch", "leaf", "leaves", "mushroom", "small", "pebble", "decal" };
        const float k_MinHeight = 0.4f;
        // Backdrop cliffs behind the arena walls: a box around one is far bigger than the rock, reached into the arena
        // and swallowed the spawn point, so the player was pushed out on top of it and fell. They stay as they were.
        const float k_MaxFootprint = 3.5f;
        // No prop collider may come this close to where the player arrives.
        const float k_SpawnClearance = 1.2f;

        const string k_HolderName = "Scenery Colliders (runtime)";

        static readonly HashSet<Collider> s_Added = new HashSet<Collider>();
        static readonly List<Vector3> s_Spawns = new List<Vector3>();

        /// <summary>True for a collider this class put on a prop (not a real floor: the fall guard ignores it).</summary>
        public static bool IsProp(Collider collider) => collider != null && s_Added.Contains(collider);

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
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == k_HolderName)
                    return;   // already done for this scene
            var added = 0;
            s_Added.RemoveWhere(c => c == null);
            s_Spawns.Clear();
            foreach (var spawn in Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
                s_Spawns.Add(spawn.transform.position);
            foreach (var origin in Object.FindObjectsByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsSortMode.None))
                s_Spawns.Add(origin.transform.position);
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
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null || !renderer.enabled)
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
            var world = renderer.bounds;
            if (world.size.y < k_MinHeight || Mathf.Max(world.size.x, world.size.z) > k_MaxFootprint)
                return false;
            foreach (var spawn in s_Spawns)
            {
                var near = world;
                near.Expand(new Vector3(k_SpawnClearance * 2f, 4f, k_SpawnClearance * 2f));
                if (near.Contains(spawn))
                    return false;
            }
            bool rock = ContainsAny(name, k_Rocks);
            bool tree = !rock && ContainsAny(name, k_Trees);
            if (!rock && !tree)
                return false;
            if (!rock && ContainsAny(name, k_SoftWords))
                return false;
            if (rock && ContainsAny(name, k_SoftWords) && !name.Contains("moss"))
                return false;

            // The props are static-batched: at runtime their mesh is the scene's combined mesh, whose bounds cover the
            // whole level (a box from it swallowed the arena). The renderer's world bounds are the prop's own, so the
            // collider is built from those, on its own object (an axis-aligned box needs no parent rotation or scale).
            var holder = new GameObject(renderer.name + " Collider");
            SceneManager.MoveGameObjectToScene(holder, renderer.gameObject.scene);
            holder.transform.SetParent(Holder(renderer.gameObject.scene), true);
            holder.transform.position = world.center;
            if (rock)
            {
                var box = holder.AddComponent<BoxCollider>();
                // A world box is a bit bigger than a turned rock: stay well inside so it never feels bigger than it looks.
                box.size = new Vector3(world.size.x * 0.75f, world.size.y * 0.9f, world.size.z * 0.75f);
                s_Added.Add(box);
            }
            else
            {
                var capsule = holder.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                // A trunk is a fraction of the crown's width: 12 %, between 15 and 40 cm.
                capsule.radius = Mathf.Clamp(Mathf.Min(world.extents.x, world.extents.z) * 0.12f, 0.15f, 0.4f);
                capsule.height = world.size.y;
                s_Added.Add(capsule);
            }
            return true;
        }

        static Transform Holder(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == k_HolderName)
                    return root.transform;
            var holder = new GameObject(k_HolderName);
            SceneManager.MoveGameObjectToScene(holder, scene);
            return holder.transform;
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
