using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu "LightSouls/Art/Use Ruby Staff Model For Quest Staff": puts the ruby staff model (red crystal head, metal crown
    /// and grip ring) on the quest staff in place of the placeholder cylinder and sphere. The model's long axis is measured
    /// and turned onto the prefab's +Z with the crystal up, the grip stays at the origin, and the spell tip moves into the
    /// crystal. Everything that uses QuestStaff (the Hub rack, the inventory, the gear catalog) picks it up. Safe to run again.
    /// </summary>
    /// <remarks>
    /// Physics fit: the root box is the shaft (butt to the crystal), a solid "Head" box covers the crystal, so the staff
    /// lies on its butt and head like a real one instead of floating on one thick box. The grab interactable collects
    /// every child collider, so the head is grabbable too. The balance point sits at the metal crown ring.
    /// </remarks>
    public static class QuestStaffModel
    {
        const string k_Menu = "LightSouls/Art/Use Ruby Staff Model For Quest Staff";
        const string k_Folder = "Assets/_Project/Art/RubyStaff";
        const string k_ModelPath = k_Folder + "/RubyStaff.fbx";
        const string k_MetalPath = k_Folder + "/M_RubyStaff_Metal.mat";
        const string k_GemPath = k_Folder + "/M_RubyStaff_Gem.mat";
        const string k_PrefabPath = "Assets/LightSouls/Prefabs/Gear/QuestStaff.prefab";
        const string k_HeadName = "Head";

        // The shaft's radius at the butt (measured 0.024 … 0.026 m); the shaft box stops where the crystal starts.
        const float k_ShaftRadius = 0.025f;
        // Balance point along +Z: the crown ring (0.17 … 0.28 m up) with the heavy crystal above it.
        const float k_BalanceZ = 0.2f;

        [MenuItem(k_Menu)]
        public static void Apply()
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath(k_ModelPath).OfType<Mesh>().FirstOrDefault();
            var metal = AssetDatabase.LoadAssetAtPath<Material>(k_MetalPath);
            var gem = AssetDatabase.LoadAssetAtPath<Material>(k_GemPath);
            if (mesh == null || metal == null || gem == null)
            {
                Debug.LogError($"[Art] Ruby staff assets missing in {k_Folder} (mesh, metal or gem material).");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(k_PrefabPath);
            try
            {
                var shaft = root.transform.Find("Ash Shaft") ?? root.transform.Find("Staff Model");
                if (shaft == null)
                {
                    Debug.LogError("[Art] QuestStaff has no 'Ash Shaft' child to carry the model.");
                    return;
                }

                // The long axis of the mesh, pointing toward the crystal (the end farther from the grip at the origin).
                var b = mesh.bounds;
                var axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : b.size.y >= b.size.z ? 1 : 2;
                var along = Vector3.zero;
                along[axis] = b.center[axis] >= 0f ? 1f : -1f;
                var rotation = Quaternion.FromToRotation(along, Vector3.forward);

                shaft.name = "Staff Model";
                shaft.localPosition = Vector3.zero;
                shaft.localRotation = rotation;
                shaft.localScale = Vector3.one;
                shaft.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = shaft.GetComponent<MeshRenderer>();
                var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (var i = 0; i < materials.Length; i++)
                    materials[i] = i == materials.Length - 1 && materials.Length > 1 ? gem : metal;
                renderer.sharedMaterials = materials;
                renderer.enabled = true;

                var focus = root.transform.Find("Focus");
                if (focus != null)
                    Object.DestroyImmediate(focus.gameObject);

                // Length along +Z after the turn.
                float min = float.MaxValue, max = float.MinValue;
                foreach (var corner in Corners(b))
                {
                    var z = (rotation * corner).z;
                    min = Mathf.Min(min, z);
                    max = Mathf.Max(max, z);
                }

                // Spells leave just past the crystal's point, straight along the staff (+Z): the staff aims like a wand.
                // (The tip used to sit in the crystal's middle, turned 40° like the grip, so shots left at an odd angle.)
                var tip = root.transform.Find("Staff Tip");
                if (tip != null)
                {
                    tip.localPosition = new Vector3(0f, 0f, max + 0.02f);
                    tip.localRotation = Quaternion.identity;
                }

                // Crystal bounds after the turn (the last sub-mesh), or the top 0.2 m without one.
                var head = mesh.subMeshCount > 1 ? TurnedBounds(rotation, mesh.GetSubMesh(mesh.subMeshCount - 1).bounds)
                    : new Bounds(new Vector3(0f, 0f, max - 0.1f), new Vector3(0.1f, 0.1f, 0.2f));
                float headBottom = head.min.z;
                if (root.TryGetComponent<BoxCollider>(out var box))
                {
                    box.center = new Vector3(0f, 0f, (min + headBottom) * 0.5f);
                    box.size = new Vector3(2f * k_ShaftRadius, 2f * k_ShaftRadius, headBottom - min);
                }
                FitHead(root.transform, head, max);
                if (root.TryGetComponent<Rigidbody>(out var body))
                {
                    body.automaticCenterOfMass = false;
                    body.centerOfMass = new Vector3(0f, 0f, k_BalanceZ);
                }

                PrefabUtility.SaveAsPrefabAsset(root, k_PrefabPath);
                Debug.Log($"[Art] Quest staff now uses the ruby staff model ({max - min:0.00} m, from {min:0.00} to {max:0.00} along +Z).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>A solid box around the crystal, from its bottom to the staff's top.</summary>
        static void FitHead(Transform root, Bounds crystal, float top)
        {
            var old = root.Find(k_HeadName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(k_HeadName);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(crystal.center.x, crystal.center.y, (crystal.min.z + top) * 0.5f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(crystal.size.x, crystal.size.y, top - crystal.min.z);
        }

        /// <summary>Axis-aligned bounds of <paramref name="b"/> turned by <paramref name="rotation"/>.</summary>
        static Bounds TurnedBounds(Quaternion rotation, Bounds b)
        {
            var corners = Corners(b);
            var turned = new Bounds(rotation * corners[0], Vector3.zero);
            foreach (var corner in corners)
                turned.Encapsulate(rotation * corner);
            return turned;
        }

        static Vector3[] Corners(Bounds b)
        {
            var c = new Vector3[8];
            for (var i = 0; i < 8; i++)
                c[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            return c;
        }
    }
}
