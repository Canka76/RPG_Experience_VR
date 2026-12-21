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
    public static class QuestStaffModel
    {
        const string k_Menu = "LightSouls/Art/Use Ruby Staff Model For Quest Staff";
        const string k_Folder = "Assets/_Project/Art/RubyStaff";
        const string k_ModelPath = k_Folder + "/RubyStaff.fbx";
        const string k_MetalPath = k_Folder + "/M_RubyStaff_Metal.mat";
        const string k_GemPath = k_Folder + "/M_RubyStaff_Gem.mat";
        const string k_PrefabPath = "Assets/LightSouls/Prefabs/Gear/QuestStaff.prefab";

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

                // Spells leave from the middle of the crystal (the last sub-mesh), or near the top without one.
                var tip = root.transform.Find("Staff Tip");
                if (tip != null)
                {
                    var crystal = mesh.subMeshCount > 1 ? mesh.GetSubMesh(mesh.subMeshCount - 1).bounds.center : new Vector3(0f, 0f, 0f);
                    tip.localPosition = mesh.subMeshCount > 1 ? rotation * crystal : new Vector3(0f, 0f, max - 0.08f);
                }

                if (root.TryGetComponent<BoxCollider>(out var box))
                {
                    box.center = new Vector3(0f, 0f, (min + max) * 0.5f);
                    box.size = new Vector3(0.075f, 0.075f, max - min);
                }

                PrefabUtility.SaveAsPrefabAsset(root, k_PrefabPath);
                Debug.Log($"[Art] Quest staff now uses the ruby staff model ({max - min:0.00} m, from {min:0.00} to {max:0.00} along +Z).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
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
