using System.Linq;
using LightSouls.Potions;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K5.4 – Menu "LightSouls/Potions/Use Chemistry Set Bottle": replaces the "Visual" of every potion prefab in the potion
    /// prefab folder with the chemistry-set reagent bottle (<see cref="ChemistrySetBottleFactory"/>). Each prefab keeps its
    /// own liquid material; the liquid renderer, predicted visuals, collider and spout are re-bound. Run it again after
    /// regenerating the chemistry set materials.
    /// </summary>
    public static class ChemistrySetBottleMenu
    {
        const string k_MenuPath = "LightSouls/Potions/Use Chemistry Set Bottle";
        const string k_DialogTitle = "Use Chemistry Set Bottle";
        const string k_PrefabFilter = "t:Prefab";

        [MenuItem(k_MenuPath)]
        static void UseChemistrySetBottle()
        {
            if (!ChemistrySetBottleFactory.IsAvailable)
            {
                EditorUtility.DisplayDialog(k_DialogTitle, $"'{ThirdPartyArt.ChemistrySetModelPath}' (or its bottle nodes) was not found.", "OK");
                return;
            }

            var potionPaths = AssetDatabase.FindAssets(k_PrefabFilter, new[] { PotionEditorUtility.PrefabFolder })
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<PotionBottle>() != null)
                .ToList();

            if (potionPaths.Count == 0)
            {
                EditorUtility.DisplayDialog(k_DialogTitle,
                    $"No potion prefabs found in {PotionEditorUtility.PrefabFolder}. Run 'LightSouls/Potions/Create Potion Assets' instead.", "OK");
                return;
            }

            foreach (var path in potionPaths)
                ReplaceVisual(path);

            AssetDatabase.SaveAssets();
        }

        static void ReplaceVisual(string prefabPath)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var liquidMaterial = GetCurrentLiquidMaterial(root);
                if (liquidMaterial != null)
                {
                    var liquidColor = root.TryGetComponent<PotionBottle>(out var bottle) && bottle.Definition != null
                        ? bottle.Definition.LiquidColor
                        : liquidMaterial.color;
                    PotionEditorUtility.ConfigureLiquidMaterial(liquidMaterial, liquidColor);
                }

                var siblingIndex = PotionEditorUtility.RemoveVisual(root.transform);

                var visual = ChemistrySetBottleFactory.CreateVisual(root.transform, liquidMaterial, out var liquid);
                visual.SetSiblingIndex(siblingIndex);
                PotionEditorUtility.BindVisual(root.transform, visual, liquid);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[Potions] {prefabPath}: Visual replaced with the chemistry set bottle (liquid material '{(liquidMaterial != null ? liquidMaterial.name : "none")}').");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// The material on the renderer PotionLiquidTint currently tints, or else "&lt;Prefab&gt;Liquid.mat" in the potion
        /// data folder (the name <see cref="PotionAssetBuilder"/> uses; white, the tint colours it at runtime).
        /// </summary>
        static Material GetCurrentLiquidMaterial(GameObject root)
        {
            if (root.TryGetComponent<PotionLiquidTint>(out var tint))
            {
                var liquidRenderer = new SerializedObject(tint).FindProperty("m_LiquidRenderer").objectReferenceValue as Renderer;
                if (liquidRenderer != null && liquidRenderer.sharedMaterial != null)
                    return liquidRenderer.sharedMaterial;
            }

            return EditorAssetUtility.GetOrCreateLitMaterial($"{PotionEditorUtility.DataFolder}/{root.name}Liquid.mat", Color.white);
        }
    }
}
