using System.Linq;
using LightSouls.Quest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// What lies around the playable story scenes:
    ///  - a ring of grassy, rocky mountains around the village, so its edge reads as a valley instead of a flat floor that
    ///    stops; it dips where the forest road leaves and fades into the mist.
    ///  - <see cref="QuestWeather"/>: overcast and misty until the quest is turned in, then the scene's own sunny look.
    /// Everything is rebuilt on every run (roots named Story_*).
    /// </summary>
    public static class VillageSurroundingsBuilder
    {
        const string k_RidgeRoot = "Story_Mountains";
        const string k_WeatherRoot = "Story_Weather";
        const string k_MeshPath = "Assets/LightSouls/Data/Meshes/VillageMountains.asset";
        const string k_MaterialPath = "Assets/LightSouls/Data/Materials/M_Story_Mountains.mat";
        const string k_TexDir = "Assets/Sahne Dosyaları/Baslangic_Koyu_Unity/Textures/";
        const string k_AtmosphereDir = "Assets/LightSouls/Rendering/Atmosphere/";
        const string k_OvercastHdriGuid = "ae266cf4f04a4233bb53939a6b55428a";   // kloofendal_overcast_puresky

        const int k_Segments = 192;
        const int k_Rings = 30;
        const float k_Depth = 120f;      // from the foot of the slopes to the far side of the range

        [MenuItem("LightSouls/Story/0b · Village Mountains + Weather (AnaScene)")]
        static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene("Assets/Sahne Dosyaları/AnaScene.unity");
            var gate = GameObject.Find("Story_ForestGate");
            BuildMountains(gate != null ? gate.transform.position : (Vector3?)null);
            AddWeather("VillageGloomSkybox");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ------------------------------------------------------------------ mountains
        /// <summary>Builds the mountain ring around the open scene's village Ground. Does not save.</summary>
        public static void BuildMountains(Vector3? forestGate)
        {
            foreach (var old in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(r => r.name == k_RidgeRoot))
                Object.DestroyImmediate(old);

            var ground = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.name == "Ground" || r.name.StartsWith("Ground."))
                .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z).FirstOrDefault();
            if (ground == null)
            {
                Debug.LogWarning("[Story] Village 'Ground' not found: no mountains built.");
                return;
            }
            var gb = ground.bounds;

            // What must stay clear: every village renderer that is not the ground (houses, fences, trees, lamps).
            var content = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r != ground && r.gameObject.scene == ground.gameObject.scene && !r.name.StartsWith("Ground")
                            && r.bounds.size.magnitude < 60f && gb.Contains(new Vector3(r.bounds.center.x, gb.center.y, r.bounds.center.z)))
                .Select(r => r.bounds).ToList();
            var cb = content.Count > 0 ? content.Skip(1).Aggregate(content[0], (a, b) => { a.Encapsulate(b); return a; }) : gb;

            var center = new Vector3(gb.center.x, gb.min.y, gb.center.z);
            // An ellipse just inside the ground's edge, but never over the village itself.
            var foot = new Vector2(
                Mathf.Max(gb.extents.x * 0.9f, Mathf.Abs(cb.center.x - center.x) + cb.extents.x + 8f),
                Mathf.Max(gb.extents.z * 0.9f, Mathf.Abs(cb.center.z - center.z) + cb.extents.z + 8f));
            var apron = new Vector2(Mathf.Min(foot.x, gb.extents.x * 0.8f), Mathf.Min(foot.y, gb.extents.z * 0.8f));

            var gateAngle = forestGate.HasValue
                ? Mathf.Atan2(forestGate.Value.z - center.z, forestGate.Value.x - center.x)
                : float.NaN;

            var mesh = BuildRingMesh(center, apron, foot, gateAngle);
            mesh = SaveMesh(mesh);

            var root = new GameObject(k_RidgeRoot);
            var go = new GameObject("Mountain Ring");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MountainMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);   // no GI: no lightmap rebake needed

            // The far side of the range has to be inside the view.
            var reach = Mathf.Max(foot.x, foot.y) + k_Depth + 20f;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam.farClipPlane < reach)
                {
                    cam.farClipPlane = reach;
                    EditorUtility.SetDirty(cam);
                }
            }
            Debug.Log($"[Story] Village mountains: ring around {center} (foot {foot.x:0}×{foot.y:0} m, {k_Depth:0} m deep).");
        }

        static Mesh BuildRingMesh(Vector3 center, Vector2 apron, Vector2 foot, float gateAngle)
        {
            var columns = k_Segments + 1;
            var vertices = new Vector3[columns * (k_Rings + 1)];
            var uvs = new Vector2[vertices.Length];
            for (var s = 0; s <= k_Segments; ++s)
            {
                var a = s * Mathf.PI * 2f / k_Segments;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var cx = dir.x;
                var cz = dir.y;
                // Peak height around the ring: wraps seamlessly because it is sampled on a circle.
                var peak = Mathf.Lerp(22f, 62f, Mathf.PerlinNoise(cx * 1.6f + 17.3f, cz * 1.6f + 4.1f));
                peak *= 0.8f + 0.4f * Mathf.PerlinNoise(cx * 4.5f + 3.7f, cz * 4.5f + 9.2f);
                if (!float.IsNaN(gateAngle))
                {
                    var d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, gateAngle * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    peak *= 1f - 0.6f * Mathf.Exp(-(d * d) / (0.3f * 0.3f));   // a pass where the forest road goes
                }

                var apronPoint = new Vector2(dir.x * apron.x, dir.y * apron.y);
                var footPoint = new Vector2(dir.x * foot.x, dir.y * foot.y);
                for (var r = 0; r <= k_Rings; ++r)
                {
                    Vector2 p;
                    float h;
                    if (r == 0)
                    {
                        p = apronPoint;   // a flat skirt under the ground's edge, so there is never a gap
                        h = -0.08f;
                    }
                    else
                    {
                        var u = (r - 1f) / (k_Rings - 1f);
                        var dist = u * u * k_Depth;   // denser rows near the foot, where the slope is seen up close
                        p = footPoint + dir * dist;
                        var rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dist / 45f));
                        var fall = 1f - 0.35f * Mathf.SmoothStep(0.55f, 1f, u);
                        var wx = center.x + p.x;
                        var wz = center.z + p.y;
                        var rough = 0.65f + 0.7f * Mathf.PerlinNoise(wx * 0.035f + 50f, wz * 0.035f + 50f);
                        var detail = 2.5f * (Mathf.PerlinNoise(wx * 0.12f + 7f, wz * 0.12f + 3f) - 0.5f);
                        h = Mathf.Max(-0.08f, peak * rise * fall * rough + detail * rise) - (r == 1 ? 0.08f : 0f);
                    }
                    var i = r * columns + s;
                    vertices[i] = new Vector3(center.x + p.x, center.y + h, center.z + p.y);
                    uvs[i] = new Vector2(vertices[i].x, vertices[i].z) / 14f;
                }
            }

            var triangles = new int[k_Segments * k_Rings * 6];
            var t = 0;
            for (var r = 0; r < k_Rings; ++r)
            {
                for (var s = 0; s < k_Segments; ++s)
                {
                    var a0 = r * columns + s;
                    var a1 = a0 + 1;
                    var b0 = a0 + columns;
                    var b1 = b0 + 1;
                    // Facing up and toward the village.
                    triangles[t++] = a0; triangles[t++] = b0; triangles[t++] = a1;
                    triangles[t++] = a1; triangles[t++] = b0; triangles[t++] = b1;
                }
            }

            var mesh = new Mesh { name = "VillageMountains" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            // Winding check: the slopes must face up, or the ring renders inside out.
            if (mesh.normals[columns * (k_Rings / 2)].y < 0f)
            {
                for (var i = 0; i < triangles.Length; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh SaveMesh(Mesh mesh)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(k_MeshPath));
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(k_MeshPath);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, k_MeshPath);
            return mesh;
        }

        /// <summary>Re-applies the mountain material settings without rebuilding the ring (bridge/exec entry point).</summary>
        public static string RefreshMountainMaterial()
        {
            var material = MountainMaterial();
            AssetDatabase.SaveAssets();
            return $"[Story] {material.name} refreshed";
        }

        static Material MountainMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, k_MaterialPath);
            }
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(k_TexDir + "aerial_grass_rock_diff_2k.jpg");
            var normalPath = k_TexDir + "aerial_grass_rock_nor_gl_2k.jpg";
            if (AssetImporter.GetAtPath(normalPath) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            material.SetTexture("_BaseMap", albedo);
            // Pulls the yellow aerial grass towards the village meadow's green (VillageGroundBuilder), so the valley floor
            // and the slopes read as one landscape.
            material.SetColor("_BaseColor", new Color(0.64f, 0.8f, 0.52f));
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Smoothness", 0.08f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ------------------------------------------------------------------ weather
        /// <summary>
        /// Adds <see cref="QuestWeather"/> to the open scene with an overcast copy of its sky. The scene's own settings stay
        /// the sunny ending look. Does not save.
        /// </summary>
        public static void AddWeather(string gloomySkyName)
        {
            foreach (var old in EditorSceneManager.GetActiveScene().GetRootGameObjects().Where(r => r.name == k_WeatherRoot))
                Object.DestroyImmediate(old);

            var sky = GloomySky(gloomySkyName);
            var weather = new GameObject(k_WeatherRoot).AddComponent<QuestWeather>();
            var so = new SerializedObject(weather);
            so.FindProperty("m_GloomySky").objectReferenceValue = sky;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material GloomySky(string name)
        {
            var source = RenderSettings.skybox;
            if (source == null || !source.HasProperty("_Tex"))
                return null;
            var path = k_AtmosphereDir + name + ".mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(source);
                AssetDatabase.CreateAsset(sky, path);
            }
            else
            {
                sky.shader = source.shader;
                sky.CopyPropertiesFromMaterial(source);
            }
            var overcast = AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath(k_OvercastHdriGuid));
            if (overcast != null)
                sky.SetTexture("_Tex", overcast);
            if (sky.HasProperty("_Exposure"))
                sky.SetFloat("_Exposure", 0.75f);
            if (sky.HasProperty("_Tint"))
                sky.SetColor("_Tint", new Color(0.82f, 0.85f, 0.9f));
            EditorUtility.SetDirty(sky);
            return sky;
        }
    }
}
