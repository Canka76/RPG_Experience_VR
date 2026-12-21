using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Renders a temporary camera at a repeatable pose and quality level into a PNG and measures what that camera sees
    /// (frustum-visible renderers and triangles with the LOD level the camera would pick, materials, shaders, broken
    /// shaders, renderers whose bounds are not finite). Used for before/after graphics comparisons.
    /// </summary>
    public static class GraphicsCapture
    {
        const int k_DefaultWidth = 1920;
        const int k_DefaultHeight = 1080;
        const float k_DefaultFov = 90f;
        const float k_NearClip = 0.05f;

        /// <summary>Arguments: scene, out.png, optional "px py pz yaw pitch", optional --quality --w --h --fov.</summary>
        public static string Capture(List<string> args)
        {
            var scenePath = args[0];
            var outPath = args[1];
            var numbers = new List<float>();
            string qualityName = null;
            int width = k_DefaultWidth, height = k_DefaultHeight;
            var fov = k_DefaultFov;
            var gloomy = false;
            var lantern = false;

            for (var i = 2; i < args.Count; i++)
            {
                switch (args[i])
                {
                    case "--quality": qualityName = args[++i]; break;
                    case "--w": width = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                    case "--h": height = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                    case "--fov": fov = float.Parse(args[++i], CultureInfo.InvariantCulture); break;
                    case "--gloomy": gloomy = true; break;
                    case "--lantern": lantern = true; break;   // the Dungeon's runtime head lantern (DungeonProgress)
                    default:
                        if (float.TryParse(args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
                            numbers.Add(f);
                        break;
                }
            }

            var open = AgentCommandBridge.OpenScene(scenePath, false);
            if (open.StartsWith("REFUSED", StringComparison.Ordinal))
                return open;

            var previousQuality = QualitySettings.GetQualityLevel();
            if (qualityName != null)
            {
                var index = Array.IndexOf(QualitySettings.names, qualityName);
                if (index < 0)
                    return $"unknown quality level '{qualityName}' (have {string.Join(", ", QualitySettings.names)})";
                QualitySettings.SetQualityLevel(index, true);
            }

            var reference = FindReferenceCamera();
            Vector3 position;
            Quaternion rotation;
            if (numbers.Count >= 5)
            {
                position = new Vector3(numbers[0], numbers[1], numbers[2]);
                rotation = Quaternion.Euler(numbers[4], numbers[3], 0f);
            }
            else if (reference != null)
            {
                position = reference.transform.position;
                var e = reference.transform.eulerAngles;
                rotation = Quaternion.Euler(e.x, e.y, 0f);
            }
            else
            {
                position = new Vector3(0f, 1.6f, 0f);
                rotation = Quaternion.identity;
            }

            var restoreWeather = gloomy ? ApplyGloomyWeather() : null;
            var go = new GameObject("__AgentCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture rt = null;
            Texture2D readback = null;
            try
            {
                go.transform.SetPositionAndRotation(position, rotation);
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = fov;
                cam.nearClipPlane = k_NearClip;
                cam.farClipPlane = reference != null ? Mathf.Max(reference.farClipPlane, 300f) : 1000f;
                cam.clearFlags = reference != null ? reference.clearFlags : CameraClearFlags.Skybox;
                cam.backgroundColor = reference != null ? reference.backgroundColor : Color.black;
                cam.cullingMask = reference != null ? reference.cullingMask : ~0;
                cam.allowHDR = true;
                cam.allowMSAA = true;

                if (lantern)
                {
                    // Same values DungeonProgress.AddLantern puts on the player's head at runtime.
                    var light = new GameObject("__AgentCaptureLantern") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
                    light.transform.SetParent(go.transform, false);
                    light.transform.localPosition = new Vector3(0f, 0.1f, 0.1f);
                    light.type = LightType.Point;
                    light.color = new Color(1f, 0.68f, 0.42f);
                    light.intensity = 0.7f;
                    light.range = 5f;
                    light.shadows = LightShadows.None;
                }

                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.renderShadows = true;
                var refData = reference != null ? reference.GetComponent<UniversalAdditionalCameraData>() : null;
                data.volumeLayerMask = refData != null ? refData.volumeLayerMask : (LayerMask)~0;

                var msaa = QualitySettings.renderPipeline is UniversalRenderPipelineAsset urp ? Mathf.Max(1, urp.msaaSampleCount) : 1;
                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = msaa };
                cam.targetTexture = rt;
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                readback = new Texture2D(width, height, TextureFormat.RGB24, false);
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readback.Apply();
                RenderTexture.active = prev;

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)) ?? ".");
                File.WriteAllBytes(outPath, readback.EncodeToPNG());

                var stats = Measure(cam);
                return $"captured {outPath} | scene={SceneManager.GetActiveScene().name} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} " +
                       $"pipeline={QualitySettings.renderPipeline?.name} pose=({position.x:F2},{position.y:F2},{position.z:F2}) yaw={rotation.eulerAngles.y:F1} pitch={NormalizePitch(rotation.eulerAngles.x):F1}\n{stats}";
            }
            finally
            {
                var tempCam = go.GetComponent<Camera>();
                if (tempCam != null) tempCam.targetTexture = null;
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (readback != null) Object.DestroyImmediate(readback);
                Object.DestroyImmediate(go);
                restoreWeather?.Invoke();
                if (qualityName != null)
                    QualitySettings.SetQualityLevel(previousQuality, true);
            }
        }

        /// <summary>
        /// Shows what QuestWeather does at runtime before the Shadow Heart is broken (the look players see most): its
        /// gloomy sky, fog and dimmer sun/ambient. Read through SerializedObject (the runtime type is not referenced
        /// here). Returns the undo.
        /// </summary>
        static System.Action ApplyGloomyWeather()
        {
            var weather = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(b => b != null && b.GetType().Name == "QuestWeather");
            if (weather == null)
                return null;
            var so = new SerializedObject(weather);
            var sun = RenderSettings.sun;
            var saved = (RenderSettings.skybox, RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor, RenderSettings.fogDensity,
                RenderSettings.ambientIntensity, RenderSettings.reflectionIntensity, sun != null ? sun.color : Color.white, sun != null ? sun.intensity : 0f,
                RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);

            var sky = so.FindProperty("m_GloomySky").objectReferenceValue as Material;
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = so.FindProperty("m_GloomyFogColor").colorValue;
            RenderSettings.fogDensity = Mathf.Max(so.FindProperty("m_GloomyFogDensity").floatValue, saved.Item2 ? saved.Item5 : 0f);
            var ambientScale = so.FindProperty("m_AmbientScale").floatValue;
            RenderSettings.ambientIntensity = saved.Item6 * ambientScale;
            RenderSettings.ambientSkyColor = saved.Item10 * ambientScale;
            RenderSettings.ambientEquatorColor = saved.Item11 * ambientScale;
            RenderSettings.ambientGroundColor = saved.Item12 * ambientScale;
            RenderSettings.reflectionIntensity = saved.Item7 * ambientScale;
            if (sun != null)
            {
                sun.color = so.FindProperty("m_GloomySunColor").colorValue;
                sun.intensity = saved.Item9 * so.FindProperty("m_SunScale").floatValue;
            }
            DynamicGI.UpdateEnvironment();

            return () =>
            {
                RenderSettings.skybox = saved.Item1;
                RenderSettings.fog = saved.Item2;
                RenderSettings.fogMode = saved.Item3;
                RenderSettings.fogColor = saved.Item4;
                RenderSettings.fogDensity = saved.Item5;
                RenderSettings.ambientIntensity = saved.Item6;
                RenderSettings.reflectionIntensity = saved.Item7;
                RenderSettings.ambientSkyColor = saved.Item10;
                RenderSettings.ambientEquatorColor = saved.Item11;
                RenderSettings.ambientGroundColor = saved.Item12;
                if (sun != null) { sun.color = saved.Item8; sun.intensity = saved.Item9; }
                DynamicGI.UpdateEnvironment();
            };
        }

        static float NormalizePitch(float x) => x > 180f ? x - 360f : x;

        /// <summary>The player's camera: MainCamera tag first, then the first enabled scene camera.</summary>
        static Camera FindReferenceCamera()
        {
            var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.hideFlags == HideFlags.None && c.targetTexture == null)
                .ToList();
            return cams.FirstOrDefault(c => c.CompareTag("MainCamera") && c.isActiveAndEnabled)
                   ?? cams.FirstOrDefault(c => c.CompareTag("MainCamera"))
                   ?? cams.FirstOrDefault(c => c.isActiveAndEnabled);
        }

        /// <summary>Frustum-visible geometry for <paramref name="cam"/>, honouring the LOD each LODGroup would pick.</summary>
        public static string Measure(Camera cam)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var hiddenByLod = CollectRenderersHiddenByLod(cam);
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);

            int enabled = 0, visible = 0, submeshes = 0, nonFinite = 0, shadowCasters = 0;
            long tris = 0;
            var mats = new HashSet<Material>();
            var shaders = new HashSet<Shader>();
            var badShaderRenderers = new List<string>();
            var nonFiniteNames = new List<string>();
            var trisByRoot = new Dictionary<string, long>();

            foreach (var r in renderers)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy)
                    continue;
                enabled++;

                var b = r.bounds;
                if (!IsFinite(b.center) || !IsFinite(b.extents))
                {
                    nonFinite++;
                    if (nonFiniteNames.Count < 10) nonFiniteNames.Add(PathOf(r.transform));
                    continue;
                }

                if (hiddenByLod.Contains(r) || !GeometryUtility.TestPlanesAABB(planes, b))
                    continue;
                if ((cam.cullingMask & (1 << r.gameObject.layer)) == 0)
                    continue;

                visible++;
                if (r.shadowCastingMode != ShadowCastingMode.Off) shadowCasters++;

                var rendererTris = TriangleCount(r);
                tris += rendererTris;
                var rootName = r.transform.root.name;
                trisByRoot.TryGetValue(rootName, out var rootTris);
                trisByRoot[rootName] = rootTris + rendererTris;

                foreach (var m in r.sharedMaterials)
                {
                    submeshes++;
                    if (m == null) continue;
                    mats.Add(m);
                    if (m.shader != null) shaders.Add(m.shader);
                    if (IsBadShader(m.shader) && badShaderRenderers.Count < 20)
                        badShaderRenderers.Add($"{PathOf(r.transform)} [{m.name} / {m.shader?.name}]");
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine($"  enabledRenderers={enabled} visibleRenderers={visible} visibleTris={tris:N0} drawItems(renderer×material)={submeshes} shadowCasters={shadowCasters} uniqueMats={mats.Count} uniqueShaders={shaders.Count} nonFiniteBounds={nonFinite}");
            sb.AppendLine("  topRootsByTris: " + string.Join(", ", trisByRoot.OrderByDescending(kv => kv.Value).Take(8).Select(kv => $"{kv.Key}={kv.Value:N0}")));
            sb.AppendLine("  shaders: " + string.Join(", ", shaders.Select(s => s.name).OrderBy(n => n)));
            if (badShaderRenderers.Count > 0)
                sb.AppendLine("  badShaders: " + string.Join("; ", badShaderRenderers));
            if (nonFiniteNames.Count > 0)
                sb.AppendLine("  nonFiniteBoundsRenderers: " + string.Join("; ", nonFiniteNames));
            return sb.ToString().TrimEnd();
        }

        static HashSet<Renderer> CollectRenderersHiddenByLod(Camera cam)
        {
            var hidden = new HashSet<Renderer>();
            var shown = new HashSet<Renderer>();
            var tanHalfFov = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (var group in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                if (!group.enabled) continue;
                var lods = group.GetLODs();
                if (lods.Length == 0) continue;

                var worldSize = group.size * MaxAbsScale(group.transform.lossyScale);
                var center = group.transform.TransformPoint(group.localReferencePoint);
                var distance = Mathf.Max(0.001f, Vector3.Distance(cam.transform.position, center));
                var relativeHeight = worldSize / (distance * 2f * tanHalfFov) * QualitySettings.lodBias;

                var chosen = lods.Length; // culled entirely
                for (var i = 0; i < lods.Length; i++)
                {
                    if (relativeHeight >= lods[i].screenRelativeTransitionHeight) { chosen = i; break; }
                }
                chosen = Mathf.Max(chosen, Mathf.Min(QualitySettings.maximumLODLevel, lods.Length - 1));

                for (var i = 0; i < lods.Length; i++)
                {
                    if (i == chosen) continue;
                    foreach (var r in lods[i].renderers)
                        if (r != null) hidden.Add(r);
                }
                if (chosen < lods.Length)
                    shown.UnionWith(lods[chosen].renderers.Where(r => r != null));
            }

            // A renderer shared between LOD levels stays visible when one of its levels is the chosen one.
            hidden.ExceptWith(shown);
            return hidden;
        }

        static float MaxAbsScale(Vector3 s) => Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));

        public static long TriangleCount(Renderer r)
        {
            Mesh mesh = null;
            if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
            else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
            if (mesh == null) return 0;

            long count = 0;
            for (var s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) == MeshTopology.Triangles)
                    count += (long)mesh.GetIndexCount(s) / 3;
            }
            return count;
        }

        /// <summary>Missing, error or non-URP shaders that would render pink or wrong in URP.</summary>
        public static bool IsBadShader(Shader shader)
        {
            if (shader == null) return true;
            var n = shader.name;
            if (n == "Hidden/InternalErrorShader" || !shader.isSupported) return true;
            if (n.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) ||
                n.StartsWith("LightSouls/", StringComparison.Ordinal) ||
                n.StartsWith("Shader Graphs/", StringComparison.Ordinal) ||
                n.StartsWith("TextMeshPro/", StringComparison.Ordinal) ||
                n.StartsWith("Skybox/", StringComparison.Ordinal) ||
                n.StartsWith("UI/", StringComparison.Ordinal) ||
                n.StartsWith("Sprites/", StringComparison.Ordinal) ||
                n.StartsWith("Hidden/", StringComparison.Ordinal) ||
                n.StartsWith("XR", StringComparison.Ordinal))
                return false;
            // Built-in pipeline shaders (Standard, Legacy Shaders/…, Particles/Standard …) do not render in URP.
            return n == "Standard" || n.StartsWith("Legacy Shaders/", StringComparison.Ordinal) ||
                   n.StartsWith("Particles/", StringComparison.Ordinal) || n.StartsWith("Mobile/", StringComparison.Ordinal) ||
                   n.StartsWith("Nature/", StringComparison.Ordinal) || n == "Standard (Specular setup)";
        }

        static bool IsFinite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        public static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent)
                sb.Insert(0, p.name + "/");
            return sb.ToString();
        }
    }
}
