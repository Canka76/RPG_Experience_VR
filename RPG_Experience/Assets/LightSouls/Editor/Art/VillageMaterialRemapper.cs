using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G3 – Creates/updates external URP/Lit materials for every actually-used embedded material in
    /// <c>Baslangic_Koyu.fbx</c>, packs glTF <c>*_MetallicRoughness.png</c> (via <see cref="GltfMetallicRoughness"/>)
    /// and separate roughness/metallic maps into URP <c>*_MetallicSmoothness.png</c>, substitutes missing
    /// <c>CreamStone_*</c> fountain textures with <c>SandstoneCracks</c>, applies <see cref="VillageMaterialRules"/>,
    /// and registers external object remaps on the FBX <see cref="ModelImporter"/> without modifying the FBX file.
    /// </summary>
    public static class VillageMaterialRemapper
    {
        const string k_MenuPath = "LightSouls/Art/Remap Village Materials";
        const string k_VillageFbxPath = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Baslangic_Koyu.fbx";
        const string k_OutputMaterialsFolder = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Materials";
        const string k_TextureSearchRoot = "Assets/Sahne Dosyaları";
        const string k_LitShaderName = "Universal Render Pipeline/Lit";
        const float k_DefaultFountainTiling = 2f;
        const string k_PolyHavenRoot = "Assets/ThirdParty/PolyHaven";

        static readonly Color s_FountainTint = new Color(0.86f, 0.83f, 0.78f, 1f);

        readonly struct SurfaceOverride
        {
            public readonly string PolyHavenFolder;
            public readonly string SetName;
            public readonly float Tiling;
            public readonly bool KeepTint;
            public readonly bool NormalOnly;
            public readonly float BumpScale;
            public readonly float? MetallicOverride;
            public readonly float? SmoothnessOverride;
            public readonly bool NeutralizeAlbedo;

            public SurfaceOverride(string folder, string setName, float tiling, bool keepTint = true,
                bool normalOnly = false, float bumpScale = 1f, float? metallic = null, float? smoothness = null,
                bool neutralizeAlbedo = false)
            {
                PolyHavenFolder = folder;
                SetName = setName;
                Tiling = tiling;
                KeepTint = keepTint;
                NormalOnly = normalOnly;
                BumpScale = bumpScale;
                MetallicOverride = metallic;
                SmoothnessOverride = smoothness;
                NeutralizeAlbedo = neutralizeAlbedo;
            }
        }

        static readonly Dictionary<string, SurfaceOverride> s_SurfaceOverrides =
            new Dictionary<string, SurfaceOverride>(StringComparer.OrdinalIgnoreCase)
            {
                { "M_StallCloth_R", new SurfaceOverride("RoughLinen", "rough_linen", 1.5f, neutralizeAlbedo: true) },
                { "M_StallCloth_B", new SurfaceOverride("RoughLinen", "rough_linen", 1.5f, neutralizeAlbedo: true) },
                { "M_ClothPurple", new SurfaceOverride("VelourVelvet", "velour_velvet", 2f, neutralizeAlbedo: true) },
                { "M_Leather", new SurfaceOverride("BrownLeather", "brown_leather", 3f) },
                { "M_Iron", new SurfaceOverride("RustyMetal02", "rusty_metal_02", 2f, metallic: 0.5f) },
                { "M_Steel", new SurfaceOverride("MetalPlate", "metal_plate", 2f) },
                { "M_Book_0", new SurfaceOverride("BookPattern", "book_pattern", 3f, neutralizeAlbedo: true) },
                { "M_Book_1", new SurfaceOverride("BookPattern", "book_pattern", 3f, neutralizeAlbedo: true) },
                { "M_Book_2", new SurfaceOverride("BookPattern", "book_pattern", 3f, neutralizeAlbedo: true) },
                { "M_Book_3", new SurfaceOverride("BookPattern", "book_pattern", 3f, neutralizeAlbedo: true) },
                { "M_Book_4", new SurfaceOverride("BookPattern", "book_pattern", 3f, neutralizeAlbedo: true) },
                { "M_Shield_0", new SurfaceOverride("MetalPlate", "metal_plate", 1f, normalOnly: true, bumpScale: 0.4f, metallic: 0f, smoothness: 0.35f) },
                { "M_Shield_1", new SurfaceOverride("MetalPlate", "metal_plate", 1f, normalOnly: true, bumpScale: 0.4f, metallic: 0f, smoothness: 0.35f) },
                { "M_Shield_2", new SurfaceOverride("MetalPlate", "metal_plate", 1f, normalOnly: true, bumpScale: 0.4f, metallic: 0f, smoothness: 0.35f) },
                { "MI_Decorative_Stones_New", new SurfaceOverride("CobblestoneFloor04", "cobblestone_floor_04", 1.5f, keepTint: false) }
            };

        [MenuItem(k_MenuPath)]
        public static void Remap()
        {
            var importer = AssetImporter.GetAtPath(k_VillageFbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[VillageMaterialRemapper] Missing ModelImporter at {k_VillageFbxPath}");
                return;
            }

            EnsureFolder(k_OutputMaterialsFolder);
            var litShader = Shader.Find(k_LitShaderName);
            if (litShader == null)
                throw new InvalidOperationException($"Shader not found: {k_LitShaderName}");

            var embeddedByName = AssetDatabase.LoadAllAssetsAtPath(k_VillageFbxPath)
                .OfType<Material>()
                .GroupBy(m => m.name, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            var existingRemaps = importer.GetExternalObjectMap();
            var externalByEmbeddedName = new Dictionary<string, Material>(StringComparer.Ordinal);
            var reverseRemap = new Dictionary<UnityEngine.Object, string>();
            foreach (var kv in existingRemaps)
            {
                if (kv.Key.type == typeof(Material) && kv.Value is Material extMat)
                {
                    externalByEmbeddedName[kv.Key.name] = extMat;
                    if (!reverseRemap.ContainsKey(extMat))
                        reverseRemap[extMat] = kv.Key.name;
                }
            }

            var fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(k_VillageFbxPath);
            if (fbxRoot == null)
                throw new InvalidOperationException($"Missing GameObject at {k_VillageFbxPath}");

            var usedEmbeddedNames = new HashSet<string>(StringComparer.Ordinal);
            var meshNamesByMaterial = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var r in fbxRoot.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    string embeddedName = null;
                    if (reverseRemap.TryGetValue(mat, out var mappedName))
                        embeddedName = mappedName;
                    else if (embeddedByName.ContainsKey(mat.name))
                        embeddedName = mat.name;

                    if (string.IsNullOrEmpty(embeddedName)) continue;
                    usedEmbeddedNames.Add(embeddedName);
                    if (!meshNamesByMaterial.TryGetValue(embeddedName, out var list))
                    {
                        list = new List<string>();
                        meshNamesByMaterial[embeddedName] = list;
                    }
                    if (list.Count < 3 && !list.Contains(r.name))
                        list.Add(r.name);
                }
            }

            var textureSets = IndexTextureSets(k_TextureSearchRoot);
            var sandstoneMat = AssetDatabase.LoadAssetAtPath<Material>(ThirdPartyArt.SandstoneCracksMaterialPath);
            var packedCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

            var skippedNames = embeddedByName.Keys
                .Where(k => !usedEmbeddedNames.Contains(k))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var totalKnown = usedEmbeddedNames.Union(embeddedByName.Keys, StringComparer.Ordinal).Count();

            var sb = new StringBuilder();
            sb.AppendLine($"=== Village Material Remapper ===");
            sb.AppendLine($"Total known materials: {totalKnown}, Used: {usedEmbeddedNames.Count}, Skipped: {skippedNames.Count}");
            sb.AppendLine($"Indexed texture sets under {k_TextureSearchRoot}: {textureSets.Count}");

            var remappedCount = 0;
            var sandstoneCount = 0;
            var missingBaseCount = 0;

            foreach (var embeddedName in usedEmbeddedNames.OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
            {
                var externalPath = $"{k_OutputMaterialsFolder}/{SanitizeFileName(embeddedName)}.mat";
                var existingExternal = AssetDatabase.LoadAssetAtPath<Material>(externalPath);

                // Preserve custom LightSouls/* shaders (foliage wind, emissive flicker) configured in G3b.
                if (existingExternal != null &&
                    existingExternal.shader != null &&
                    existingExternal.shader.name.StartsWith("LightSouls/", StringComparison.Ordinal))
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embeddedName), existingExternal);
                    remappedCount++;
                    sb.AppendLine($"  [PRESERVE] {embeddedName} (shader='{existingExternal.shader.name}')");
                    continue;
                }

                Material sourceMat = null;
                if (embeddedByName.TryGetValue(embeddedName, out var embeddedMat))
                    sourceMat = embeddedMat;
                else if (externalByEmbeddedName.TryGetValue(embeddedName, out var remappedMat))
                    sourceMat = remappedMat;
                else if (existingExternal != null)
                    sourceMat = existingExternal;

                if (sourceMat == null)
                    continue;

                var mat = existingExternal;
                if (mat == null)
                {
                    mat = new Material(litShader) { name = embeddedName };
                    AssetDatabase.CreateAsset(mat, externalPath);
                }

                var sampleBaseMap = GetBaseMap(sourceMat);
                var baseTexPath = sampleBaseMap != null ? AssetDatabase.GetAssetPath(sampleBaseMap) : string.Empty;
                var baseTexFile = !string.IsNullOrEmpty(baseTexPath) ? Path.GetFileNameWithoutExtension(baseTexPath) : string.Empty;
                var isCreamStone = IsFountainStoneMaterial(embeddedName, baseTexFile);

                meshNamesByMaterial.TryGetValue(embeddedName, out var sampleRenderers);
                var rendererHint = sampleRenderers != null ? string.Join(",", sampleRenderers) : "-";

                if (isCreamStone && sandstoneMat != null)
                {
                    ApplySandstoneReplacement(mat, litShader, sandstoneMat, k_DefaultFountainTiling);
                    sandstoneCount++;
                    sb.AppendLine($"  [FOUNTAIN] {embeddedName} (base='{baseTexFile}', objs=[{rendererHint}]) -> SandstoneCracks tiling=({k_DefaultFountainTiling},{k_DefaultFountainTiling}) tint={s_FountainTint}");
                }
                else if (s_SurfaceOverrides.TryGetValue(embeddedName, out var ov) &&
                         TryApplySurfaceOverride(mat, litShader, sourceMat, ov, packedCache))
                {
                    sb.AppendLine($"  [OVERRIDE] {embeddedName} (objs=[{rendererHint}]) -> {ov.PolyHavenFolder} tiling={ov.Tiling} normalOnly={ov.NormalOnly} neutral={ov.NeutralizeAlbedo} metal={ov.MetallicOverride?.ToString("0.00") ?? "map"}");
                }
                else
                {
                    var matchedSet = FindMatchingSet(embeddedName, baseTexFile, textureSets);
                    var note = BuildUrpMaterial(mat, litShader, sourceMat, matchedSet, packedCache);
                    if (sampleBaseMap == null && (matchedSet == null || !matchedSet.Has(PbrTextureSlot.BaseColor)))
                        missingBaseCount++;

                    sb.AppendLine($"  [REMAP] {embeddedName} | base='{baseTexFile}' | set={(matchedSet != null ? matchedSet.SetName : "NONE")} | objs=[{rendererHint}] | {note}");
                }

                VillageMaterialRules.ApplySpecialRules(mat);
                EditorUtility.SetDirty(mat);

                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), embeddedName), mat);
                remappedCount++;
            }

            AssetDatabase.SaveAssets();
            importer.SaveAndReimport();

            sb.AppendLine($"Skipped names: [{string.Join(", ", skippedNames)}]");
            sb.AppendLine($"Remapped: {remappedCount}, SandstoneCracks replacements: {sandstoneCount}, Missing base map: {missingBaseCount}");
            Debug.Log(sb.ToString());
        }

        static Dictionary<string, PbrTextureSet> IndexTextureSets(string rootFolder)
        {
            var sets = new Dictionary<string, PbrTextureSet>(StringComparer.OrdinalIgnoreCase);
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { rootFolder });
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var fileName = Path.GetFileNameWithoutExtension(path);
                if (!PbrTextureName.TryParse(fileName, out var setName, out var slot))
                    continue;

                if (!sets.TryGetValue(setName, out var set))
                {
                    set = new PbrTextureSet(setName, PbrMaterialPaths.OutputFolderFor(path));
                    sets[setName] = set;
                }

                set.Add(slot, path);
            }

            return sets;
        }

        static PbrTextureSet FindMatchingSet(string embeddedName, string baseTexFile, Dictionary<string, PbrTextureSet> sets)
        {
            if (!string.IsNullOrEmpty(baseTexFile) && PbrTextureName.TryParse(baseTexFile, out var fromBase, out _))
            {
                if (sets.TryGetValue(fromBase, out var match))
                    return match;
            }

            if (sets.TryGetValue(embeddedName, out var byExactName))
                return byExactName;

            if (!string.IsNullOrEmpty(baseTexFile) && sets.TryGetValue(baseTexFile, out var byFile))
                return byFile;

            // Prefix fallback for suffixes like ".001" added by Blender/FBX export.
            var dotIdx = embeddedName.IndexOf('.');
            if (dotIdx > 0)
            {
                var trimmed = embeddedName.Substring(0, dotIdx);
                if (sets.TryGetValue(trimmed, out var byTrimmed))
                    return byTrimmed;
            }

            return null;
        }

        static bool IsFountainStoneMaterial(string embeddedName, string baseTexFile)
        {
            return ContainsIgnoreCase(embeddedName, "CreamStone") ||
                   ContainsIgnoreCase(baseTexFile, "CreamStone") ||
                   ContainsIgnoreCase(embeddedName, "Fountain_Stone");
        }

        static bool TryApplySurfaceOverride(
            Material target,
            Shader litShader,
            Material sourceMat,
            SurfaceOverride ov,
            Dictionary<string, Texture2D> packedCache)
        {
            var srcMatPath = PbrMaterialPaths.MaterialPath($"{k_PolyHavenRoot}/{ov.PolyHavenFolder}", ov.SetName, transparent: false);
            var srcMat = AssetDatabase.LoadAssetAtPath<Material>(srcMatPath);
            if (srcMat == null)
                return false;

            var tint = ov.KeepTint ? GetBaseColor(sourceMat) : Color.white;
            target.shader = litShader;
            target.SetColor("_BaseColor", tint);

            var scale = new Vector2(ov.Tiling, ov.Tiling);
            if (ov.NormalOnly)
            {
                target.SetTexture("_BaseMap", null);
                SetMapAndKeyword(target, "_BumpMap", srcMat.GetTexture("_BumpMap"), "_NORMALMAP");
                target.SetFloat("_BumpScale", ov.BumpScale);
                SetTiling(target, "_BumpMap", scale);
                SetMapAndKeyword(target, "_MetallicGlossMap", null, "_METALLICSPECGLOSSMAP");
                SetMapAndKeyword(target, "_OcclusionMap", null, "_OCCLUSIONMAP");
                target.SetFloat("_Metallic", ov.MetallicOverride ?? 0f);
                target.SetFloat("_Smoothness", ov.SmoothnessOverride ?? 0.35f);
                target.SetFloat("_SmoothnessTextureChannel", 0f);
                return true;
            }

            var srcBaseMap = srcMat.GetTexture("_BaseMap") as Texture2D;
            if (ov.NeutralizeAlbedo && srcBaseMap != null)
            {
                target.SetTexture("_BaseMap", GetOrCreateNeutralAlbedo(srcBaseMap, ov.PolyHavenFolder, ov.SetName, packedCache));
            }
            else
            {
                CopyTextureSlot(srcMat, target, "_BaseMap", null);
            }

            SetMapAndKeyword(target, "_BumpMap", srcMat.GetTexture("_BumpMap"), "_NORMALMAP");
            target.SetFloat("_BumpScale", ov.BumpScale);

            var ms = srcMat.GetTexture("_MetallicGlossMap") as Texture2D;
            if (ov.MetallicOverride.HasValue && ms != null)
            {
                // URP Lit ignores _Metallic slider when _MetallicGlossMap is bound; bake constant metallic into R.
                ms = GetOrCreateMetallicOverrideMap(ms, ov.PolyHavenFolder, ov.SetName, ov.MetallicOverride.Value, packedCache);
            }

            SetMapAndKeyword(target, "_MetallicGlossMap", ms, "_METALLICSPECGLOSSMAP");
            target.SetFloat("_Metallic", ms != null ? 0f : (ov.MetallicOverride ?? 0f));
            target.SetFloat("_Smoothness", ov.SmoothnessOverride ?? (ms != null ? 1f : 0.3f));
            target.SetFloat("_SmoothnessTextureChannel", 0f);
            SetMapAndKeyword(target, "_OcclusionMap", srcMat.GetTexture("_OcclusionMap"), "_OCCLUSIONMAP");
            target.SetFloat("_OcclusionStrength", 1f);

            SetTiling(target, "_BaseMap", scale);
            SetTiling(target, "_BumpMap", scale);
            SetTiling(target, "_MetallicGlossMap", scale);
            SetTiling(target, "_OcclusionMap", scale);
            return true;
        }

        static Texture2D GetOrCreateNeutralAlbedo(
            Texture2D srcAlbedo,
            string folder,
            string setName,
            Dictionary<string, Texture2D> cache)
        {
            var outPath = $"{k_PolyHavenRoot}/{folder}/{setName}_neutral_albedo.png";
            if (cache.TryGetValue(outPath, out var cached))
                return cached;

            var srcPath = AssetDatabase.GetAssetPath(srcAlbedo);
            var raw = LoadRawPixels(srcPath, out var width, out var height);
            double sumL = 0.0;
            var luma = new float[raw.Length];
            for (var i = 0; i < raw.Length; i++)
            {
                var l = (0.2126f * raw[i].r + 0.7152f * raw[i].g + 0.0722f * raw[i].b) / 255f;
                luma[i] = l;
                sumL += l;
            }

            var meanL = raw.Length > 0 ? (float)(sumL / raw.Length) : 0.5f;
            const float targetMean = 0.85f;
            var contrastScale = Mathf.Clamp(targetMean / Mathf.Max(meanL, 0.15f), 0.7f, 1.5f);

            var outPixels = new Color32[raw.Length];
            for (var i = 0; i < raw.Length; i++)
            {
                var v = (byte)Mathf.RoundToInt(Mathf.Clamp01(targetMean + (luma[i] - meanL) * contrastScale) * 255f);
                outPixels[i] = new Color32(v, v, v, 255);
            }

            var tex = WriteOrReuseSrgbPng(outPath, outPixels, width, height);
            cache[outPath] = tex;
            return tex;
        }

        static Texture2D GetOrCreateMetallicOverrideMap(
            Texture2D srcMetallicSmoothness,
            string folder,
            string setName,
            float metallicValue,
            Dictionary<string, Texture2D> cache)
        {
            var pct = Mathf.RoundToInt(Mathf.Clamp01(metallicValue) * 100f);
            var outPath = $"{k_PolyHavenRoot}/{folder}/{setName}_m{pct:00}_MetallicSmoothness.png";
            if (cache.TryGetValue(outPath, out var cached))
                return cached;

            var srcPath = AssetDatabase.GetAssetPath(srcMetallicSmoothness);
            var raw = LoadRawPixels(srcPath, out var width, out var height);
            var metalByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(metallicValue) * 255f);
            var outPixels = new Color32[raw.Length];
            for (var i = 0; i < raw.Length; i++)
                outPixels[i] = new Color32(metalByte, 0, 0, raw[i].a);

            var tex = WriteOrReuseLinearPng(outPath, outPixels, width, height);
            cache[outPath] = tex;
            return tex;
        }

        static void ApplySandstoneReplacement(Material target, Shader litShader, Material sandstoneMat, float tiling)
        {
            target.shader = litShader;
            target.SetColor("_BaseColor", s_FountainTint);
            CopyTextureSlot(sandstoneMat, target, "_BaseMap", null);
            SetMapAndKeyword(target, "_BumpMap", sandstoneMat.GetTexture("_BumpMap"), "_NORMALMAP");
            target.SetFloat("_BumpScale", 1f);
            var ms = sandstoneMat.GetTexture("_MetallicGlossMap");
            SetMapAndKeyword(target, "_MetallicGlossMap", ms, "_METALLICSPECGLOSSMAP");
            target.SetFloat("_Metallic", 0f);
            target.SetFloat("_Smoothness", ms != null ? 1f : 0.3f);
            target.SetFloat("_SmoothnessTextureChannel", 0f);
            SetMapAndKeyword(target, "_OcclusionMap", sandstoneMat.GetTexture("_OcclusionMap"), "_OCCLUSIONMAP");
            target.SetFloat("_OcclusionStrength", 1f);

            var scale = new Vector2(tiling, tiling);
            SetTiling(target, "_BaseMap", scale);
            SetTiling(target, "_BumpMap", scale);
            SetTiling(target, "_MetallicGlossMap", scale);
            SetTiling(target, "_OcclusionMap", scale);
        }

        static string BuildUrpMaterial(
            Material target,
            Shader litShader,
            Material embedded,
            PbrTextureSet set,
            Dictionary<string, Texture2D> packedCache)
        {
            target.shader = litShader;

            var baseColor = GetBaseColor(embedded);
            var baseMap = GetBaseMap(embedded);
            var scale = GetBaseMapScale(embedded);
            var offset = GetBaseMapOffset(embedded);

            // Prefer texture set BaseColor only if embedded map was missing.
            if (baseMap == null && set != null && set.Has(PbrTextureSlot.BaseColor))
                baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(set.Get(PbrTextureSlot.BaseColor));

            target.SetColor("_BaseColor", baseColor);
            target.SetTexture("_BaseMap", baseMap);
            if (baseMap != null)
            {
                target.SetTextureScale("_BaseMap", scale);
                target.SetTextureOffset("_BaseMap", offset);
            }

            // Strictly prefer OpenGL Normal (_Normal, _nor_gl, _NormalGL); never pick NormalDirectX.
            Texture2D normalMap = null;
            string normalSource = "none";
            if (set != null && set.Has(PbrTextureSlot.Normal))
            {
                normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(set.Get(PbrTextureSlot.Normal));
                normalSource = Path.GetFileName(set.Get(PbrTextureSlot.Normal));
            }
            else if (embedded.HasProperty("_BumpMap"))
            {
                normalMap = embedded.GetTexture("_BumpMap") as Texture2D;
                if (normalMap != null) normalSource = $"embedded:{normalMap.name}";
            }

            SetMapAndKeyword(target, "_BumpMap", normalMap, "_NORMALMAP");
            target.SetFloat("_BumpScale", embedded.HasProperty("_BumpScale") ? embedded.GetFloat("_BumpScale") : 1f);
            if (normalMap != null)
            {
                target.SetTextureScale("_BumpMap", scale);
                target.SetTextureOffset("_BumpMap", offset);
            }

            // MetallicSmoothness: prefer glTF MetallicRoughness, else separate Roughness/Metallic; ignore Specular.
            Texture2D metallicSmoothness = null;
            string msSource = "none";
            if (set != null)
            {
                metallicSmoothness = GetOrPackMetallicSmoothness(set, packedCache, out msSource);
            }

            SetMapAndKeyword(target, "_MetallicGlossMap", metallicSmoothness, "_METALLICSPECGLOSSMAP");
            if (metallicSmoothness != null)
            {
                target.SetFloat("_Metallic", 0f);
                target.SetFloat("_Smoothness", 1f);
                target.SetFloat("_SmoothnessTextureChannel", 0f);
                target.SetTextureScale("_MetallicGlossMap", scale);
                target.SetTextureOffset("_MetallicGlossMap", offset);
            }
            else
            {
                target.SetFloat("_Metallic", embedded.HasProperty("_Metallic") ? embedded.GetFloat("_Metallic") : 0f);
                var smoothness = embedded.HasProperty("_Smoothness")
                    ? embedded.GetFloat("_Smoothness")
                    : (embedded.HasProperty("_Glossiness") ? embedded.GetFloat("_Glossiness") : 0.3f);
                target.SetFloat("_Smoothness", smoothness);
                target.SetFloat("_SmoothnessTextureChannel", 0f);
            }

            // Occlusion
            Texture2D occlusionMap = null;
            if (set != null && set.Has(PbrTextureSlot.AmbientOcclusion))
                occlusionMap = AssetDatabase.LoadAssetAtPath<Texture2D>(set.Get(PbrTextureSlot.AmbientOcclusion));
            SetMapAndKeyword(target, "_OcclusionMap", occlusionMap, "_OCCLUSIONMAP");
            target.SetFloat("_OcclusionStrength", 1f);
            if (occlusionMap != null)
            {
                target.SetTextureScale("_OcclusionMap", scale);
                target.SetTextureOffset("_OcclusionMap", offset);
            }

            // Copy embedded emission if present.
            if (embedded.IsKeywordEnabled("_EMISSION") ||
                (embedded.HasProperty("_EmissionColor") && embedded.GetColor("_EmissionColor").maxColorComponent > 0.001f))
            {
                target.EnableKeyword("_EMISSION");
                target.SetColor("_EmissionColor", embedded.GetColor("_EmissionColor"));
                if (embedded.HasProperty("_EmissionMap"))
                    target.SetTexture("_EmissionMap", embedded.GetTexture("_EmissionMap"));
            }

            return $"normal={normalSource}, ms={msSource}, ao={(occlusionMap != null ? "yes" : "no")}";
        }

        static Texture2D GetOrPackMetallicSmoothness(
            PbrTextureSet set,
            Dictionary<string, Texture2D> cache,
            out string sourceLabel)
        {
            var mrPath = set.Get(PbrTextureSlot.MetallicRoughness);
            var roughPath = set.Get(PbrTextureSlot.Roughness);
            var metalPath = set.Get(PbrTextureSlot.Metallic);

            if (mrPath == null && roughPath == null && metalPath == null)
            {
                sourceLabel = "none";
                return null;
            }

            var outPath = PbrMaterialPaths.MetallicSmoothnessPath(set.OutputFolder, set.SetName);
            if (cache.TryGetValue(outPath, out var cached))
            {
                sourceLabel = mrPath != null ? "glTF-MR(cached)" : "R+M(cached)";
                return cached;
            }

            Color32[] packed;
            int width;
            int height;

            if (mrPath != null)
            {
                var raw = LoadRawPixels(mrPath, out width, out height);
                var (metallic, roughness) = GltfMetallicRoughness.Split(raw);
                packed = PbrChannelPacker.PackMetallicSmoothness(metallic, roughness, raw.Length);
                sourceLabel = "glTF-MR";
            }
            else
            {
                var refPath = roughPath ?? metalPath;
                var refPixels = LoadRawPixels(refPath, out width, out height);
                float[] roughness = null;
                float[] metallic = null;

                if (roughPath != null)
                {
                    var roughPx = roughPath == refPath ? refPixels : LoadRawPixels(roughPath, out _, out _);
                    roughness = ExtractRedLinear(roughPx);
                }
                if (metalPath != null)
                {
                    var metalPx = metalPath == refPath ? refPixels : LoadRawPixels(metalPath, out _, out _);
                    metallic = ExtractRedLinear(metalPx);
                }

                packed = PbrChannelPacker.PackMetallicSmoothness(metallic, roughness, width * height);
                sourceLabel = roughPath != null && metalPath != null ? "R+M" : (roughPath != null ? "R" : "M");
            }

            var tex = WriteOrReuseLinearPng(outPath, packed, width, height);
            cache[outPath] = tex;
            return tex;
        }

        static Color32[] LoadRawPixels(string assetPath, out int width, out int height)
        {
            var fullPath = Path.GetFullPath(assetPath);
            var bytes = File.ReadAllBytes(fullPath);
            var temp = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false, linear: true);
            try
            {
                if (!temp.LoadImage(bytes, markNonReadable: false))
                    throw new InvalidOperationException($"Failed to decode image bytes: {assetPath}");

                width = temp.width;
                height = temp.height;
                return temp.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        static float[] ExtractRedLinear(Color32[] pixels)
        {
            var values = new float[pixels.Length];
            for (var i = 0; i < pixels.Length; i++)
                values[i] = pixels[i].r / 255f;
            return values;
        }

        static Texture2D WriteOrReuseLinearPng(string assetPath, Color32[] pixels, int width, int height)
        {
            var fullPath = Path.GetFullPath(assetPath);
            byte[] pngBytes;
            var temp = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: true);
            try
            {
                temp.SetPixels32(pixels);
                temp.Apply();
                pngBytes = temp.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }

            var needsWrite = !File.Exists(fullPath) || !File.ReadAllBytes(fullPath).SequenceEqual(pngBytes);
            if (needsWrite)
            {
                File.WriteAllBytes(fullPath, pngBytes);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                var changed = false;
                if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
                if (importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
                if (importer.alphaSource != TextureImporterAlphaSource.FromInput) { importer.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
                if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                if (!importer.streamingMipmaps) { importer.streamingMipmaps = true; changed = true; }

                var targetAniso = TextureImportAuditRules.GetAnisoLevel(assetPath);
                if (importer.anisoLevel != targetAniso) { importer.anisoLevel = targetAniso; changed = true; }

                var defaultMax = TextureImportAuditRules.GetDefaultMaxSize(width, height);
                if (importer.maxTextureSize != defaultMax) { importer.maxTextureSize = defaultMax; changed = true; }

                changed |= EnsurePlatform(importer, "Standalone", TextureImportAuditRules.GetStandaloneMaxSize(width, height), TextureImporterFormat.BC7);
                changed |= EnsurePlatform(importer, "Android", TextureImportAuditRules.GetAndroidMaxSize(assetPath), TextureImporterFormat.ASTC_6x6);

                if (changed)
                    importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static Texture2D WriteOrReuseSrgbPng(string assetPath, Color32[] pixels, int width, int height)
        {
            var fullPath = Path.GetFullPath(assetPath);
            byte[] pngBytes;
            var temp = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                temp.SetPixels32(pixels);
                temp.Apply();
                pngBytes = temp.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }

            var needsWrite = !File.Exists(fullPath) || !File.ReadAllBytes(fullPath).SequenceEqual(pngBytes);
            if (needsWrite)
            {
                File.WriteAllBytes(fullPath, pngBytes);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                var changed = false;
                if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
                if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
                if (importer.alphaSource != TextureImporterAlphaSource.None) { importer.alphaSource = TextureImporterAlphaSource.None; changed = true; }
                if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; changed = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                if (!importer.streamingMipmaps) { importer.streamingMipmaps = true; changed = true; }

                var targetAniso = TextureImportAuditRules.GetAnisoLevel(assetPath);
                if (importer.anisoLevel != targetAniso) { importer.anisoLevel = targetAniso; changed = true; }

                var defaultMax = TextureImportAuditRules.GetDefaultMaxSize(width, height);
                if (importer.maxTextureSize != defaultMax) { importer.maxTextureSize = defaultMax; changed = true; }

                changed |= EnsurePlatform(importer, "Standalone", TextureImportAuditRules.GetStandaloneMaxSize(width, height), TextureImporterFormat.BC7);
                changed |= EnsurePlatform(importer, "Android", TextureImportAuditRules.GetAndroidMaxSize(assetPath), TextureImporterFormat.ASTC_6x6);

                if (changed)
                    importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static bool EnsurePlatform(TextureImporter importer, string platform, int maxSize, TextureImporterFormat format)
        {
            var ps = importer.GetPlatformTextureSettings(platform);
            var changed = false;
            if (!ps.overridden) { ps.overridden = true; changed = true; }
            if (ps.maxTextureSize != maxSize) { ps.maxTextureSize = maxSize; changed = true; }
            if (ps.format != format) { ps.format = format; changed = true; }
            if (ps.crunchedCompression) { ps.crunchedCompression = false; changed = true; }
            if (changed) importer.SetPlatformTextureSettings(ps);
            return changed;
        }

        static void CopyTextureSlot(Material src, Material dst, string property, string keyword)
        {
            var tex = src.HasProperty(property) ? src.GetTexture(property) : null;
            if (!string.IsNullOrEmpty(keyword))
                SetMapAndKeyword(dst, property, tex, keyword);
            else
                dst.SetTexture(property, tex);
        }

        static void SetMapAndKeyword(Material material, string property, Texture texture, string keyword)
        {
            material.SetTexture(property, texture);
            if (texture != null)
                material.EnableKeyword(keyword);
            else
                material.DisableKeyword(keyword);
        }

        static void SetTiling(Material material, string property, Vector2 scale)
        {
            if (material.HasProperty(property) && material.GetTexture(property) != null)
                material.SetTextureScale(property, scale);
        }

        static Color GetBaseColor(Material m)
        {
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }

        static Texture2D GetBaseMap(Material m)
        {
            if (m.HasProperty("_BaseMap"))
            {
                var tex = m.GetTexture("_BaseMap") as Texture2D;
                if (tex != null) return tex;
            }
            if (m.HasProperty("_MainTex"))
                return m.GetTexture("_MainTex") as Texture2D;
            return null;
        }

        static Vector2 GetBaseMapScale(Material m)
        {
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return m.GetTextureScale("_BaseMap");
            if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) return m.GetTextureScale("_MainTex");
            return Vector2.one;
        }

        static Vector2 GetBaseMapOffset(Material m)
        {
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return m.GetTextureOffset("_BaseMap");
            if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) return m.GetTextureOffset("_MainTex");
            return Vector2.zero;
        }

        static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder))
                return;
            var parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
            var name = Path.GetFileName(assetFolder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (var ch in name)
                sb.Append(invalid.Contains(ch) ? '_' : ch);
            return sb.ToString();
        }

        static bool ContainsIgnoreCase(string text, string value) =>
            !string.IsNullOrEmpty(text) && text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
