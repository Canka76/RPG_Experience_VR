using System;
using System.Collections.Generic;
using System.Linq;
using LightSouls.Potions;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K5.4 – Menu "LightSouls/Potions/Replace Visual With Selected Model": swaps the placeholder "Visual"
    /// child of potion prefabs for the bottle model (FBX) selected in the Project window. Select the model
    /// alone to update every potion prefab in the potion prefab folder, or together with specific potion prefabs.
    /// Re-points the liquid renderer, refits the root collider and moves the spout to the top of the model.
    /// </summary>
    public static class PotionModelSwapper
    {
        const string k_MenuPath = "LightSouls/Potions/Replace Visual With Selected Model";
        const string k_DialogTitle = "Replace Potion Visual";

        [MenuItem(k_MenuPath)]
        public static void ReplaceVisualWithSelectedModel()
        {
            var selected = Selection.GetFiltered(typeof(GameObject), SelectionMode.Assets).OfType<GameObject>().ToList();
            var model = selected.FirstOrDefault(IsModel);
            if (model == null)
            {
                EditorUtility.DisplayDialog(k_DialogTitle,
                    "Select the bottle model (FBX) in the Project window – optionally together with the potion prefab(s) to change.", "OK");
                return;
            }

            var potionPaths = selected.Where(IsPotionPrefab).Select(asset => AssetDatabase.GetAssetPath(asset)).ToList();
            if (potionPaths.Count == 0 && !TryConfirmAllPotionPrefabs(model, out potionPaths))
                return;

            foreach (var path in potionPaths)
                ReplaceVisual(path, model);

            AssetDatabase.SaveAssets();
        }

        static bool TryConfirmAllPotionPrefabs(GameObject model, out List<string> potionPaths)
        {
            potionPaths = AssetDatabase.FindAssets("t:Prefab", new[] { PotionEditorUtility.PrefabFolder })
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Where(path => IsPotionPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)))
                .ToList();

            if (potionPaths.Count == 0)
            {
                EditorUtility.DisplayDialog(k_DialogTitle,
                    $"No potion prefabs found in {PotionEditorUtility.PrefabFolder}. Run 'LightSouls/Potions/Create Potion Assets' first.", "OK");
                return false;
            }

            return EditorUtility.DisplayDialog(k_DialogTitle,
                $"No potion prefab selected. Use '{model.name}' for all {potionPaths.Count} potion prefabs in {PotionEditorUtility.PrefabFolder}?",
                "Replace all", "Cancel");
        }

        static bool IsModel(GameObject asset) => PrefabUtility.GetPrefabAssetType(asset) == PrefabAssetType.Model;

        static bool IsPotionPrefab(GameObject asset) =>
            asset != null && !IsModel(asset) && asset.GetComponent<PotionBottle>() != null;

        static void ReplaceVisual(string prefabPath, GameObject model)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var visual = InstantiateVisual(root.transform, model);
                var hasColliders = visual.GetComponentInChildren<Collider>(true) != null;

                var liquid = FindLiquidRenderer(visual);
                if (root.TryGetComponent<PotionLiquidTint>(out var tint))
                    PotionEditorUtility.SetReference(tint, "m_LiquidRenderer", liquid);

                // Predicted visuals must not contain colliders (XRI requirement).
                if (root.TryGetComponent<XRGrabInteractable>(out var grab))
                    grab.predictedVisualsTransform = hasColliders ? null : visual;

                PotionEditorUtility.FitToVisual(root.transform, visual);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

                LogResult(prefabPath, model, liquid, hasColliders);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Transform InstantiateVisual(Transform root, GameObject model)
        {
            var oldVisual = root.Find(PotionEditorUtility.VisualName);
            var siblingIndex = oldVisual != null ? oldVisual.GetSiblingIndex() : 0;
            if (oldVisual != null)
                Object.DestroyImmediate(oldVisual.gameObject);

            // Keeps the model's own import rotation/scale (e.g. Blender's -90° X fix) as local values.
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.gameObject.scene);
            instance.name = PotionEditorUtility.VisualName;
            instance.transform.SetParent(root, false);
            instance.transform.SetSiblingIndex(siblingIndex);
            return instance.transform;
        }

        static Renderer FindLiquidRenderer(Transform visual) =>
            visual.GetComponentsInChildren<Renderer>(true).FirstOrDefault(candidate =>
                candidate.name.IndexOf(PotionEditorUtility.LiquidKeyword, StringComparison.OrdinalIgnoreCase) >= 0);

        static void LogResult(string prefabPath, GameObject model, Renderer liquid, bool hasColliders)
        {
            Debug.Log($"[Potions] {prefabPath}: Visual replaced with '{model.name}'.");

            if (liquid == null)
                Debug.LogWarning($"[Potions] {prefabPath}: no renderer named '*{PotionEditorUtility.LiquidKeyword}*' in '{model.name}' – liquid colour tint is off. Assign 'Liquid Renderer' on PotionLiquidTint manually.");

            if (hasColliders)
                Debug.LogWarning($"[Potions] {prefabPath}: '{model.name}' contains colliders. Disable 'Generate Colliders' in the model's import settings; the root CapsuleCollider is the bottle's collider.");
        }
    }
}
