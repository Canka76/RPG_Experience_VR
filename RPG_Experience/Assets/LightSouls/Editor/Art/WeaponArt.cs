using System.IO;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Where the weapon art lives (Assets/ThirdParty/Weapons, see its LICENSE.md: all CC0) and how its URP materials and
    /// generated staff meshes are made. Every getter updates existing assets in place, so prefabs keep their references
    /// when <see cref="WeaponModelSwapper"/> runs again.
    /// </summary>
    public static class WeaponArt
    {
        const string k_Root = "Assets/ThirdParty/Weapons";
        const string k_TexturesFolder = "textures";
        const string k_TextureFilter = "t:Texture2D";

        public const string SwordFolder = k_Root + "/AntiqueEstoc";
        public const string StaffFolder = k_Root + "/WizardStaff";

        /// <summary>Poly Haven "Antique Estoc" (CC0), 2K FBX: blade along +Y, grip around the model origin.</summary>
        public const string SwordModelPath = SwordFolder + "/antique_estoc_2k.fbx";

        public const string StaffMeshPath = StaffFolder + "/WizardStaff_Shaft.asset";
        public const string CrystalMeshPath = StaffFolder + "/WizardStaff_Crystal.asset";
        public const string CrystalMaterialPath = StaffFolder + "/WizardStaff_Crystal_URP.mat";

        /// <summary>Existing Poly Haven sets (CC0) reused for the staff's grip wrap and iron fittings.</summary>
        public const string LeatherMaterialPath = "Assets/ThirdParty/PolyHaven/BrownLeather/brown_leather_URP.mat";
        public const string IronMaterialPath = "Assets/ThirdParty/PolyHaven/MetalPlate/metal_plate_URP.mat";

        const string k_SwordTextureSet = "antique_estoc";
        const string k_StaffWoodTextureSet = "japanese_sycamore";

        // The sycamore scan is bleached pale grey; aged, hand-polished staff wood is darker and warmer.
        static readonly Color s_StaffWoodTint = new Color(0.6f, 0.5f, 0.4f);

        // A pale, warm quartz: the master's light, against the Shadow Heart's purple.
        static readonly Color s_CrystalColor = new Color(1f, 0.86f, 0.6f);

        /// <summary>URP/Lit material of the sword (base colour, normal, metallic + roughness from Poly Haven's maps).</summary>
        public static Material BuildSwordMaterial() => BuildTextureSetMaterial(SwordFolder, k_SwordTextureSet);

        /// <summary>URP/Lit material of the staff wood (Poly Haven "Japanese Sycamore": dry, peeled wood, tinted darker).</summary>
        public static Material BuildStaffWoodMaterial()
        {
            var material = BuildTextureSetMaterial(StaffFolder, k_StaffWoodTextureSet);
            if (material != null)
            {
                material.SetColor("_BaseColor", s_StaffWoodTint);
                EditorUtility.SetDirty(material);
            }

            return material;
        }

        /// <summary>Translucent, softly glowing quartz for the staff's focus.</summary>
        public static Material GetOrCreateCrystalMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(CrystalMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, CrystalMaterialPath);
            }

            PotionEditorUtility.ConfigureLiquidMaterial(material, s_CrystalColor);
            return material;
        }

        /// <summary>The generated staff mesh (wood, leather, iron submeshes), rebuilt in place.</summary>
        public static Mesh BuildStaffMesh() => BuildMeshAsset(StaffMeshPath, StaffMeshBuilder.BuildStaff);

        /// <summary>The generated crystal mesh, rebuilt in place.</summary>
        public static Mesh BuildCrystalMesh() => BuildMeshAsset(CrystalMeshPath, StaffMeshBuilder.BuildCrystal);

        public static Material LoadMaterial(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        static Mesh BuildMeshAsset(string path, System.Action<Mesh> build)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var created = mesh == null;
            if (created)
                mesh = new Mesh();

            build(mesh);
            if (created)
                AssetDatabase.CreateAsset(mesh, path);
            else
                EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>Collects "&lt;folder&gt;/textures/&lt;set&gt;_*" and builds the set's URP material via <see cref="PbrMaterialBuilder"/>.</summary>
        static Material BuildTextureSetMaterial(string folder, string setName)
        {
            var set = new PbrTextureSet(setName, folder);
            foreach (var guid in AssetDatabase.FindAssets(k_TextureFilter, new[] { $"{folder}/{k_TexturesFolder}" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (PbrTextureName.TryParse(Path.GetFileNameWithoutExtension(path), out var name, out var slot) && name == setName)
                    set.Add(slot, path);
            }

            if (!PbrMaterialBuilder.Build(set))
                return null;

            return LoadMaterial(PbrMaterialPaths.MaterialPath(folder, setName, transparent: false));
        }
    }
}
