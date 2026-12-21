using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G4 – Creates atmosphere presets &amp; <c>LightSouls/Skybox HDRI Fog</c> skybox materials, applies a preset
    /// idempotently to the active scene (sun alignment, fog, <see cref="LightingSettings"/>, village FBX UV2s,
    /// GI exclusions, <see cref="LightProbeGroup"/>, baked box-projected <see cref="ReflectionProbe"/>s, global
    /// <see cref="Volume"/>), and runs/tracks async lightmap baking.
    /// </summary>
    public static class SceneAtmosphereBuilder
    {
        const string k_AtmosphereFolder = "Assets/LightSouls/Rendering/Atmosphere";
        const string k_HdriFolder = "Assets/ThirdParty/PolyHaven/HDRI";
        const string k_SkyboxShaderName = "LightSouls/Skybox HDRI Fog";
        const string k_PcGlobalVolumePath = "Assets/LightSouls/Rendering/PC_GlobalVolume.asset";
        const string k_VillageFbxPath = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Baslangic_Koyu.fbx";

        const string k_LightProbeGroupName = "VillageLightProbes";
        const string k_ReflectionProbeRootName = "VillageReflectionProbes";
        const string k_GlobalVolumeName = "PC Post";

        const int k_MaxLightProbes = 800;
        const int k_MaxReflectionProbes = 4;
        const float k_SmallPropBoundsThreshold = 0.5f;
        const int k_HdriSampleWidth = 128;
        const int k_HdriSampleHeight = 64;

        readonly struct PresetSpec
        {
            public readonly string Key;
            public readonly string HdriFile;
            public readonly float Exposure;
            public readonly float Rotation;
            public readonly float FogDensity;
            public readonly float SunIntensity;
            public readonly float AmbientIntensity;
            public readonly float ReflectionIntensity;

            public PresetSpec(
                string key,
                string hdriFile,
                float exposure,
                float rotation,
                float fogDensity,
                float sunIntensity,
                float ambientIntensity,
                float reflectionIntensity)
            {
                Key = key;
                HdriFile = hdriFile;
                Exposure = exposure;
                Rotation = rotation;
                FogDensity = fogDensity;
                SunIntensity = sunIntensity;
                AmbientIntensity = ambientIntensity;
                ReflectionIntensity = reflectionIntensity;
            }
        }

        static readonly PresetSpec[] s_PresetSpecs =
        {
            new PresetSpec("Village", "kloofendal_48d_partly_cloudy_puresky_4k.hdr", 1.0f, 0f, 0.006f, 2.2f, 1.0f, 1.0f),
            new PresetSpec("Hub", "rustig_koppie_puresky_4k.hdr", 1.0f, 0f, 0.005f, 2.0f, 1.0f, 1.0f),
            new PresetSpec("Forest", "kloofendal_misty_morning_puresky_4k.hdr", 0.95f, 0f, 0.012f, 1.7f, 1.0f, 0.9f),
            new PresetSpec("Arena", "kloofendal_overcast_puresky_4k.hdr", 0.55f, 0f, 0.035f, 0.7f, 0.8f, 0.7f) // gloomy, foggy overcast
        };

        static bool s_BakeTrackingActive;
        static DateTime s_BakeStartUtc;
        static double s_NextBakePoll;
        static string s_BakeScenePath;

        [MenuItem("LightSouls/World/Create Default Atmosphere Presets")]
        public static void CreateDefaultPresets()
        {
            EnsureFolder(k_AtmosphereFolder);
            var skyShader = Shader.Find(k_SkyboxShaderName);
            if (skyShader == null)
                throw new InvalidOperationException($"Shader not found: {k_SkyboxShaderName}");

            var sb = new StringBuilder();
            sb.AppendLine("=== Scene Atmosphere Presets ===");

            foreach (var spec in s_PresetSpecs)
            {
                var preset = CreateOrUpdatePreset(spec, skyShader, preserveExistingRotation: false, out var logLine);
                if (preset != null)
                    sb.AppendLine(logLine);
            }

            AssetDatabase.SaveAssets();
            Debug.Log(sb.ToString());
        }

        [MenuItem("LightSouls/World/Apply Atmosphere (Active Scene)")]
        public static void ApplyAtmosphereToActiveScene()
        {
            var activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || string.IsNullOrEmpty(activeScene.path))
            {
                Debug.LogError("[SceneAtmosphereBuilder] Open a saved scene before applying atmosphere.");
                return;
            }

            EnsureFolder(k_AtmosphereFolder);
            var skyShader = Shader.Find(k_SkyboxShaderName);
            if (skyShader == null)
                throw new InvalidOperationException($"Shader not found: {k_SkyboxShaderName}");

            var preset = ResolvePresetForScene(activeScene.name, skyShader);
            if (preset == null)
            {
                Debug.LogError($"[SceneAtmosphereBuilder] Failed to resolve atmosphere preset for '{activeScene.name}'.");
                return;
            }

            // Recompute derived sun & horizon fog honoring current preset rotation/exposure.
            if (preset.HdriTexture != null)
            {
                var pixels = SampleHdriLinear(preset.HdriTexture, k_HdriSampleWidth, k_HdriSampleHeight);
                HdriSunMath.FindBrightestUpperHemisphere(
                    pixels, k_HdriSampleWidth, k_HdriSampleHeight, preset.Rotation,
                    out var sunDir, out var sunColor);
                var fogColor = HdriSunMath.ComputeHorizonFogColor(
                    pixels, k_HdriSampleWidth, k_HdriSampleHeight, preset.Exposure);
                preset.SetDerivedAtmosphere(sunDir, sunColor, fogColor);
                EditorUtility.SetDirty(preset);
            }

            var sb = new StringBuilder();
            sb.AppendLine($"=== Apply Atmosphere: '{activeScene.name}' <- '{preset.name}' ===");

            // 1. Skybox material
            var skyMat = EnsureSkyboxMaterial(preset, skyShader);
            RenderSettings.skybox = skyMat;
            sb.AppendLine($"Skybox: {AssetDatabase.GetAssetPath(skyMat)}, rot={preset.Rotation:0.0}°, exp={preset.Exposure:0.00}");

            // 2. Directional light aligned to HDRI sun
            var sunLight = ApplyDirectionalSun(preset, sb);

            // 3. Environment & fog
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = preset.AmbientIntensity;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = preset.DefaultReflectionResolution;
            RenderSettings.reflectionIntensity = preset.ReflectionIntensity;
            RenderSettings.fog = preset.EnableFog;
            RenderSettings.fogMode = preset.FogMode;
            RenderSettings.fogColor = preset.FogColor;
            RenderSettings.fogDensity = preset.FogDensity;
            DynamicGI.UpdateEnvironment();

            var elevDeg = Mathf.Asin(Mathf.Clamp(preset.SunDirectionToSky.y, -1f, 1f)) * Mathf.Rad2Deg;
            sb.AppendLine($"Sun dirToSky={preset.SunDirectionToSky:F3} (elev={elevDeg:F1}°), color={preset.SunColor:F3}, intensity={preset.SunIntensity:0.00}");
            sb.AppendLine($"Fog enabled={preset.EnableFog}, mode={preset.FogMode}, color={preset.FogColor:F3}, density={preset.FogDensity:0.0000}");

            // 4. Point lights -> Baked, no shadows
            var bakedPointCount = ConfigurePointLights();
            sb.AppendLine($"Point lights set to Baked (no shadows): {bakedPointCount}");

            // 5. LightingSettings asset next to scene
            var lightingSettings = EnsureLightingSettings(activeScene.path);
            Lightmapping.lightingSettings = lightingSettings;
            sb.AppendLine($"LightingSettings: {AssetDatabase.GetAssetPath(lightingSettings)} (mixed=IndirectOnly, lightmapper={lightingSettings.lightmapper}, res={lightingSettings.lightmapResolution}, max={lightingSettings.lightmapMaxSize}, ao={lightingSettings.ao})");

            // 6. Village FBX UV2 generation
            if (activeScene.name.Equals("AnaScene", StringComparison.OrdinalIgnoreCase))
            {
                EnsureVillageFbxLightmapUvs(sb);
            }

            // 7. GI flags & static batching protection
            ConfigureGiFlags(activeScene, sb);

            // 8. LightProbeGroup
            var lightProbes = BuildLightProbes(activeScene, sb);
            sb.AppendLine($"LightProbeGroup '{k_LightProbeGroupName}': {lightProbes} probes");

            // 9. ReflectionProbes (max 4, box-projected)
            BuildReflectionProbes(activeScene, preset, sb);

            // 10. Global Volume ("PC Post")
            EnsureGlobalVolume(sb);

            // 11. Log potion shelf position for close-up capture convenience
            LogPotionShelfPosition(activeScene, sb);

            if (sunLight != null)
                EditorUtility.SetDirty(sunLight);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log(sb.ToString());
        }

        [MenuItem("LightSouls/World/Bake Active Scene Lighting")]
        public static void BakeActiveSceneLighting()
        {
            if (Lightmapping.isRunning)
            {
                Debug.LogWarning("[SceneAtmosphereBuilder] A lightmap bake is already running.");
                return;
            }

            var activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || string.IsNullOrEmpty(activeScene.path))
            {
                Debug.LogError("[SceneAtmosphereBuilder] Open a saved scene before baking.");
                return;
            }

            s_BakeScenePath = activeScene.path;
            s_BakeStartUtc = DateTime.UtcNow;
            s_NextBakePoll = 0.0;

            WriteBakeStatus("STARTING", 0f, 0.0, "Triggering Lightmapping.BakeAsync()...");

            if (!s_BakeTrackingActive)
            {
                s_BakeTrackingActive = true;
                EditorApplication.update += PollBakeProgress;
                Lightmapping.bakeCompleted += OnBakeCompleted;
            }

            var started = Lightmapping.BakeAsync();
            if (!started)
            {
                WriteBakeStatus("FAIL", 0f, 0.0, "Lightmapping.BakeAsync() returned false.");
                CleanupBakeHooks();
                return;
            }

            Debug.Log($"[SceneAtmosphereBuilder] BakeAsync started for '{s_BakeScenePath}' at {s_BakeStartUtc:O}.");
        }

        [MenuItem("LightSouls/World/Cancel Bake")]
        public static void CancelBake()
        {
            if (Lightmapping.isRunning)
            {
                Lightmapping.Cancel();
                var elapsed = (DateTime.UtcNow - s_BakeStartUtc).TotalSeconds;
                WriteBakeStatus("CANCELLED", Lightmapping.buildProgress, elapsed, "Cancelled via menu.");
                Debug.LogWarning($"[SceneAtmosphereBuilder] Bake cancelled after {elapsed:F1}s.");
            }
            else
            {
                WriteBakeStatus("IDLE", 0f, 0.0, "No bake running.");
            }

            CleanupBakeHooks();
        }

        static void PollBakeProgress()
        {
            if (EditorApplication.timeSinceStartup < s_NextBakePoll)
                return;
            s_NextBakePoll = EditorApplication.timeSinceStartup + 5.0;

            var elapsed = (DateTime.UtcNow - s_BakeStartUtc).TotalSeconds;
            var progress = Lightmapping.buildProgress;
            if (Lightmapping.isRunning)
            {
                var etaText = progress > 0.02f ? $"eta~{(elapsed / progress - elapsed):F0}s" : "eta=pending";
                WriteBakeStatus("RUNNING", progress, elapsed, etaText);
            }
        }

        static void OnBakeCompleted()
        {
            var elapsed = (DateTime.UtcNow - s_BakeStartUtc).TotalSeconds;
            CleanupBakeHooks();

            var activeScene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();

            var lmCount = LightmapSettings.lightmaps != null ? LightmapSettings.lightmaps.Length : 0;
            var sb = new StringBuilder();
            sb.Append($"elapsed={elapsed:F1}s, lightmaps={lmCount}");

            if (LightmapSettings.lightmaps != null)
            {
                for (var i = 0; i < LightmapSettings.lightmaps.Length; i++)
                {
                    var lm = LightmapSettings.lightmaps[i]?.lightmapColor;
                    if (lm != null)
                        sb.Append($", lm{i}={lm.width}x{lm.height}");
                }
            }

            var sceneDir = Path.GetDirectoryName(activeScene.path)?.Replace('\\', '/');
            var bakeFolder = $"{sceneDir}/{Path.GetFileNameWithoutExtension(activeScene.path)}";
            if (AssetDatabase.IsValidFolder(bakeFolder))
            {
                var totalBytes = 0L;
                foreach (var file in Directory.GetFiles(Path.GetFullPath(bakeFolder)))
                {
                    if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                        continue;
                    totalBytes += new FileInfo(file).Length;
                }
                sb.Append($", folderMB={totalBytes / (1024f * 1024f):F2}");
            }

            var settings = Lightmapping.lightingSettings;
            if (settings != null)
                sb.Append($", lightmapper={settings.lightmapper}");

            WriteBakeStatus("COMPLETE", 1f, elapsed, sb.ToString());
            Debug.Log($"[SceneAtmosphereBuilder] Bake COMPLETE: {sb}");
        }

        static void CleanupBakeHooks()
        {
            if (!s_BakeTrackingActive)
                return;
            s_BakeTrackingActive = false;
            EditorApplication.update -= PollBakeProgress;
            Lightmapping.bakeCompleted -= OnBakeCompleted;
        }

        static void WriteBakeStatus(string state, float progress, double elapsedSec, string detail)
        {
            try
            {
                var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "AgentCommands"));
                Directory.CreateDirectory(dir);
                var statusPath = Path.Combine(dir, "bake_status.txt");
                var text = $"[{DateTime.Now:HH:mm:ss}] {state} progress={progress:P1} elapsed={elapsedSec:F1}s | {detail}";
                File.WriteAllText(statusPath, text + Environment.NewLine, new UTF8Encoding(false));
            }
            catch (IOException)
            {
                // Non-fatal status write failure.
            }
        }

        static SceneAtmospherePreset CreateOrUpdatePreset(
            PresetSpec spec,
            Shader skyShader,
            bool preserveExistingRotation,
            out string logLine)
        {
            var hdriPath = $"{k_HdriFolder}/{spec.HdriFile}";
            var hdri = AssetDatabase.LoadAssetAtPath<Texture2D>(hdriPath);
            if (hdri == null)
            {
                logLine = $"  [MISSING HDRI] {spec.Key}: {hdriPath}";
                return null;
            }

            var presetPath = $"{k_AtmosphereFolder}/{spec.Key}Atmosphere.asset";
            var preset = AssetDatabase.LoadAssetAtPath<SceneAtmospherePreset>(presetPath);
            var isNew = preset == null;
            if (isNew)
            {
                preset = ScriptableObject.CreateInstance<SceneAtmospherePreset>();
                AssetDatabase.CreateAsset(preset, presetPath);
            }

            var rotation = preserveExistingRotation && !isNew ? preset.Rotation : spec.Rotation;
            var skyMatPath = $"{k_AtmosphereFolder}/{spec.Key}Skybox.mat";
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader) { name = $"{spec.Key}Skybox" };
                AssetDatabase.CreateAsset(skyMat, skyMatPath);
            }

            preset.Configure(
                hdri,
                skyMat,
                spec.Exposure,
                rotation,
                spec.FogDensity,
                spec.SunIntensity,
                spec.AmbientIntensity,
                spec.ReflectionIntensity);

            var pixels = SampleHdriLinear(hdri, k_HdriSampleWidth, k_HdriSampleHeight);
            HdriSunMath.FindBrightestUpperHemisphere(
                pixels, k_HdriSampleWidth, k_HdriSampleHeight, rotation,
                out var sunDir, out var sunColor);
            var fogColor = HdriSunMath.ComputeHorizonFogColor(
                pixels, k_HdriSampleWidth, k_HdriSampleHeight, spec.Exposure);

            preset.SetDerivedAtmosphere(sunDir, sunColor, fogColor);
            ApplyPresetToSkyboxMaterial(preset, skyMat, skyShader);
            EditorUtility.SetDirty(preset);

            var elevDeg = Mathf.Asin(Mathf.Clamp(sunDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            logLine = $"  [{spec.Key}] hdri={spec.HdriFile} | sunDir={sunDir:F3} (elev={elevDeg:F1}°) sunCol={sunColor:F3} | fog={fogColor:F3} dens={spec.FogDensity:0.000}";
            return preset;
        }

        static SceneAtmospherePreset ResolvePresetForScene(string sceneName, Shader skyShader)
        {
            if (Selection.activeObject is SceneAtmospherePreset selectedPreset)
                return selectedPreset;

            var key = "Village";
            if (sceneName.IndexOf("Hub", StringComparison.OrdinalIgnoreCase) >= 0)
                key = "Hub";
            else if (sceneName.IndexOf("Forest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     sceneName.IndexOf("Orman", StringComparison.OrdinalIgnoreCase) >= 0)
                key = "Forest";
            else if (sceneName.IndexOf("Arena", StringComparison.OrdinalIgnoreCase) >= 0)
                key = "Arena";

            var presetPath = $"{k_AtmosphereFolder}/{key}Atmosphere.asset";
            var existing = AssetDatabase.LoadAssetAtPath<SceneAtmospherePreset>(presetPath);
            if (existing != null)
                return existing;

            var spec = s_PresetSpecs.FirstOrDefault(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            return CreateOrUpdatePreset(spec, skyShader, preserveExistingRotation: true, out _);
        }

        static Material EnsureSkyboxMaterial(SceneAtmospherePreset preset, Shader skyShader)
        {
            var skyMat = preset.SkyboxMaterial;
            if (skyMat == null)
            {
                var matKey = preset.name.Replace("Atmosphere", string.Empty);
                var skyMatPath = $"{k_AtmosphereFolder}/{matKey}Skybox.mat";
                skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyMatPath);
                if (skyMat == null)
                {
                    skyMat = new Material(skyShader) { name = $"{matKey}Skybox" };
                    AssetDatabase.CreateAsset(skyMat, skyMatPath);
                }
            }

            ApplyPresetToSkyboxMaterial(preset, skyMat, skyShader);
            return skyMat;
        }

        static void ApplyPresetToSkyboxMaterial(SceneAtmospherePreset preset, Material skyMat, Shader skyShader)
        {
            skyMat.shader = skyShader;
            skyMat.SetTexture("_Tex", preset.HdriTexture);
            skyMat.SetColor("_Tint", Color.white);
            skyMat.SetFloat("_Exposure", preset.Exposure);
            skyMat.SetFloat("_Rotation", preset.Rotation);
            skyMat.SetFloat("_HorizonFogHeight", preset.HorizonFogHeight);
            skyMat.SetFloat("_HorizonFogFalloff", preset.HorizonFogFalloff);
            skyMat.SetFloat("_FogBlendStrength", preset.FogBlendStrength);
            skyMat.SetColor("_GroundColor", preset.GroundColor);
            skyMat.SetFloat("_GroundFadeRange", preset.GroundFadeRange);
            EditorUtility.SetDirty(skyMat);
        }

        static Light ApplyDirectionalSun(SceneAtmospherePreset preset, StringBuilder sb)
        {
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var dirLight = lights.FirstOrDefault(l => l.type == LightType.Directional);
            if (dirLight == null)
            {
                var go = new GameObject("Directional Light");
                dirLight = go.AddComponent<Light>();
                dirLight.type = LightType.Directional;
                sb.AppendLine("Created Directional Light.");
            }

            dirLight.transform.rotation = HdriSunMath.DirectionToLightRotation(preset.SunDirectionToSky);
            dirLight.color = preset.SunColor;
            dirLight.intensity = preset.SunIntensity;
            dirLight.lightmapBakeType = LightmapBakeType.Mixed;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 1f;
            RenderSettings.sun = dirLight;
            return dirLight;
        }

        static int ConfigurePointLights()
        {
            var count = 0;
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.type != LightType.Point)
                    continue;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.shadows = LightShadows.None;
                EditorUtility.SetDirty(light);
                count++;
            }
            return count;
        }

        static LightingSettings EnsureLightingSettings(string scenePath)
        {
            var dir = Path.GetDirectoryName(scenePath)?.Replace('\\', '/');
            var sceneName = Path.GetFileNameWithoutExtension(scenePath);
            var assetPath = $"{dir}/{sceneName}_LightingSettings.lighting";

            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(assetPath);
            if (settings == null)
            {
                settings = new LightingSettings { name = $"{sceneName}_LightingSettings" };
                AssetDatabase.CreateAsset(settings, assetPath);
            }

            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.directionalityMode = LightmapsMode.NonDirectional;
            settings.lightmapResolution = 8f;
            settings.indirectResolution = 2f;
            settings.lightmapMaxSize = 2048;
            settings.lightmapPadding = 4;
            settings.lightmapCompression = LightmapCompression.HighQuality;
            settings.ao = true;
            settings.aoMaxDistance = 0.5f;
            settings.maxBounces = 2;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 256;
            settings.environmentSampleCount = 128;
            settings.prioritizeView = true;

            EditorUtility.SetDirty(settings);
            return settings;
        }

        static void EnsureVillageFbxLightmapUvs(StringBuilder sb)
        {
            var importer = AssetImporter.GetAtPath(k_VillageFbxPath) as ModelImporter;
            if (importer == null)
            {
                sb.AppendLine($"Village FBX importer not found at {k_VillageFbxPath}");
                return;
            }

            if (!importer.generateSecondaryUV)
            {
                var sw = Stopwatch.StartNew();
                importer.generateSecondaryUV = true;
                importer.SaveAndReimport();
                sw.Stop();
                sb.AppendLine($"Enabled generateSecondaryUV on Baslangic_Koyu.fbx (reimport took {sw.Elapsed.TotalSeconds:F2}s)");
            }
            else
            {
                sb.AppendLine("Baslangic_Koyu.fbx generateSecondaryUV already enabled.");
            }

            var meshes = AssetDatabase.LoadAllAssetsAtPath(k_VillageFbxPath).OfType<Mesh>().ToList();
            var withUv2 = meshes.Count(m => m.uv2 != null && m.uv2.Length > 0);
            sb.AppendLine($"Baslangic_Koyu.fbx UV2 coverage: {withUv2}/{meshes.Count} meshes");
        }

        internal static void ConfigureGiFlags(Scene scene, StringBuilder sb)
        {
            var included = 0;
            var excludedTrees = 0;
            var excludedNpcs = 0;
            var excludedSmallProps = 0;
            var excludedOther = 0;
            var batchingDisabled = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
                        continue;

                    var go = renderer.gameObject;
                    var hasDynamicShader = HasShaderPrefix(renderer, FoliageMaterialSetup.FoliageShaderName) ||
                                           HasShaderPrefix(renderer, FoliageMaterialSetup.EmissiveFlickerShaderName);

                    if (hasDynamicShader && FoliageMaterialSetup.DisableStaticBatching(go))
                        batchingDisabled++;

                    var reason = GetGiExclusionReason(renderer);
                    var flags = GameObjectUtility.GetStaticEditorFlags(go);
                    if (reason != null)
                    {
                        flags &= ~StaticEditorFlags.ContributeGI;
                        if (reason == "tree")
                            flags |= StaticEditorFlags.ReflectionProbeStatic;
                        else
                            flags &= ~StaticEditorFlags.ReflectionProbeStatic;
                        GameObjectUtility.SetStaticEditorFlags(go, flags);
                        if (renderer is MeshRenderer mr)
                            mr.receiveGI = ReceiveGI.LightProbes;

                        switch (reason)
                        {
                            case "tree": excludedTrees++; break;
                            case "npc": excludedNpcs++; break;
                            case "small": excludedSmallProps++; break;
                            default: excludedOther++; break;
                        }
                    }
                    else
                    {
                        flags |= StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic;
                        GameObjectUtility.SetStaticEditorFlags(go, flags);
                        if (renderer is MeshRenderer mr)
                            mr.receiveGI = ReceiveGI.Lightmaps;
                        included++;
                    }
                }
            }

            sb.AppendLine($"GI flags: contribute={included}, excluded={excludedTrees + excludedNpcs + excludedSmallProps + excludedOther} (trees={excludedTrees}, npcs={excludedNpcs}, small={excludedSmallProps}, other={excludedOther}), batchingCleared={batchingDisabled}");
        }

        static string GetGiExclusionReason(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer)
                return "npc";

            if (!renderer.enabled)
                return "other";

            if (renderer.GetComponentInParent<Animator>() != null)
                return "npc";

            var name = renderer.gameObject.name;
            if (HasShaderPrefix(renderer, FoliageMaterialSetup.FoliageShaderName) ||
                HierarchyNameContains(renderer.transform, "Tree"))
                return "tree";

            if (HierarchyNameContains(renderer.transform, "XR Origin") ||
                HierarchyNameContains(renderer.transform, "Karakter") ||
                HierarchyNameContains(renderer.transform, "NPC") ||
                HierarchyNameContains(renderer.transform, "TargetDummy") ||
                HierarchyNameContains(renderer.transform, "SwordPlaceholder") ||
                HierarchyNameContains(renderer.transform, "Player"))
                return "other";

            foreach (var mat in renderer.sharedMaterials)
            {
                if (mat == null) continue;
                var mn = mat.name;
                if (mn.Equals("M_Collider", StringComparison.OrdinalIgnoreCase))
                    return "other";
                if (mn.StartsWith("M_Potion", StringComparison.OrdinalIgnoreCase) ||
                    mn.StartsWith("M_Brew", StringComparison.OrdinalIgnoreCase) ||
                    mn.StartsWith("M_Book", StringComparison.OrdinalIgnoreCase))
                    return "small";
            }

            var size = renderer.bounds.size;
            var maxAxis = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (maxAxis < k_SmallPropBoundsThreshold)
                return "small";

            // Non-static emissive flicker lanterns/embers/crystals stay on probes so they don't bloat tiny UV islands.
            if (name.IndexOf("LanternGlass", StringComparison.OrdinalIgnoreCase) >= 0)
                return "small";

            return null;
        }

        static int BuildLightProbes(Scene scene, StringBuilder sb)
        {
            Physics.SyncTransforms();

            var pointLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(l => l.type == LightType.Point)
                .ToList();

            // Village bounds centered on point lights + key structures (buildings/stalls/plaza/fountain).
            var hasBounds = false;
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var l in pointLights)
            {
                if (!hasBounds) { bounds = new Bounds(l.transform.position, Vector3.zero); hasBounds = true; }
                else bounds.Encapsulate(l.transform.position);
            }

            var villageRenderers = new List<Renderer>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!(r is MeshRenderer)) continue;
                    var n = r.name;
                    if (HierarchyNameContains(r.transform, "Tree") ||
                        n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    if (n.IndexOf("Plaza", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Fountain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Stall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Iksirci", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Buyucu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Demirci", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Zirhci", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Gate", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        villageRenderers.Add(r);
                        if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                        else bounds.Encapsulate(r.bounds);
                    }
                }
            }

            if (!hasBounds)
            {
                bounds = new Bounds(new Vector3(-31f, 0f, -52f), new Vector3(40f, 10f, 40f));
            }
            else
            {
                bounds.Expand(new Vector3(6f, 0f, 6f));
            }

            // Fallback ground Y from Plaza/Ground renderer if collider raycasts miss.
            var fallbackGroundY = 0f;
            var plazaRenderer = villageRenderers.FirstOrDefault(r => r.name.IndexOf("Plaza", StringComparison.OrdinalIgnoreCase) >= 0);
            if (plazaRenderer != null)
                fallbackGroundY = plazaRenderer.bounds.max.y;

            var castStartY = bounds.max.y + 20f;
            var castDistance = (bounds.size.y) + 45f;

            var positions = new List<Vector3>();
            var spacing = 3.0f;
            var colliderHits = 0;
            var fallbackHits = 0;

            while (spacing <= 8.0f)
            {
                positions.Clear();
                colliderHits = 0;
                fallbackHits = 0;

                var minX = bounds.min.x;
                var maxX = bounds.max.x;
                var minZ = bounds.min.z;
                var maxZ = bounds.max.z;

                for (var x = minX; x <= maxX; x += spacing)
                {
                    for (var z = minZ; z <= maxZ; z += spacing)
                    {
                        var groundY = SampleGroundY(x, z, castStartY, castDistance, fallbackGroundY, out var hitCollider);
                        if (hitCollider) colliderHits++; else fallbackHits++;
                        positions.Add(new Vector3(x, groundY + 0.4f, z));
                        positions.Add(new Vector3(x, groundY + 2.2f, z));
                    }
                }

                // Denser ring around each point light (shop fronts/stalls/lanterns).
                foreach (var l in pointLights)
                {
                    var lp = l.transform.position;
                    for (var i = 0; i < 4; i++)
                    {
                        var ang = i * (Mathf.PI * 0.5f);
                        var px = lp.x + Mathf.Cos(ang) * 1.5f;
                        var pz = lp.z + Mathf.Sin(ang) * 1.5f;
                        var groundY = SampleGroundY(px, pz, castStartY, castDistance, fallbackGroundY, out _);
                        TryAddDeduped(positions, new Vector3(px, groundY + 0.4f, pz), 1.2f);
                        TryAddDeduped(positions, new Vector3(px, groundY + 2.0f, pz), 1.2f);
                    }
                }

                if (positions.Count < k_MaxLightProbes)
                    break;
                spacing += 0.5f;
            }

            if (positions.Count >= k_MaxLightProbes)
                positions.RemoveRange(k_MaxLightProbes - 1, positions.Count - (k_MaxLightProbes - 1));

            var go = FindOrCreateRoot(scene, k_LightProbeGroupName);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var group = go.GetComponent<LightProbeGroup>();
            if (group == null)
                group = go.AddComponent<LightProbeGroup>();
            group.probePositions = positions.ToArray();
            EditorUtility.SetDirty(group);

            sb.AppendLine($"  Probe bounds center={bounds.center:F1} size={bounds.size:F1}, spacing={spacing:0.0}m, colliderHits={colliderHits}, fallbackHits={fallbackHits}, fallbackY={fallbackGroundY:F2}");
            return positions.Count;
        }

        static float SampleGroundY(float x, float z, float castStartY, float castDistance, float fallbackY, out bool hitCollider)
        {
            var hits = Physics.RaycastAll(new Vector3(x, castStartY, z), Vector3.down, castDistance);
            if (hits != null && hits.Length > 0)
            {
                var bestY = float.MaxValue;
                var found = false;
                foreach (var hit in hits)
                {
                    if (hit.collider == null || hit.normal.y < 0.6f)
                        continue;
                    if (HierarchyNameContains(hit.collider.transform, "Tree") ||
                        HierarchyNameContains(hit.collider.transform, "Roof") ||
                        HierarchyNameContains(hit.collider.transform, "Canopy"))
                        continue;

                    var isGroundLike = hit.collider.name.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       hit.collider.name.IndexOf("Plaza", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       hit.collider.name.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       hit.collider.name.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       hit.collider.name.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (isGroundLike)
                    {
                        hitCollider = true;
                        return hit.point.y;
                    }

                    if (hit.point.y < bestY)
                    {
                        bestY = hit.point.y;
                        found = true;
                    }
                }

                if (found)
                {
                    hitCollider = true;
                    return bestY;
                }
            }

            hitCollider = false;
            return fallbackY;
        }

        static void TryAddDeduped(List<Vector3> list, Vector3 candidate, float minDist)
        {
            var sqrMin = minDist * minDist;
            for (var i = 0; i < list.Count; i++)
            {
                if ((list[i] - candidate).sqrMagnitude < sqrMin)
                    return;
            }
            list.Add(candidate);
        }

        static void BuildReflectionProbes(Scene scene, SceneAtmospherePreset preset, StringBuilder sb)
        {
            var layouts = new List<ReflectionProbeLayout>();
            if (preset.ReflectionProbes != null && preset.ReflectionProbes.Count > 0)
            {
                layouts.AddRange(preset.ReflectionProbes.Take(k_MaxReflectionProbes));
            }
            else
            {
                layouts = DeriveVillageReflectionProbes(scene);
                preset.SetReflectionProbes(layouts);
                EditorUtility.SetDirty(preset);
            }

            var rootGo = FindOrCreateRoot(scene, k_ReflectionProbeRootName);
            rootGo.transform.position = Vector3.zero;
            rootGo.transform.rotation = Quaternion.identity;

            // Remove stale probes not in layout so rebuild is strictly idempotent.
            var desiredNames = new HashSet<string>(layouts.Select(l => l.Name), StringComparer.Ordinal);
            var existingChildren = new List<Transform>();
            for (var i = 0; i < rootGo.transform.childCount; i++)
                existingChildren.Add(rootGo.transform.GetChild(i));
            foreach (var child in existingChildren)
            {
                if (!desiredNames.Contains(child.name))
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }

            sb.AppendLine($"ReflectionProbes ({layouts.Count}, max {k_MaxReflectionProbes}):");
            foreach (var layout in layouts)
            {
                var childTf = rootGo.transform.Find(layout.Name);
                var probeGo = childTf != null ? childTf.gameObject : new GameObject(layout.Name);
                probeGo.transform.SetParent(rootGo.transform, false);
                probeGo.transform.position = layout.Position;

                var probe = probeGo.GetComponent<ReflectionProbe>();
                if (probe == null)
                    probe = probeGo.AddComponent<ReflectionProbe>();

                probe.mode = ReflectionProbeMode.Baked;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.resolution = layout.Resolution > 0 ? layout.Resolution : 128;
                probe.hdr = true;
                probe.boxProjection = layout.BoxProjection;
                probe.size = layout.Size;
                probe.center = Vector3.zero;
                probe.importance = layout.Importance;
                probe.blendDistance = layout.BlendDistance;
                probe.clearFlags = ReflectionProbeClearFlags.Skybox;
                probe.nearClipPlane = 0.2f;
                probe.farClipPlane = 150f;
                EditorUtility.SetDirty(probe);

                sb.AppendLine($"  [{layout.Name}] pos={layout.Position:F2} size={layout.Size:F1} res={probe.resolution} boxProj={probe.boxProjection}");
            }
        }

        static List<ReflectionProbeLayout> DeriveVillageReflectionProbes(Scene scene)
        {
            var layouts = new List<ReflectionProbeLayout>();
            var allRenderers = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false))
                .ToList();

            // 1. Main street / plaza probe
            var plaza = allRenderers.FirstOrDefault(r => r.name.IndexOf("Plaza", StringComparison.OrdinalIgnoreCase) >= 0)
                        ?? allRenderers.FirstOrDefault(r => r.name.IndexOf("Fountain", StringComparison.OrdinalIgnoreCase) >= 0);
            var plazaCenter = plaza != null ? new Vector3(plaza.bounds.center.x, plaza.bounds.max.y + 2.5f, plaza.bounds.center.z) : new Vector3(-31f, 2.5f, -52f);
            layouts.Add(new ReflectionProbeLayout("RP_MainPlaza", plazaCenter, new Vector3(38f, 12f, 44f), 128, true, 1, 2.0f));

            // Up to 3 shop/stall fronts
            var shopKeywords = new[] { "Iksirci", "Buyucu", "Demirci" };
            foreach (var kw in shopKeywords)
            {
                if (layouts.Count >= k_MaxReflectionProbes)
                    break;

                var matching = allRenderers.Where(r => r.name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                if (matching.Count == 0)
                    continue;

                var b = matching[0].bounds;
                for (var i = 1; i < matching.Count; i++)
                    b.Encapsulate(matching[i].bounds);

                var center = new Vector3(b.center.x, b.min.y + 1.8f, b.center.z);
                var size = new Vector3(Mathf.Max(b.size.x + 5f, 8f), Mathf.Max(b.size.y + 4f, 6f), Mathf.Max(b.size.z + 5f, 8f));
                layouts.Add(new ReflectionProbeLayout($"RP_{kw}", center, size, 128, true, 2, 1.5f));
            }

            return layouts;
        }

        static void EnsureGlobalVolume(StringBuilder sb)
        {
            var scene = SceneManager.GetActiveScene();
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(k_PcGlobalVolumePath);
            if (profile == null)
            {
                sb.AppendLine($"WARNING: VolumeProfile not found at {k_PcGlobalVolumePath}");
                return;
            }

            var go = FindOrCreateRoot(scene, k_GlobalVolumeName);
            var volume = go.GetComponent<Volume>();
            if (volume == null)
                volume = go.AddComponent<Volume>();

            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
            sb.AppendLine($"Global Volume '{k_GlobalVolumeName}': profile={k_PcGlobalVolumePath}, priority=0");
        }

        static void LogPotionShelfPosition(Scene scene, StringBuilder sb)
        {
            var pots = new List<Renderer>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (r.name.IndexOf("Iksirci_Pot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.sharedMaterials.Any(m => m != null && m.name.StartsWith("M_Potion", StringComparison.OrdinalIgnoreCase)))
                    {
                        pots.Add(r);
                    }
                }
            }

            if (pots.Count == 0)
                return;

            var b = pots[0].bounds;
            for (var i = 1; i < pots.Count; i++)
                b.Encapsulate(pots[i].bounds);

            sb.AppendLine($"Iksirci potion cluster: count={pots.Count}, center={b.center:F2}, size={b.size:F2}");
        }

        internal static Color[] SampleHdriLinear(Texture2D hdri, int width, int height)
        {
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            var readback = new Texture2D(width, height, TextureFormat.RGBAFloat, mipChain: false, linear: true);
            try
            {
                Graphics.Blit(hdri, rt);
                RenderTexture.active = rt;
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, recalculateMipMaps: false);
                readback.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                return readback.GetPixels();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(readback);
            }
        }

        static GameObject FindOrCreateRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.Equals(name, StringComparison.Ordinal))
                    return root;
            }

            return new GameObject(name);
        }

        static bool HasShaderPrefix(Renderer renderer, string shaderName)
        {
            foreach (var mat in renderer.sharedMaterials)
            {
                if (mat != null && mat.shader != null &&
                    mat.shader.name.Equals(shaderName, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        static bool HierarchyNameContains(Transform tf, string token)
        {
            while (tf != null)
            {
                if (tf.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                tf = tf.parent;
            }
            return false;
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
    }
}
