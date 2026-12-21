using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Gives QuestStaff.prefab its real-scale staff (<see cref="StaffMeshBuilder"/>: CC0 Poly Haven wood, leather and
    /// iron textures, quartz focus). The root and all its components stay; the root BoxCollider is refitted to the shaft
    /// and a "Head" box covers the branches and crystal, so the staff lies on its head and butt like a real one.
    /// "Ash Shaft" and "Focus" keep their names and renderers and get the new meshes and materials; "Staff Tip"
    /// (spell spawn and rune sample point) moves just above the crown; "Grip" (the attach point) stays at the origin.
    /// </summary>
    public static class StaffModelSwap
    {
        public const string PrefabPath = "Assets/LightSouls/Prefabs/Gear/QuestStaff.prefab";

        const string k_ShaftName = "Ash Shaft";
        const string k_FocusName = "Focus";
        const string k_TipName = "Staff Tip";
        const string k_GripName = "Grip";
        const string k_HeadName = "Head";

        // Colliders: a thin shaft box (the leather wrap's radius) and a head box from the knob up.
        const float k_ShaftColliderRadius = 0.021f;
        const float k_HeadColliderBottomZ = 0.84f;

        /// <summary>Builds meshes and materials and swaps them in. False (and logged) when something is missing.</summary>
        public static bool Apply()
        {
            var wood = WeaponArt.BuildStaffWoodMaterial();
            if (wood == null)
            {
                Debug.LogError("[Weapons] Staff wood textures missing in " + WeaponArt.StaffFolder);
                return false;
            }

            var leather = WeaponArt.LoadMaterial(WeaponArt.LeatherMaterialPath);
            var iron = WeaponArt.LoadMaterial(WeaponArt.IronMaterialPath);
            if (leather == null || iron == null)
                Debug.LogWarning("[Weapons] Leather or iron material missing (run 'Create URP Materials From PBR Folder' on " +
                                 "Assets/ThirdParty): the staff uses its wood there instead.");

            var parts = new Parts
            {
                StaffMesh = WeaponArt.BuildStaffMesh(),
                CrystalMesh = WeaponArt.BuildCrystalMesh(),
                Materials = new[] { wood, leather != null ? leather : wood, iron != null ? iron : wood },
                CrystalMaterial = WeaponArt.GetOrCreateCrystalMaterial()
            };
            return WeaponPrefabEditing.Edit(PrefabPath, root => Swap(root.transform, parts));
        }

        sealed class Parts
        {
            public Mesh StaffMesh;
            public Mesh CrystalMesh;
            public Material[] Materials;
            public Material CrystalMaterial;
        }

        static bool Swap(Transform root, Parts parts)
        {
            var shaft = WeaponPrefabEditing.FindChild(root, k_ShaftName);
            var focus = WeaponPrefabEditing.FindChild(root, k_FocusName);
            var tip = WeaponPrefabEditing.FindChild(root, k_TipName);
            var grip = WeaponPrefabEditing.FindChild(root, k_GripName);
            if (shaft == null || focus == null || tip == null || grip == null)
                return false;

            if (grip.localPosition != Vector3.zero)
                Debug.LogWarning("[Weapons] QuestStaff 'Grip' is not at the origin: the staff mesh is built around the origin.", grip);

            WeaponPrefabEditing.SetLocalPose(shaft, Vector3.zero);
            SetMesh(shaft, parts.StaffMesh, parts.Materials, ShadowCastingMode.On);

            WeaponPrefabEditing.SetLocalPose(focus, StaffMeshBuilder.AxisPoint(StaffMeshBuilder.FocusZ));
            SetMesh(focus, parts.CrystalMesh, new[] { parts.CrystalMaterial }, ShadowCastingMode.Off);

            // Spells fly along the tip's +Z, as before.
            WeaponPrefabEditing.SetLocalPose(tip, StaffMeshBuilder.AxisPoint(StaffMeshBuilder.TipZ));

            if (root.TryGetComponent<BoxCollider>(out var box))
            {
                var width = k_ShaftColliderRadius * 2f;
                box.center = new Vector3(0f, 0f, (StaffMeshBuilder.BottomZ + k_HeadColliderBottomZ) * 0.5f);
                box.size = new Vector3(width, width, k_HeadColliderBottomZ - StaffMeshBuilder.BottomZ);
            }

            // The grab interactable collects every child collider, so the head is grabbable too.
            var head = WeaponPrefabEditing.RecreateChild(root, k_HeadName);
            WeaponPrefabEditing.SetLocalPose(head, StaffMeshBuilder.AxisPoint((k_HeadColliderBottomZ + StaffMeshBuilder.TopZ) * 0.5f));
            var headBox = head.gameObject.AddComponent<BoxCollider>();
            var headWidth = StaffMeshBuilder.HeadRadius * 2f;
            headBox.size = new Vector3(headWidth, headWidth, StaffMeshBuilder.TopZ - k_HeadColliderBottomZ);

            return true;
        }

        static void SetMesh(Transform part, Mesh mesh, Material[] materials, ShadowCastingMode shadows)
        {
            if (!part.TryGetComponent<MeshFilter>(out var filter))
                filter = part.gameObject.AddComponent<MeshFilter>();
            if (!part.TryGetComponent<MeshRenderer>(out var renderer))
                renderer = part.gameObject.AddComponent<MeshRenderer>();

            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
        }
    }
}
