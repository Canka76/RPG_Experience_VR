using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LightSouls.Quest;
using LightSouls.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Applies a <see cref="SceneLook"/> to a story scene: sky, sun/moon, ambient, fog, LightingSettings, the PC grade
    /// volume, ambient particles, GI hygiene (dynamic objects on light probes, nothing left without indirect light),
    /// fire flicker on realtime fire lights, the URP line material for XR rays, and scene-specific focal lights.
    /// Idempotent: everything it creates sits under roots named GFX_* that are rebuilt, and every value is absolute.
    /// The story builders call <see cref="ApplyToActiveScene"/> before they save, so a rebuild keeps the look.
    /// Baking is separate (<c>LightSouls/Graphics/Bake Active Scene</c>): changed sun, ambient or bake settings need it.
    /// </summary>
    public static class SceneLookDirector
    {
        const string k_LookFolder = "Assets/LightSouls/Rendering/Looks";
        const string k_HdriFolder = "Assets/ThirdParty/PolyHaven/HDRI/";
        const string k_SkyShader = "LightSouls/Skybox HDRI Fog";
        const string k_PcGlobalVolume = "Assets/LightSouls/Rendering/PC_GlobalVolume.asset";
        const string k_ReferenceHdri = k_HdriFolder + "kloofendal_overcast_puresky_4k.hdr";

        const string k_NightSky = k_HdriFolder + "kloppenheim_02_puresky_4k.hdr";
        const string k_DuskSky = k_HdriFolder + "evening_road_01_puresky_4k.hdr";
        const string k_OvercastSky = k_HdriFolder + "kloofendal_overcast_puresky_4k.hdr";

        const string k_AmbienceRoot = "GFX_Ambience";
        const string k_GradeVolumeName = "GFX_LookGrade";
        const string k_BaseVolumeName = "PC Post";
        const float k_GradeVolumePriority = 10f;
        const int k_HdriSampleWidth = 128, k_HdriSampleHeight = 64;

        public static readonly string[] StoryScenes =
        {
            "Assets/LightSouls/Scenes/MainMenu.unity",
            "Assets/Sahne Dosyaları/AnaScene.unity",
            "Assets/LightSouls/Scenes/Hub.unity",
            "Assets/LightSouls/Scenes/WolfArena.unity",
            "Assets/LightSouls/Scenes/Dungeon.unity",
        };

        // ------------------------------------------------------------------ menu
        [MenuItem("LightSouls/Graphics/Apply Look (Active Scene)")]
        static void ApplyMenu()
        {
            var report = ApplyToActiveScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log(report);
        }

        [MenuItem("LightSouls/Graphics/Apply Looks To All Story Scenes")]
        static void ApplyAllMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Debug.Log(ApplyToAllStoryScenes());
        }

        [MenuItem("LightSouls/Graphics/Reset Looks To Defaults")]
        static void ResetMenu()
        {
            foreach (var key in new[] { "Village", "Hub", "WolfArena", "Dungeon", "MainMenu" })
                LoadOrCreateLook(key, reset: true);
            AssetDatabase.SaveAssets();
            Debug.Log("[Look] Looks reset to defaults. Apply them to the scenes, then bake.");
        }

        [MenuItem("LightSouls/Graphics/Bake Active Scene Lighting")]
        static void BakeMenu() => SceneAtmosphereBuilder.BakeActiveSceneLighting();

        /// <summary>Opens, applies and saves every story scene. Returns the combined report.</summary>
        public static string ApplyToAllStoryScenes()
        {
            var sb = new StringBuilder();
            foreach (var path in StoryScenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                sb.AppendLine(ApplyToActiveScene());
                EditorSceneManager.SaveScene(scene);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ apply
        /// <summary>Applies the active scene's look. Marks the scene dirty but does not save it.</summary>
        public static string ApplyToActiveScene() => ApplyToActiveScene(null);

        /// <summary>Applies the look <paramref name="lookKey"/> (Village, Hub, WolfArena, Dungeon, MainMenu), or the active scene's own.</summary>
        public static string ApplyToActiveScene(string lookKey)
        {
            var scene = SceneManager.GetActiveScene();
            var key = lookKey ?? LookKeyFor(scene.name);
            if (key == null)
                return $"[Look] No look for scene '{scene.name}'.";

            var look = LoadOrCreateLook(key, reset: false);
            var sb = new StringBuilder($"[Look] {scene.name} <- {key}Look\n");

            var skyShader = Shader.Find(k_SkyShader);
            var sky = look.Hdri != null && skyShader != null ? SkyMaterial($"{key}_Sky", look.Hdri, look.SkyExposure, look.SkyTint, look) : null;
            var sun = ApplySun(look, sb);
            ApplyEnvironment(look, sky, sun, sb);
            ApplyLightingSettings(look, sb);
            ApplyWeather(key, look, sky, sb);
            ApplyGiHygiene(scene, sb);
            ApplyXrLineMaterial(sb);
            ApplyFireFlicker(sb);
            ApplySceneLights(key, sb);
            ApplyGradeVolume(scene, key, look, sb);
            ApplyAmbience(scene, look, sb);
            var tints = MaterialFixes.FixSunTempleTints();
            if (tints.Length > 0)
                sb.AppendLine("  materials: " + tints);

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            return sb.ToString();
        }

        static string LookKeyFor(string sceneName)
        {
            switch (sceneName)
            {
                case "AnaScene": return "Village";
                case "Hub": return "Hub";
                case "WolfArena": return "WolfArena";
                case "Dungeon": return "Dungeon";
                case "MainMenu": return "MainMenu";
                default: return null;
            }
        }

        // ------------------------------------------------------------------ sky, sun, ambient, fog
        static Material SkyMaterial(string name, Texture2D hdri, float exposure, Color tint, SceneLook look)
        {
            EnsureHdriImport(hdri);
            var path = $"{k_LookFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(k_SkyShader)) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(k_SkyShader);
            mat.SetTexture("_Tex", hdri);
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Rotation", look.SkyRotation);
            mat.SetFloat("_HorizonFogHeight", look.HorizonFogHeight);
            mat.SetFloat("_HorizonFogFalloff", look.HorizonFogFalloff);
            mat.SetFloat("_FogBlendStrength", 1f);
            mat.SetColor("_GroundColor", look.SkyGroundColor);
            mat.SetFloat("_GroundFadeRange", 0.08f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Light ApplySun(SceneLook look, StringBuilder sb)
        {
            var sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(l => l.type == LightType.Directional);
            if (!look.HasSun)
            {
                if (sun != null)
                {
                    sun.enabled = false;
                    EditorUtility.SetDirty(sun);
                }
                sb.AppendLine("  sun: none");
                return null;
            }

            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            var rotation = Quaternion.Euler(look.SunPitch, look.SunYaw, 0f);
            if (look.SunFromHdri && look.Hdri != null)
            {
                var pixels = SceneAtmosphereBuilder.SampleHdriLinear(look.Hdri, k_HdriSampleWidth, k_HdriSampleHeight);
                HdriSunMath.FindBrightestUpperHemisphere(pixels, k_HdriSampleWidth, k_HdriSampleHeight, look.SkyRotation, out var dir, out _);
                // A sky light lower than a few degrees would graze every surface: keep it at least 12° up.
                if (dir.y < 0.21f)
                    dir = new Vector3(dir.x, 0.21f, dir.z).normalized;
                rotation = HdriSunMath.DirectionToLightRotation(dir);
            }

            sun.enabled = true;
            sun.transform.rotation = rotation;
            sun.color = look.SunColor;
            sun.intensity = look.SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = look.SunShadowStrength;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            RenderSettings.sun = sun;
            EditorUtility.SetDirty(sun);
            sb.AppendLine($"  sun: {sun.name} euler={rotation.eulerAngles:F0} #{ColorUtility.ToHtmlStringRGB(look.SunColor)} ×{look.SunIntensity:0.00}");
            return sun;
        }

        static void ApplyEnvironment(SceneLook look, Material sky, Light sun, StringBuilder sb)
        {
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = look.AmbientMode;
            RenderSettings.ambientSkyColor = look.AmbientSky;
            RenderSettings.ambientEquatorColor = look.AmbientEquator;
            RenderSettings.ambientGroundColor = look.AmbientGround;
            RenderSettings.ambientLight = look.AmbientSky;
            RenderSettings.ambientIntensity = look.AmbientIntensity;
            RenderSettings.defaultReflectionMode = sky != null ? DefaultReflectionMode.Skybox : DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = look.ReflectionIntensity;

            var fog = look.FogColor;
            if (look.FogFromHorizon && look.Hdri != null)
            {
                var pixels = SceneAtmosphereBuilder.SampleHdriLinear(look.Hdri, k_HdriSampleWidth, k_HdriSampleHeight);
                fog = HdriSunMath.ComputeHorizonFogColor(pixels, k_HdriSampleWidth, k_HdriSampleHeight, look.SkyExposure) * look.FogColor;
                fog.a = 1f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = look.FogDensity;
            RenderSettings.sun = sun;
            DynamicGI.UpdateEnvironment();
            sb.AppendLine($"  sky: {(sky != null ? look.Hdri.name : "none")} exp={look.SkyExposure:0.00}; ambient {look.AmbientMode}; fog #{ColorUtility.ToHtmlStringRGB(fog)} d={look.FogDensity:0.000}");
        }

        static void ApplyLightingSettings(SceneLook look, StringBuilder sb)
        {
            if (!Lightmapping.TryGetLightingSettings(out var settings) || settings == null)
            {
                sb.AppendLine("  lighting settings: none (realtime-only scene)");
                return;
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.lightmapResolution = look.LightmapResolution;
            settings.lightmapMaxSize = look.LightmapMaxSize;
            settings.directionalityMode = look.DirectionalLightmaps ? LightmapsMode.CombinedDirectional : LightmapsMode.NonDirectional;
            settings.ao = true;
            settings.aoMaxDistance = look.BakedAoDistance;
            settings.aoExponentDirect = 0f;
            settings.aoExponentIndirect = 1f;
            settings.maxBounces = look.Bounces;
            settings.directSampleCount = 32;
            settings.indirectSampleCount = 256;
            settings.environmentSampleCount = 128;
            settings.lightmapCompression = LightmapCompression.HighQuality;
            settings.lightmapPadding = 4;
            settings.filteringMode = LightingSettings.FilterMode.Auto;
            EditorUtility.SetDirty(settings);
            sb.AppendLine($"  bake: {settings.name} res={look.LightmapResolution} max={look.LightmapMaxSize} dir={look.DirectionalLightmaps} ao={look.BakedAoDistance} bounces={look.Bounces}");
        }

        static void ApplyWeather(string key, SceneLook look, Material sky, StringBuilder sb)
        {
            var weather = Object.FindFirstObjectByType<QuestWeather>(FindObjectsInactive.Include);
            if (weather == null)
                return;

            var gloomyHdri = look.GloomyHdri != null ? look.GloomyHdri : look.Hdri;
            var gloomySky = gloomyHdri != null ? SkyMaterial($"{key}_GloomySky", gloomyHdri, look.GloomyExposure, look.GloomyTint, look) : sky;
            var so = new SerializedObject(weather);
            so.FindProperty("m_GloomySky").objectReferenceValue = gloomySky;
            so.FindProperty("m_GloomyFogColor").colorValue = look.GloomyFogColor;
            so.FindProperty("m_GloomyFogDensity").floatValue = look.GloomyFogDensity;
            so.FindProperty("m_GloomySunColor").colorValue = look.GloomySunColor;
            so.FindProperty("m_SunScale").floatValue = look.GloomySunScale;
            so.FindProperty("m_AmbientScale").floatValue = look.GloomyAmbientScale;
            so.ApplyModifiedPropertiesWithoutUndo();
            sb.AppendLine($"  story weather: gloomy sky {(gloomyHdri != null ? gloomyHdri.name : "-")} fog #{ColorUtility.ToHtmlStringRGB(look.GloomyFogColor)} d={look.GloomyFogDensity:0.000}");
        }

        // ------------------------------------------------------------------ GI hygiene
        /// <summary>
        /// Moving, grabbable, animated and AI objects must never be lightmap-static; and anything that is not in a lightmap
        /// must take its indirect light from probes, or it renders black in shade (the forest's SunTemple rocks did).
        /// </summary>
        static void ApplyGiHygiene(Scene scene, StringBuilder sb)
        {
            int madeDynamic = 0, toProbes = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var go = r.gameObject;
                    var flags = GameObjectUtility.GetStaticEditorFlags(go);
                    if (IsDynamic(r.transform))
                    {
                        const StaticEditorFlags mustClear = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic;
                        if ((flags & mustClear) != 0)
                        {
                            GameObjectUtility.SetStaticEditorFlags(go, flags & ~mustClear);
                            flags &= ~mustClear;
                            madeDynamic++;
                        }
                    }

                    if ((flags & StaticEditorFlags.ContributeGI) == 0 && r.receiveGI != ReceiveGI.LightProbes)
                    {
                        r.receiveGI = ReceiveGI.LightProbes;
                        if (r.lightProbeUsage == LightProbeUsage.Off)
                            r.lightProbeUsage = LightProbeUsage.BlendProbes;
                        EditorUtility.SetDirty(r);
                        toProbes++;
                    }
                }
            }
            sb.AppendLine($"  GI hygiene: {madeDynamic} dynamic objects un-static'd, {toProbes} non-lightmapped renderers moved to light probes");
        }

        /// <summary>
        /// Something that moves at runtime. Not: an Animator without a controller (model import leaves one on FBX roots),
        /// or a non-grab interactable such as a teleport area (the village root is one: its houses are as static as it gets).
        /// </summary>
        /// <summary>
        /// Repair: re-runs the atmosphere builder's original GI classification (what made the village lightmap-static),
        /// then this director's hygiene. Used once after an earlier hygiene rule wrongly treated teleport areas as moving.
        /// </summary>
        public static string RestoreBakedGiFlags()
        {
            var scene = SceneManager.GetActiveScene();
            var sb = new StringBuilder($"[Look] GI flags restored in {scene.name}\n");
            SceneAtmosphereBuilder.ConfigureGiFlags(scene, sb);
            ApplyGiHygiene(scene, sb);
            EditorSceneManager.MarkSceneDirty(scene);
            return sb.ToString();
        }

        /// <summary>Makes every renderer on GameObjects named <paramref name="name"/> lightmap-static again (repair).</summary>
        public static string SetLightmapStatic(string name)
        {
            var count = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r.gameObject.name != name)
                    continue;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                r.receiveGI = ReceiveGI.Lightmaps;
                EditorUtility.SetDirty(r);
                count++;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            return $"{count} renderers named '{name}' are lightmap-static";
        }

        static bool IsDynamic(Transform t)
        {
            if (t.GetComponentInParent<Rigidbody>(true) != null ||
                t.GetComponentInParent<NavMeshAgent>(true) != null ||
                t.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>(true) != null)
                return true;

            foreach (var animator in t.GetComponentsInParent<Animator>(true))
                if (animator.runtimeAnimatorController != null)
                    return true;

            // Grabbables move; other interactables (teleport areas, signs, door triggers) are part of the set.
            return t.GetComponentInParent<XRGrabInteractable>(true) != null;
        }

        // ------------------------------------------------------------------ XR rays: URP material instead of Built-in Default-Line
        static void ApplyXrLineMaterial(StringBuilder sb)
        {
            var count = 0;
            Material urpLine = null;
            foreach (var line in Object.FindObjectsByType<LineRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mat = line.sharedMaterial;
                if (mat != null && mat.shader != null && !mat.shader.name.StartsWith("Legacy Shaders/", StringComparison.Ordinal))
                    continue;
                urpLine ??= ParticleMaterial("M_XRLine_URP", null, additive: false);
                line.sharedMaterial = urpLine;
                EditorUtility.SetDirty(line);
                count++;
            }
            if (count > 0)
                sb.AppendLine($"  XR lines: {count} LineRenderers moved from Built-in Default-Line to {urpLine.name}");
        }

        // ------------------------------------------------------------------ lights
        static void ApplyFireFlicker(StringBuilder sb)
        {
            var count = 0;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional || light.lightmapBakeType == LightmapBakeType.Baked)
                    continue;
                var n = PathOf(light.transform);
                if (n.IndexOf("Fire", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Forge", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Torch", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("Lantern", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (light.GetComponent<LightFlicker>() == null)
                {
                    light.gameObject.AddComponent<LightFlicker>();
                    count++;
                }
            }
            if (count > 0)
                sb.AppendLine($"  flicker: added to {count} realtime fire lights");
        }

        static readonly Color k_Torchlight = new Color(1f, 0.67f, 0.32f);      // #FFAB52
        static readonly Color k_ForgeFire = new Color(1f, 0.41f, 0.18f);       // #FF692E

        /// <summary>Scene-specific focal lights. Absolute values only, so re-running never compounds.</summary>
        static void ApplySceneLights(string key, StringBuilder sb)
        {
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var changed = 0;
            foreach (var light in lights)
            {
                if (light.type != LightType.Point)
                    continue;
                var path = PathOf(light.transform);
                switch (key)
                {
                    case "Hub" when path.EndsWith("Forge Light", StringComparison.Ordinal):
                        // The workshop's focal point: realtime so it flickers and (on PC) casts soft shadows.
                        light.lightmapBakeType = LightmapBakeType.Mixed;
                        light.color = k_ForgeFire;
                        light.intensity = 6f;
                        light.range = 10f;
                        light.shadows = LightShadows.Soft;
                        if (light.GetComponent<LightFlicker>() == null)
                            light.gameObject.AddComponent<LightFlicker>();
                        changed++;
                        break;
                    case "Hub" when path.Contains("/Torches/"):
                        // With a roof on, the wall torches carry the room's edges: reach the middle of the 19 m floor.
                        light.color = k_Torchlight;
                        light.intensity = 3.5f;
                        light.range = 8.5f;
                        changed++;
                        break;
                    case "Dungeon" when path.Contains("/Torch/"):
                        // Keep the builder's warm vs evil (violet) colour; raise reach so the corridors stay navigable.
                        light.intensity = 4f;
                        light.range = 11f;
                        ClearTorchLight(light);
                        changed++;
                        break;
                    case "WolfArena" when path.EndsWith("Fire Light", StringComparison.Ordinal):
                        light.color = k_ForgeFire;
                        light.intensity = 4.5f;
                        light.range = 11f;
                        changed++;
                        break;
                }
                EditorUtility.SetDirty(light);
            }
            if (changed > 0)
                sb.AppendLine($"  scene lights: {changed} focal/torch lights set");
        }

        /// <summary>
        /// The kit torch's light sits inside its own bracket, hard against the wall: with baked soft shadows the
        /// lightmapper finds it fully occluded and the torch lights nothing. Moves it just in front of the flame
        /// (the torch's local -X faces the corridor, see DungeonBuilder.AddTorches). Idempotent: always measured
        /// from the torch's renderers, never from the light's current position.
        /// </summary>
        static void ClearTorchLight(Light light)
        {
            var torch = light.transform.parent;
            while (torch != null && torch.name != "Torch")
                torch = torch.parent;
            if (torch == null)
                return;
            var renderers = torch.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers)
                bounds.Encapsulate(r.bounds);

            var inward = -torch.right;
            inward.y = 0f;
            if (inward.sqrMagnitude < 1e-4f)
                return;
            inward.Normalize();
            var reach = Mathf.Abs(Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(inward.x), 0f, Mathf.Abs(inward.z))));
            var position = bounds.center + inward * (reach + k_TorchLightClearance);
            position.y = bounds.max.y;
            light.transform.position = position;
        }

        const float k_TorchLightClearance = 0.25f;

        // ------------------------------------------------------------------ PC grade
        static void ApplyGradeVolume(Scene scene, string key, SceneLook look, StringBuilder sb)
        {
            // The shared base volume (tonemapping, bloom) must exist in every scene; the main menu had none.
            var baseProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(k_PcGlobalVolume);
            if (baseProfile != null && Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None).All(v => v.sharedProfile != baseProfile))
            {
                var baseVolume = new GameObject(k_BaseVolumeName).AddComponent<Volume>();
                baseVolume.isGlobal = true;
                baseVolume.sharedProfile = baseProfile;
                sb.AppendLine("  added base PC Post volume");
            }

            var path = $"{k_LookFolder}/{key}_Grade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            var tonemap = Component<Tonemapping>(profile);
            tonemap.mode.Override(TonemappingMode.Neutral);   // closest to the Quest's untonemapped image: one look on both

            var wb = Component<WhiteBalance>(profile);
            wb.temperature.Override(look.Temperature);
            wb.tint.Override(look.Tint);

            var ca = Component<ColorAdjustments>(profile);
            ca.postExposure.Override(look.PostExposure);
            ca.contrast.Override(look.Contrast);
            ca.saturation.Override(look.Saturation);
            ca.colorFilter.Override(look.ColorFilter);

            var bloom = Component<Bloom>(profile);
            bloom.intensity.Override(look.BloomIntensity);
            bloom.threshold.Override(look.BloomThreshold);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);

            var smh = Component<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(TintToSmh(look.ShadowsTint));
            smh.highlights.Override(TintToSmh(look.HighlightsTint));

            EditorUtility.SetDirty(profile);

            var go = scene.GetRootGameObjects().FirstOrDefault(r => r.name == k_GradeVolumeName) ?? new GameObject(k_GradeVolumeName);
            if (!go.TryGetComponent<Volume>(out var volume))
                volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = k_GradeVolumePriority;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
            sb.AppendLine($"  grade: {path} (Neutral, WB {look.Temperature:0}/{look.Tint:0}, contrast {look.Contrast:0}, sat {look.Saturation:0}, bloom {look.BloomIntensity:0.00}@{look.BloomThreshold:0.00})");
        }

        static T Component<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var c))
            {
                c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            c.active = true;
            return c;
        }

        /// <summary>A colour tint as a Shadows/Midtones/Highlights trackball value (rgb tint, w = 0 brightness).</summary>
        static Vector4 TintToSmh(Color tint) => new Vector4(tint.r, tint.g, tint.b, 0f);

        // ------------------------------------------------------------------ ambient particles
        static void ApplyAmbience(Scene scene, SceneLook look, StringBuilder sb)
        {
            foreach (var old in scene.GetRootGameObjects().Where(r => r.name == k_AmbienceRoot))
                Object.DestroyImmediate(old);
            if (look.Ambience == SceneLook.AmbienceKind.None || look.AmbienceCount <= 0)
                return;

            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            var start = origin != null ? origin.transform.position + Vector3.up * 1.2f : Vector3.up * 1.2f;

            var go = new GameObject(k_AmbienceRoot);
            go.transform.position = start;
            go.AddComponent<AmbienceFollow>();
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            float lifeMin, lifeMax, sizeMin, sizeMax, noise, rise;
            switch (look.Ambience)
            {
                case SceneLook.AmbienceKind.Dust:      lifeMin = 8f; lifeMax = 14f; sizeMin = 0.006f; sizeMax = 0.016f; noise = 0.04f; rise = 0.005f; break;
                case SceneLook.AmbienceKind.Embers:    lifeMin = 3f; lifeMax = 6f;  sizeMin = 0.01f;  sizeMax = 0.025f; noise = 0.25f; rise = 0.25f; break;
                case SceneLook.AmbienceKind.Fireflies: lifeMin = 5f; lifeMax = 9f;  sizeMin = 0.02f;  sizeMax = 0.04f;  noise = 0.35f; rise = 0.02f; break;
                default:                               lifeMin = 7f; lifeMax = 12f; sizeMin = 0.012f; sizeMax = 0.03f;  noise = 0.12f; rise = 0.03f; break;
            }

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = look.AmbienceColor;
            main.maxParticles = look.AmbienceCount;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;

            var emission = ps.emission;
            emission.rateOverTime = look.AmbienceCount / ((lifeMin + lifeMax) * 0.5f);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = look.AmbienceBox;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            velocity.y = new ParticleSystem.MinMaxCurve(rise * 0.5f, rise);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);

            var n = ps.noise;
            n.enabled = true;
            n.strength = noise;
            n.frequency = 0.35f;
            n.scrollSpeed = 0.15f;
            n.quality = ParticleSystemNoiseQuality.Low;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial("M_Ambience_Additive", SoftDot(), additive: true);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.maxParticleSize = 0.02f;   // fraction of the view: a mote passing the eye never fills it

            sb.AppendLine($"  ambience: {look.Ambience} ×{look.AmbienceCount} in {look.AmbienceBox} around the player");
        }

        static Material ParticleMaterial(string name, Texture2D tex, bool additive)
        {
            var path = $"{k_LookFolder}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A 64 px soft round sprite (white, alpha falloff), generated once.</summary>
        static Texture2D SoftDot()
        {
            var path = $"{k_LookFolder}/T_SoftDot.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null)
                return tex;

            const int size = 64;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                var a = Mathf.Pow(1f - d, 2.2f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ HDRI import
        /// <summary>New HDRIs get the same per-platform import as the existing ones (Android 2K ASTC HDR, PC 4K BC6H).</summary>
        static void EnsureHdriImport(Texture2D hdri)
        {
            var path = AssetDatabase.GetAssetPath(hdri);
            if (path == k_ReferenceHdri || !(AssetImporter.GetAtPath(path) is TextureImporter importer))
                return;
            if (!(AssetImporter.GetAtPath(k_ReferenceHdri) is TextureImporter reference))
                return;

            var changed = false;
            foreach (var platform in new[] { "Standalone", "Android" })
            {
                var want = reference.GetPlatformTextureSettings(platform);
                var have = importer.GetPlatformTextureSettings(platform);
                if (have.overridden == want.overridden && have.maxTextureSize == want.maxTextureSize && have.format == want.format)
                    continue;
                want.name = platform;
                importer.SetPlatformTextureSettings(want);
                changed = true;
            }
            if (importer.maxTextureSize != reference.maxTextureSize || importer.mipmapEnabled != reference.mipmapEnabled)
            {
                importer.maxTextureSize = reference.maxTextureSize;
                importer.mipmapEnabled = reference.mipmapEnabled;
                changed = true;
            }
            if (changed)
                importer.SaveAndReimport();
        }

        static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent)
                sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ default looks
        /// <summary>Loads Looks/&lt;key&gt;Look.asset, creating it from the art-direction defaults (or resetting it).</summary>
        public static SceneLook LoadOrCreateLook(string key, bool reset)
        {
            if (!AssetDatabase.IsValidFolder(k_LookFolder))
                AssetDatabase.CreateFolder("Assets/LightSouls/Rendering", "Looks");
            var path = $"{k_LookFolder}/{key}Look.asset";
            var look = AssetDatabase.LoadAssetAtPath<SceneLook>(path);
            if (look != null && !reset)
                return look;
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<SceneLook>();
                AssetDatabase.CreateAsset(look, path);
            }
            SceneLookDefaults.Fill(key, look, AssetDatabase.LoadAssetAtPath<Texture2D>(k_NightSky),
                AssetDatabase.LoadAssetAtPath<Texture2D>(k_DuskSky), AssetDatabase.LoadAssetAtPath<Texture2D>(k_OvercastSky));
            EditorUtility.SetDirty(look);
            return look;
        }
    }
}
