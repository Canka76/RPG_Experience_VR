using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 / K1.5 – Menu "LightSouls/Art/Create URP Materials From PBR Folder": for the folder(s) selected in the Project
    /// window, finds every PBR texture set below them (Poly Haven or ambientCG naming) and builds its URP/Lit material via
    /// <see cref="PbrMaterialBuilder"/>. Selecting "Assets/ThirdParty" processes only the managed PolyHaven and AmbientCG
    /// roots so teammates' third-party packs are never modified.
    /// Safe to run again: existing materials are updated in place.
    /// </summary>
    public static class PbrMaterialMenu
    {
        const string k_MenuPath = "LightSouls/Art/Create URP Materials From PBR Folder";
        const string k_DialogTitle = "Create URP Materials";
        const string k_TextureFilter = "t:Texture2D";
        const string k_ThirdPartyRoot = "Assets/ThirdParty";

        static readonly string[] s_ManagedThirdPartyRoots =
        {
            "Assets/ThirdParty/PolyHaven",
            "Assets/ThirdParty/AmbientCG"
        };

        [MenuItem(k_MenuPath)]
        static void CreateMaterialsForSelectedFolders()
        {
            var selected = GetSelectedFolders();
            if (selected.Length == 0)
            {
                EditorUtility.DisplayDialog(k_DialogTitle,
                    "Select one or more folders with PBR textures in the Project window (e.g. Assets/ThirdParty/AmbientCG/Paper006).", "OK");
                return;
            }

            var folders = ExpandManagedFolders(selected);
            var sets = CollectTextureSets(folders);
            var built = 0;
            try
            {
                for (var i = 0; i < sets.Count; i++)
                {
                    EditorUtility.DisplayProgressBar(k_DialogTitle, sets[i].SetName, (float)i / sets.Count);
                    if (PbrMaterialBuilder.Build(sets[i]))
                        built++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log($"[Art] Built {built} of {sets.Count} PBR material set(s) in: {string.Join(", ", folders)}.");
        }

        /// <summary>Builds the URP materials for asset folders given as "A;B;C" (the menu's work without a selection).</summary>
        public static string BuildFolders(string semicolonSeparatedFolders)
        {
            var folders = ExpandManagedFolders(semicolonSeparatedFolders.Split(';')
                .Select(f => f.Trim()).Where(AssetDatabase.IsValidFolder).ToArray());
            var sets = CollectTextureSets(folders);
            var built = sets.Count(PbrMaterialBuilder.Build);
            return $"[Art] Built {built} of {sets.Count} PBR material set(s).";
        }

        [MenuItem(k_MenuPath, true)]
        static bool CanCreateMaterials() => GetSelectedFolders().Length > 0;

        static string[] GetSelectedFolders() =>
            Selection.GetFiltered<DefaultAsset>(SelectionMode.Assets)
                .Select(asset => AssetDatabase.GetAssetPath(asset))
                .Where(path => AssetDatabase.IsValidFolder(path))
                .ToArray();

        static string[] ExpandManagedFolders(string[] selected)
        {
            var expanded = new List<string>();
            foreach (var folder in selected)
            {
                if (string.Equals(folder, k_ThirdPartyRoot, System.StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var managedRoot in s_ManagedThirdPartyRoots)
                    {
                        if (AssetDatabase.IsValidFolder(managedRoot))
                            expanded.Add(managedRoot);
                    }
                }
                else
                {
                    expanded.Add(folder);
                }
            }

            return expanded.Distinct().ToArray();
        }

        /// <summary>Groups all recognised textures below <paramref name="folders"/> by output folder and set name.</summary>
        static List<PbrTextureSet> CollectTextureSets(string[] folders)
        {
            var sets = new Dictionary<string, PbrTextureSet>();
            var texturePaths = AssetDatabase.FindAssets(k_TextureFilter, folders)
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Distinct();

            foreach (var path in texturePaths)
            {
                if (!PbrTextureName.TryParse(Path.GetFileNameWithoutExtension(path), out var setName, out var slot))
                    continue;

                var outputFolder = PbrMaterialPaths.OutputFolderFor(path);
                var key = $"{outputFolder}/{setName}";
                if (!sets.TryGetValue(key, out var set))
                {
                    set = new PbrTextureSet(setName, outputFolder);
                    sets.Add(key, set);
                }

                set.Add(slot, path);
            }

            return sets.Values.OrderBy(set => set.OutputFolder).ThenBy(set => set.SetName).ToList();
        }
    }
}
