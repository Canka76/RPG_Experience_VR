using System.Collections.Generic;
using System.Linq;
using LightSouls.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu "LightSouls/Story/Rebuild Village Ground": replaces the village's single stretched grass quad and the flat
    /// road strips lying on it with one generated 0.6 m grid painted by vertex colour, rendered with "LightSouls/Ground
    /// Blend" in three photoscanned layers (Poly Haven): a lush meadow (leafy_grass), a laid flagstone footpath
    /// (stone_pathway, R) about half as wide as the old road strips with an uneven edge, and the plaza's cobbles
    /// (cobblestone_floor_04, G) painted in place of the plaza mesh, so cobbles fade into a flagstone apron and the apron
    /// into the meadow with no hard edge anywhere. Quest gets a two-layer copy of the material (MobileMaterialSwap), where
    /// the plaza is flagstone. The two vegetable plots
    /// become ploughed fields: a ridged furrow mesh (farm_furrows, real relief matched to the texture's rows) with cabbages
    /// and seedlings on the ridges, replacing the flat soil quads and blob crops. Then scatters
    /// grass tufts (SunTemple Fol_Grass_A-D) over the open meadow, merged into 8 m chunks that each cull at a distance.
    /// Only renderers are switched off: the old Ground, road, plaza and garden colliders, the teleport area and the navmesh are
    /// untouched. Idempotent: the mesh assets and the "Ground.Blend" / "Ground.Grass" / "Ground.Fields" objects are
    /// rebuilt in place. StoryPassBuilder.BuildVillage calls it too.
    /// </summary>
    public static class VillageGroundBuilder
    {
        const string k_MenuPath = "LightSouls/Story/Rebuild Village Ground";
        const string k_SceneName = "AnaScene";
        const string k_GroundName = "Ground";
        const string k_BlendName = "Ground.Blend";   // "Ground." prefix: VillageSurroundingsBuilder treats it as ground
        const string k_RoadMaterial = "M_DirtRoad";
        const string k_PlazaMaterial = "MI_Decorative_Stones_New";
        const string k_MeshPath = "Assets/LightSouls/Data/Meshes/Village_Ground.asset";
        const string k_PolyHaven = "Assets/ThirdParty/PolyHaven";

        const string k_GrassName = "Ground.Grass";
        const string k_GrassMeshPath = "Assets/LightSouls/Data/Meshes/Village_Grass.asset";
        const string k_GrassMaterialPath = "Assets/LightSouls/Data/Materials/M_Village_Grass.mat";
        const string k_GrassSourceDir = "Assets/ThirdParty/Environments/SunTemple/Content/Meshes/Main";
        const string k_GrassTexture = "Assets/ThirdParty/Environments/SunTemple/Content/Textures/fol_grass1.tif";
        const string k_GardenMaterial = "M_GardenSoil";
        const string k_CropMaterial = "M_Crop";

        const string k_FieldsName = "Ground.Fields";
        const string k_FieldMeshPath = "Assets/LightSouls/Data/Meshes/Village_Fields.asset";
        const string k_FurrowMaterialPath = "Assets/LightSouls/Data/Materials/M_Village_Furrows.mat";
        const string k_SorrelMaterialPath = "Assets/LightSouls/Data/Materials/M_Village_Sorrel.mat";
        const string k_SorrelModel = k_PolyHaven + "/ShrubSorrel01/shrub_sorrel_01_2k.fbx";
        const string k_SorrelTexture = k_PolyHaven + "/ShrubSorrel01/shrub_sorrel_01_BaseColorAlpha.png";
        const string k_CabbageModel = "Assets/ThirdParty/Environments/SunTemple/Content/Meshes/Main/Prop_Cabbage_A.fbx";
        const string k_CabbageTexture = "Assets/ThirdParty/Environments/SunTemple/Content/Textures/prop_kitchenprops_A.tif";
        const string k_CabbageMaterialPath = "Assets/LightSouls/Data/Materials/M_Village_Cabbage.mat";

        const float k_CellSize = 0.6f;          // fine enough for a soft path edge in vertex colour
        const float k_Lift = 0.003f;            // a hair over the old ground plane: no z-fight if both ever show
        const float k_PathShare = 0.62f;        // the footpath takes this share of the old road strip's width ...
        const float k_PathMinHalf = 0.7f;       // ... but stays walkable (1.4 m) ...
        const float k_PathMaxHalf = 1.1f;       // ... and never a highway (2.2 m)
        const float k_PathSoft = 0.55f;         // half-width of the stone-to-grass transition (soft, not a kerb)
        const float k_PathWobble = 0.12f;       // the laid width wanders by this share along the path ...
        const float k_PathWobbleFreq = 0.32f;   // ... over roughly 3 m
        // The plaza's cobbles are painted into the ground too (no mesh edge): cobbles fade into a flagstone apron,
        // the apron into the meadow. Distances from the old plaza outline, negative inside.
        const float k_CobbleFull = -0.7f;       // solid cobbles from here inwards ...
        const float k_CobbleEnd = 0.5f;         // ... thinning out to nothing here
        const float k_ApronFull = 0.2f;         // solid flagstones up to here ...
        const float k_ApronEnd = 1.6f;          // ... giving way to grass by here
        const float k_PlazaRise = 0.035f;       // the old plaza slab stood this proud: the fountain and benches sit on it

        const float k_FurrowSpacing = 0.62f;    // one ridge + trough; farm_furrows holds 7 per texture height
        const int k_FurrowsPerTile = 7;
        const float k_FurrowPhase = 0.57f;      // ridge crests sit at v * 7 = k + 0.57 in farm_furrows
        const float k_FurrowRelief = 0.08f;     // real ridge height (m): the texture's rows are given actual depth
        const float k_FieldLift = 0.012f;
        const float k_FieldEdgeFade = 0.25f;    // relief flattens into the margin over this distance
        const float k_HeadlandShare = 0.72f;    // crops stop before farm_furrows' headlands (outer ~13% of U)
        const float k_CropCullHeight = 0.05f;   // a 5 m plot of plants disappears ~40 m away
        const float k_CabbageSpacing = 0.42f;   // heads along a ridge
        const float k_SeedlingSpacing = 0.11f;  // sown seedlings along a ridge
        const float k_EdgeGrassSpacing = 0.22f; // tufts round a plot's edge

        const float k_GrassChunk = 8f;          // metres per merged grass mesh
        const float k_GrassSpacing = 0.55f;     // jittered grid of tuft candidates
        const float k_GrassClearance = 0.45f;   // no tufts this close to the path edge, houses or the plaza
        const float k_GrassCullHeight = 0.12f;  // LOD cull: an 8 m chunk disappears ~28 m away
        const int k_GrassSeed = 7321;

        [MenuItem(k_MenuPath)]
        static void Menu()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != k_SceneName)
            {
                Debug.LogWarning($"[VillageGround] Open {k_SceneName} first.");
                return;
            }
            Debug.Log(Build(scene));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Builds (or rebuilds) the blended ground in the open village scene. Does not save.</summary>
        public static string Build(Scene scene)
        {
            var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).ToList();
            var ground = renderers.FirstOrDefault(r => r.name == k_GroundName);
            if (ground == null)
                return "[VillageGround] No 'Ground' renderer in the scene.";

            var roads = renderers.Where(r => Uses(r, k_RoadMaterial)).ToList();
            var plaza = renderers.Where(r => Uses(r, k_PlazaMaterial)).ToList();
            var buildings = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name.StartsWith("House_") || t.name.StartsWith("Shop_"))
                .Where(t => t.parent == null || !(t.parent.name.StartsWith("House_") || t.parent.name.StartsWith("Shop_")))
                .Select(t => WorldBoundsXZ(t.gameObject))
                .Where(b => b.HasValue).Select(b => b.Value).ToList();

            var strips = roads.Select(r => Strip.From(WorldTrianglesXZ(r).ToList())).Where(x => x != null).ToList();
            var plazaTriangles = plaza.SelectMany(WorldTrianglesXZ).ToList();
            var gardenRenderers = renderers.Where(r => Uses(r, k_GardenMaterial)).ToList();
            var plots = gardenRenderers.Select(r => OrientedRect.From(WorldTrianglesXZ(r).SelectMany(t => t)))
                .Where(x => x != null).ToList();
            var crops = renderers.Where(r => Uses(r, k_CropMaterial)).ToList();

            float PlazaDistance(Vector2 p) => plazaTriangles.Count > 0 ? SignedDistance(p, plazaTriangles) : float.MaxValue;

            float PathWeight(Vector2 p, float plazaDistance)
            {
                var w = 0f;
                foreach (var strip in strips)
                {
                    var half = strip.HalfAt(p);
                    w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(half - k_PathSoft, half + k_PathSoft, strip.CenterDistance(p))));
                }
                // Flagstones under and around the plaza: the apron outside, and the Quest material's plaza.
                w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k_ApronFull, k_ApronEnd, plazaDistance)));
                return w;
            }

            Color32 GroundColour(Vector2 p)
            {
                var d = PlazaDistance(p);
                var r = Mathf.Clamp01(PathWeight(p, d));
                var g = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k_CobbleFull, k_CobbleEnd, d));
                return new Color32((byte)Mathf.RoundToInt(r * 255f), (byte)Mathf.RoundToInt(g * 255f), 0, 255);
            }

            var bounds = MeshWorldBounds(ground);   // Renderer.bounds is not reliable once the renderer is disabled
            var y = bounds.max.y + k_Lift;
            // Rise under the plaza (ramped over a metre: unseen) so the fountain and benches still stand on the ground.
            float Rise(Vector2 p) => k_PlazaRise * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.6f, 0.4f, PlazaDistance(p))));
            var mesh = BuildMesh(bounds, y, GroundColour, Rise);

            bool GrassAllowed(Vector2 p)
            {
                // Only inside the valley floor (the mountain ring starts at the ground's edge ellipse).
                var e = new Vector2((p.x - bounds.center.x) / (bounds.extents.x * 0.96f), (p.y - bounds.center.z) / (bounds.extents.z * 0.96f));
                if (e.sqrMagnitude > 1f)
                    return false;
                foreach (var strip in strips)
                    if (strip.CenterDistance(p) < strip.HalfAt(p) + k_PathSoft + k_GrassClearance)
                        return false;
                if (PlazaDistance(p) < k_ApronEnd)
                    return false;
                foreach (var r in buildings)
                    if (DistanceToRect(p, r) < k_GrassClearance)
                        return false;
                // Tufts grow right up to a field's edge and hide where the furrows meet the meadow.
                foreach (var plot in plots)
                    if (plot.Distance(p) < 0.05f)
                        return false;
                return true;
            }
            var grassReport = BuildGrass(scene, bounds, y, GrassAllowed);
            var fieldReport = BuildFields(scene, y, plots, crops);

            var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == k_BlendName);
            if (root == null)
            {
                root = new GameObject(k_BlendName);
                SceneManager.MoveGameObjectToScene(root, scene);
            }
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            if (!root.TryGetComponent<MeshFilter>(out var filter))
                filter = root.AddComponent<MeshFilter>();
            if (!root.TryGetComponent<MeshRenderer>(out var renderer))
                renderer = root.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = GroundMaterial("M_Village_Ground", cobbleLayer: true);
            // Quest: the cobble layer's three extra fetches on a full-screen surface are too much; the plaza there is
            // flagstone (R covers it) and the soft edges stay.
            if (!root.TryGetComponent<MobileMaterialSwap>(out var swap))
                swap = root.AddComponent<MobileMaterialSwap>();
            swap.MobileMaterial = GroundMaterial("M_Village_Ground_Quest", cobbleLayer: false);
            EditorUtility.SetDirty(swap);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveGI = ReceiveGI.Lightmaps;
            renderer.scaleInLightmap = 1f;
            GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic |
                                                         StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);

            // The old surfaces stay as colliders only (the teleport area and the player's feet still use them).
            ground.enabled = false;
            foreach (var r in roads.Concat(plaza).Concat(gardenRenderers).Concat(crops))
            {
                r.enabled = false;
                EditorUtility.SetDirty(r);
            }
            EditorUtility.SetDirty(ground);

            return $"[VillageGround] {mesh.vertexCount} verts over {bounds.size.x:0}×{bounds.size.z:0} m; " +
                   $"{strips.Count} footpaths (half-widths {string.Join("/", strips.Select(x => x.PathHalf.ToString("0.00")))} m), " +
                   $"{plaza.Count} plaza (top {(plaza.Count > 0 ? MeshWorldBounds(plaza[0]).max.y : 0f):0.000} vs ground {y:0.000}); old renderers hidden. {grassReport} {fieldReport}";
        }

        // ------------------------------------------------------------------ mesh
        static Mesh BuildMesh(Bounds bounds, float y, System.Func<Vector2, Color32> colour, System.Func<Vector2, float> rise)
        {
            var nx = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / k_CellSize));
            var nz = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / k_CellSize));
            var stepX = bounds.size.x / nx;
            var stepZ = bounds.size.z / nz;

            var vertices = new Vector3[(nx + 1) * (nz + 1)];
            var uv = new Vector2[vertices.Length];
            var uv2 = new Vector2[vertices.Length];
            var colors = new Color32[vertices.Length];
            for (var z = 0; z <= nz; z++)
            for (var x = 0; x <= nx; x++)
            {
                var i = z * (nx + 1) + x;
                var p = new Vector3(bounds.min.x + x * stepX, y, bounds.min.z + z * stepZ);
                p.y += rise(new Vector2(p.x, p.z));
                vertices[i] = p;
                uv[i] = new Vector2(p.x, p.z);
                uv2[i] = new Vector2((float)x / nx, (float)z / nz);
                colors[i] = colour(new Vector2(p.x, p.z));
            }

            var triangles = new int[nx * nz * 6];
            var t = 0;
            for (var z = 0; z < nz; z++)
            for (var x = 0; x < nx; x++)
            {
                var a = z * (nx + 1) + x;
                var b = a + nx + 1;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
            }

            EditorAssetUtility.EnsureFolder(System.IO.Path.GetDirectoryName(k_MeshPath).Replace('\\', '/'));
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(k_MeshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Village_Ground" };
                AssetDatabase.CreateAsset(mesh, k_MeshPath);
            }
            mesh.Clear();
            mesh.indexFormat = vertices.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.uv2 = uv2;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();   // flat but for the gentle rise under the plaza
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        static Material GroundMaterial(string name, bool cobbleLayer)
        {
            // Noise at ~9 m: the painted edges break up into irregular bites instead of smooth curves.
            var recipe = new GroundMaterialFactory.Recipe(name,
                new GroundMaterialFactory.Layer($"{k_PolyHaven}/LeafyGrass", "leafy_grass", 2.6f),
                new GroundMaterialFactory.Layer($"{k_PolyHaven}/StonePathway", "stone_pathway", 2.4f, 0f),
                noiseScale: 0.11f, noiseContrast: 1.5f, macroVariation: 0.45f);
            var material = GroundMaterialFactory.GetOrCreate(recipe);
            if (material == null)
                return null;
            if (cobbleLayer)
            {
                // The plaza's own Poly Haven set, so the painted plaza matches what was there.
                GroundMaterialFactory.SetThirdLayer(material,
                    new GroundMaterialFactory.Layer($"{k_PolyHaven}/CobblestoneFloor04", "cobblestone_floor_04", 2.6f, 0f));
                material.SetColor("_Layer3_Color", new Color(0.92f, 0.88f, 0.82f));   // warm, like the old slab
            }
            // Wider height-blend band: stones sink into grass and cobbles into flagstones instead of a cut line.
            material.SetFloat("_BlendSharpness", 0.4f);
            // Coverage comes from the painted vertex colour (R = flagstone, G = cobbles), broken up by the noise.
            material.SetFloat("_VertexColorBlend", 1f);
            material.EnableKeyword("_VERTEXCOLOR_BLEND");
            material.SetColor("_Layer1_Color", new Color(0.8f, 1f, 0.64f));   // a greener, livelier meadow
            material.SetColor("_Layer2_Color", new Color(1f, 0.96f, 0.9f));    // warm, clean flagstones
            material.SetFloat("_Layer1_Smoothness", 0.6f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        // ------------------------------------------------------------------ grass
        static string BuildGrass(Scene scene, Bounds bounds, float y, System.Func<Vector2, bool> allowed)
        {
            var old = scene.GetRootGameObjects().FirstOrDefault(r => r.name == k_GrassName);
            if (old != null)
                Object.DestroyImmediate(old);

            var sources = LoadGrassSources();
            var material = GrassMaterial();
            if (sources.Length == 0 || material == null)
                return "Grass: SunTemple Fol_Grass meshes or texture missing, none placed.";

            // One asset file holds every chunk mesh; rebuilt from scratch so no stale chunk survives.
            AssetDatabase.DeleteAsset(k_GrassMeshPath);
            var container = new Mesh { name = "Village_Grass" };
            AssetDatabase.CreateAsset(container, k_GrassMeshPath);

            var root = new GameObject(k_GrassName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var random = new System.Random(k_GrassSeed);
            float Rand() => (float)random.NextDouble();

            int chunks = 0, tufts = 0;
            long tris = 0;
            var nx = Mathf.CeilToInt(bounds.size.x / k_GrassChunk);
            var nz = Mathf.CeilToInt(bounds.size.z / k_GrassChunk);
            for (var cz = 0; cz < nz; cz++)
            for (var cx = 0; cx < nx; cx++)
            {
                var min = new Vector2(bounds.min.x + cx * k_GrassChunk, bounds.min.z + cz * k_GrassChunk);
                var origin = new Vector3(min.x + k_GrassChunk * 0.5f, y, min.y + k_GrassChunk * 0.5f);
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                var indices = new List<int>();
                var steps = Mathf.RoundToInt(k_GrassChunk / k_GrassSpacing);
                for (var j = 0; j < steps; j++)
                for (var i = 0; i < steps; i++)
                {
                    var p = new Vector2(min.x + (i + Rand()) * k_GrassSpacing, min.y + (j + Rand()) * k_GrassSpacing);
                    // Clumpy, not uniform: thick in places, thin in others, like a real meadow.
                    var clump = Mathf.PerlinNoise(p.x * 0.11f + 3.1f, p.y * 0.11f + 8.4f);
                    if (clump + Rand() * 0.5f < 0.42f || !allowed(p))
                        continue;
                    var source = sources[random.Next(sources.Length)];
                    var height = Mathf.Lerp(0.32f, 0.68f, Rand()) * Mathf.Lerp(0.8f, 1.15f, clump);
                    var placement = Matrix4x4.TRS(new Vector3(p.x, y, p.y) - origin, Quaternion.Euler(0f, Rand() * 360f, 0f),
                        Vector3.one * (height / source.Height));
                    source.AppendTo(placement, vertices, uvs, indices);
                    tufts++;
                }
                if (indices.Count == 0)
                    continue;

                var mesh = new Mesh { name = $"Grass {cx},{cz}" };
                mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(indices, 0);
                // Up-facing normals: tufts shade like the meadow under them instead of as flickering cards.
                mesh.SetNormals(Enumerable.Repeat(Vector3.up, vertices.Count).ToList());
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, container);

                var chunk = new GameObject(mesh.name);
                chunk.transform.SetParent(root.transform, false);
                chunk.transform.position = origin;
                chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = chunk.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.receiveGI = ReceiveGI.LightProbes;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                var lod = chunk.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(k_GrassCullHeight, new Renderer[] { renderer }) });
                lod.RecalculateBounds();
                GameObjectUtility.SetStaticEditorFlags(chunk, StaticEditorFlags.OccludeeStatic);
                chunks++;
                tris += indices.Count / 3;
            }
            AssetDatabase.SaveAssets();
            return $"Grass: {tufts} tufts in {chunks} chunks, {tris} tris total (each chunk culls ~28 m away); sources " +
                   string.Join(", ", sources.Select(g => $"{g.Triangles} tris w/h {g.Width / g.Height:0.0}"));
        }

        // ------------------------------------------------------------------ fields
        /// <summary>
        /// Each garden plot becomes a ploughed field: a mesh with real ridges (matched to farm_furrows' seven rows per
        /// texture height, flattened into the headlands and margins). The plot the old blob crops stood in grows cabbages
        /// on its ridges (SunTemple Prop_Cabbage_A) with a few weed sprigs in the troughs; the others are freshly sown,
        /// with rows of seedlings (the Poly Haven shrub_sorrel_01 sprigs at their natural 4-6 cm). A dense band of grass
        /// tufts along the plot edge hides where the furrows meet the meadow.
        /// </summary>
        static string BuildFields(Scene scene, float y, List<OrientedRect> plots, List<MeshRenderer> crops)
        {
            var old = scene.GetRootGameObjects().FirstOrDefault(r => r.name == k_FieldsName);
            if (old != null)
                Object.DestroyImmediate(old);
            if (plots.Count == 0)
                return "Fields: no garden plots found.";
            var furrowMaterial = FurrowMaterial();
            if (furrowMaterial == null)
                return "Fields: farm_furrows material missing, none built.";

            var sorrelModel = AssetDatabase.LoadAssetAtPath<GameObject>(k_SorrelModel);
            var sprigs = sorrelModel != null ? GrassSource.EachMesh(sorrelModel) : new GrassSource[0];
            var sprigMaterial = sprigs.Length > 0 ? SorrelMaterial(0.08f) : null;
            var cabbageModel = AssetDatabase.LoadAssetAtPath<GameObject>(k_CabbageModel);
            var cabbage = cabbageModel != null ? GrassSource.From(cabbageModel) : null;
            var cabbageMaterial = cabbage != null ? CabbageMaterial() : null;
            var grassSources = LoadGrassSources();
            var grassMaterial = GrassMaterial();

            AssetDatabase.DeleteAsset(k_FieldMeshPath);
            var container = new Mesh { name = "Village_Fields" };
            AssetDatabase.CreateAsset(container, k_FieldMeshPath);

            var root = new GameObject(k_FieldsName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var random = new System.Random(k_GrassSeed + 101);
            float Rand() => (float)random.NextDouble();

            var cropCounts = plots.Select(plot => crops.Count(c =>
                plot.Distance(new Vector2(c.transform.position.x, c.transform.position.z)) < 0.3f)).ToList();
            var grown = cropCounts.IndexOf(cropCounts.Max());

            var parts = new List<string>();
            for (var i = 0; i < plots.Count; i++)
            {
                var plot = plots[i];
                var furrows = FurrowMesh(plot, y + k_FieldLift);
                furrows.name = $"Field {i}";
                AssetDatabase.AddObjectToAsset(furrows, container);
                var field = new GameObject(furrows.name);
                field.transform.SetParent(root.transform, false);
                field.AddComponent<MeshFilter>().sharedMesh = furrows;
                var fieldRenderer = field.AddComponent<MeshRenderer>();
                fieldRenderer.sharedMaterial = furrowMaterial;
                fieldRenderer.shadowCastingMode = ShadowCastingMode.On;   // ridges shade their troughs in a low sun
                fieldRenderer.receiveGI = ReceiveGI.Lightmaps;
                GameObjectUtility.SetStaticEditorFlags(field, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic |
                                                              StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                var part = $"{plot.HalfLength * 2f:0.0}×{plot.HalfWidth * 2f:0.0} m";

                var isGrown = i == grown;
                var origin = new Vector3(plot.Center.x, y, plot.Center.y);
                var rowYaw = Mathf.Atan2(-plot.Axis.y, plot.Axis.x) * Mathf.Rad2Deg;   // local +X along the rows
                var end = plot.HalfLength * k_HeadlandShare;
                Vector3 Ground(float along, float across)
                {
                    var at = plot.ToWorld(along, across);
                    return new Vector3(at.x, y + k_FieldLift + FurrowHeight(plot, along, across), at.y) - origin;
                }

                // Rows: k-th ridge crest, and the trough between it and the next.
                var crests = new List<float>();
                for (var k = 0; ; k++)
                {
                    var across = -plot.HalfWidth + (k + k_FurrowPhase) * k_FurrowSpacing;
                    if (across > plot.HalfWidth - 0.2f)
                        break;
                    if (across >= -plot.HalfWidth + 0.2f)
                        crests.Add(across);
                }

                var cabbages = new PlantBatch();
                var seedlings = new PlantBatch();
                foreach (var crest in crests)
                {
                    if (isGrown && cabbage != null && cabbageMaterial != null)
                    {
                        for (var along = -end + Rand() * 0.15f; along <= end; along += k_CabbageSpacing * Mathf.Lerp(0.9f, 1.1f, Rand()))
                        {
                            if (Rand() < 0.08f)
                                continue;   // one already cut for the pot
                            var size = Mathf.Lerp(0.85f, 1.3f, Rand());
                            // Sat into the ridge (the head's lower leaves are buried), leaning a touch.
                            var placement = Matrix4x4.TRS(Ground(along + (Rand() - 0.5f) * 0.06f, crest + (Rand() - 0.5f) * 0.05f)
                                                          + Vector3.down * 0.03f * size,
                                Quaternion.Euler((Rand() - 0.5f) * 14f, Rand() * 360f, (Rand() - 0.5f) * 14f), Vector3.one * size);
                            cabbage.AppendTo(placement, cabbages.Vertices, cabbages.Uvs, cabbages.Indices, cabbages.Normals);
                            cabbages.Count++;
                        }
                    }
                    if (!isGrown && sprigs.Length > 0)
                    {
                        // A sown row: seedlings every hand-width, some not come up.
                        for (var along = -end + Rand() * 0.1f; along <= end; along += k_SeedlingSpacing * Mathf.Lerp(0.7f, 1.3f, Rand()))
                        {
                            if (Rand() < 0.3f)
                                continue;
                            AddSprig(seedlings, sprigs[random.Next(sprigs.Length)], Ground(along, crest + (Rand() - 0.5f) * 0.04f),
                                rowYaw + (Rand() - 0.5f) * 60f, Mathf.Lerp(0.8f, 1.25f, Rand()));
                        }
                    }
                    if (isGrown && sprigs.Length > 0)
                    {
                        // A few weeds come up in the trough beside the row.
                        var trough = crest + k_FurrowSpacing * 0.5f;
                        if (trough > plot.HalfWidth - 0.15f)
                            continue;
                        for (var along = -end; along <= end; along += 0.3f)
                            if (Rand() < 0.25f)
                                AddSprig(seedlings, sprigs[random.Next(sprigs.Length)], Ground(along + Rand() * 0.2f, trough),
                                    Rand() * 360f, Mathf.Lerp(0.9f, 1.4f, Rand()));
                    }
                }

                // Grass along the plot edge: the line where furrows meet meadow disappears into it.
                var edge = new PlantBatch();
                if (grassSources.Length > 0 && grassMaterial != null)
                {
                    var perimeter = 4f * (plot.HalfLength + plot.HalfWidth);
                    for (var s = Rand() * 0.2f; s < perimeter; s += k_EdgeGrassSpacing * Mathf.Lerp(0.6f, 1.4f, Rand()))
                    {
                        var (along, across, outward) = PerimeterPoint(plot, s);
                        var push = Mathf.Lerp(-0.05f, 0.22f, Rand());   // straddling the edge, mostly outside
                        var at = plot.ToWorld(along + outward.x * push, across + outward.y * push);
                        var source = grassSources[random.Next(grassSources.Length)];
                        var height = Mathf.Lerp(0.25f, 0.5f, Rand());
                        var placement = Matrix4x4.TRS(new Vector3(at.x, y, at.y) - origin, Quaternion.Euler(0f, Rand() * 360f, 0f),
                            Vector3.one * (height / source.Height));
                        source.AppendTo(placement, edge.Vertices, edge.Uvs, edge.Indices);
                        edge.Count++;
                    }
                    edge.Normals.AddRange(Enumerable.Repeat(Vector3.up, edge.Vertices.Count));   // shade like the meadow
                }

                var tris = 0;
                tris += AddPlantObject(root, container, $"Field {i} Cabbages", origin, cabbages, cabbageMaterial, ShadowCastingMode.On);
                tris += AddPlantObject(root, container, $"Field {i} Seedlings", origin, seedlings, sprigMaterial, ShadowCastingMode.Off);
                tris += AddPlantObject(root, container, $"Field {i} Edge", origin, edge, grassMaterial, ShadowCastingMode.Off);
                parts.Add($"{part} {(isGrown ? "cabbages" : "sown")}: {cabbages.Count} cabbages, {seedlings.Count} sprigs, " +
                          $"{edge.Count} edge tufts, {tris} tris");
            }
            AssetDatabase.SaveAssets();
            return $"Fields: {string.Join("; ", parts)} (cabbage {cabbage?.Triangles ?? 0} tris; " +
                   $"{sprigs.Length} sorrel sprigs {string.Join("/", sprigs.Select(g => $"{g.Height * 100f:0}cm"))}).";
        }

        sealed class PlantBatch
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int> Indices = new List<int>();
            public int Count;
        }

        static void AddSprig(PlantBatch batch, GrassSource sprig, Vector3 at, float yaw, float scale)
        {
            var placement = Matrix4x4.TRS(at + Vector3.down * 0.005f, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
            sprig.AppendTo(placement, batch.Vertices, batch.Uvs, batch.Indices, batch.Normals);
            batch.Count++;
        }

        /// <summary>One merged, distance-culled plant mesh under the fields root. Returns its triangle count.</summary>
        static int AddPlantObject(GameObject root, Mesh container, string name, Vector3 origin, PlantBatch batch,
            Material material, ShadowCastingMode shadows)
        {
            if (batch.Indices.Count == 0 || material == null)
                return 0;
            var mesh = new Mesh { name = name };
            mesh.indexFormat = batch.Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(batch.Vertices);
            mesh.SetNormals(batch.Normals);
            mesh.SetUVs(0, batch.Uvs);
            mesh.SetTriangles(batch.Indices, 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, container);

            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows;
            renderer.receiveGI = ReceiveGI.LightProbes;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(k_CropCullHeight, new Renderer[] { renderer }) });
            lod.RecalculateBounds();
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
            return batch.Indices.Count / 3;
        }

        /// <summary>The point at arc length s round the plot's outline (local along/across) and its outward direction.</summary>
        static (float along, float across, Vector2 outward) PerimeterPoint(OrientedRect plot, float s)
        {
            float l = plot.HalfLength * 2f, w = plot.HalfWidth * 2f;
            if (s < l) return (-plot.HalfLength + s, -plot.HalfWidth, new Vector2(0f, -1f));
            s -= l;
            if (s < w) return (plot.HalfLength, -plot.HalfWidth + s, new Vector2(1f, 0f));
            s -= w;
            if (s < l) return (plot.HalfLength - s, plot.HalfWidth, new Vector2(0f, 1f));
            s -= l;
            return (-plot.HalfLength, plot.HalfWidth - Mathf.Min(s, w), new Vector2(-1f, 0f));
        }

        /// <summary>Ridge height above the plot's base: crests at farm_furrows' light rows, flat in headlands and margins.</summary>
        static float FurrowHeight(OrientedRect plot, float along, float across)
        {
            var row = (across + plot.HalfWidth) / k_FurrowSpacing;
            var ridge = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * (row - k_FurrowPhase));
            var u = (along + plot.HalfLength) / Mathf.Max(plot.HalfLength * 2f, 1e-3f);
            var headlands = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.07f, 0.13f, u)) *
                            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.93f, 0.87f, u));
            var margin = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((plot.HalfWidth - Mathf.Abs(across)) / k_FieldEdgeFade));
            return k_FurrowRelief * ridge * headlands * margin;
        }

        static Mesh FurrowMesh(OrientedRect plot, float y)
        {
            var length = plot.HalfLength * 2f;
            var width = plot.HalfWidth * 2f;
            var nu = Mathf.Max(2, Mathf.CeilToInt(length / 0.25f));
            var nv = Mathf.Max(2, Mathf.CeilToInt(width / (k_FurrowSpacing / 8f)));   // 8 vertices per ridge profile
            var vertices = new Vector3[(nu + 1) * (nv + 1)];
            var uv = new Vector2[vertices.Length];
            var uv2 = new Vector2[vertices.Length];
            for (var j = 0; j <= nv; j++)
            for (var i = 0; i <= nu; i++)
            {
                var index = j * (nu + 1) + i;
                var along = -plot.HalfLength + length * i / nu;
                var across = -plot.HalfWidth + width * j / nv;
                var p = plot.ToWorld(along, across);
                vertices[index] = new Vector3(p.x, y + FurrowHeight(plot, along, across), p.y);
                // U runs along the rows over the whole plot (headlands at both ends); V repeats every 7 ridges.
                uv[index] = new Vector2((float)i / nu, (across + plot.HalfWidth) / (k_FurrowSpacing * k_FurrowsPerTile));
                uv2[index] = new Vector2((float)i / nu, (float)j / nv);
            }
            var triangles = new int[nu * nv * 6];
            var t = 0;
            for (var j = 0; j < nv; j++)
            for (var i = 0; i < nu; i++)
            {
                var a = j * (nu + 1) + i;
                var b = a + nu + 1;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
            }
            var mesh = new Mesh();
            mesh.indexFormat = vertices.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.uv2 = uv2;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material FurrowMaterial()
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>($"{k_PolyHaven}/FarmFurrows/farm_furrows_URP.mat");
            if (source == null)
                return null;
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_FurrowMaterialPath);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, k_FurrowMaterialPath);
            }
            else
            {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }
            material.SetTextureScale("_BaseMap", Vector2.one);   // the mesh UVs carry the furrow scale
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            material.SetColor("_BaseColor", new Color(0.92f, 0.87f, 0.82f));   // a touch muted against the meadow
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material SorrelMaterial(float plantHeight)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(k_SorrelTexture);
            if (texture == null)
                return null;
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_SorrelMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find(FoliageMaterialSetup.FoliageShaderName));
                AssetDatabase.CreateAsset(material, k_SorrelMaterialPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", new Color(0.92f, 1f, 0.86f));
            FoliageMaterialSetup.ConfigureFoliageCards(material, windHeight: Mathf.Max(0.15f, plantHeight), cutoff: 0.4f,
                flutterScale: 0.7f, windScale: 0.35f, translucencyStrength: 0.5f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static GrassSource[] LoadGrassSources() => new[] { "A", "B", "C", "D" }
            .Select(l => AssetDatabase.LoadAssetAtPath<GameObject>($"{k_GrassSourceDir}/Fol_Grass_{l}.fbx"))
            .Where(go => go != null)
            .Select(go => GrassSource.From(go)).Where(g => g != null).ToArray();

        /// <summary>URP Lit for the SunTemple cabbage (its own material is a built-in Standard shader: pink in URP).</summary>
        static Material CabbageMaterial()
        {
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(k_CabbageTexture);
            if (albedo == null)
                return null;
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_CabbageMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, k_CabbageMaterialPath);
            }
            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", new Color(0.58f, 0.76f, 0.46f));   // the atlas is a pale kitchen cabbage: green it up, as grown
            material.SetFloat("_Smoothness", 0.35f);   // waxy leaves
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material GrassMaterial()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(k_GrassTexture);
            if (texture == null)
                return null;
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_GrassMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find(FoliageMaterialSetup.FoliageShaderName));
                AssetDatabase.CreateAsset(material, k_GrassMaterialPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", new Color(0.78f, 0.95f, 0.6f));   // matched to the tinted meadow
            FoliageMaterialSetup.ConfigureFoliageCards(material, windHeight: 0.5f, cutoff: 0.5f,
                flutterScale: 0.6f, windScale: 0.5f, translucencyStrength: 0.45f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// A plant mesh baked into its FBX's import space (scale, axis), base at y = 0, centred on its footprint.
        /// SunTemple grass tufts use their first mesh only; a Poly Haven model merges every mesh it holds.
        /// </summary>
        sealed class GrassSource
        {
            Vector3[] m_Vertices;
            Vector3[] m_Normals;
            Vector2[] m_Uvs;
            int[] m_Indices;
            public float Height;
            public float Width;
            public int Triangles;

            public static GrassSource From(GameObject fbx, bool allMeshes = false)
            {
                var filters = fbx.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToList();
                if (!allMeshes)
                    filters = filters.Take(1).ToList();
                return FromFilters(fbx, filters);
            }

            static GrassSource FromFilters(GameObject fbx, List<MeshFilter> filters)
            {
                if (filters.Count == 0)
                    return null;

                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var uvs = new List<Vector2>();
                var indices = new List<int>();
                foreach (var filter in filters)
                {
                    var mesh = filter.sharedMesh;
                    // As the plant stands when the model is dropped in at the origin (keeps the importer's axis fix).
                    var toRoot = Matrix4x4.Translate(-fbx.transform.position) * filter.transform.localToWorldMatrix;
                    var start = vertices.Count;
                    var meshVertices = mesh.vertices;
                    var meshNormals = mesh.normals;
                    var meshUvs = mesh.uv;
                    vertices.AddRange(meshVertices.Select(v => toRoot.MultiplyPoint3x4(v)));
                    normals.AddRange(meshNormals.Length == meshVertices.Length
                        ? meshNormals.Select(n => toRoot.MultiplyVector(n).normalized)
                        : Enumerable.Repeat(Vector3.up, meshVertices.Length));
                    uvs.AddRange(meshUvs.Length == meshVertices.Length ? meshUvs : new Vector2[meshVertices.Length]);
                    for (var s = 0; s < mesh.subMeshCount; s++)
                        indices.AddRange(mesh.GetTriangles(s).Select(i => start + i));
                }
                if (vertices.Count == 0)
                    return null;

                var min = new Vector3(vertices.Min(v => v.x), vertices.Min(v => v.y), vertices.Min(v => v.z));
                var max = new Vector3(vertices.Max(v => v.x), vertices.Max(v => v.y), vertices.Max(v => v.z));
                if (max.y - min.y < 1e-4f)
                    return null;
                var foot = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                return new GrassSource
                {
                    m_Vertices = vertices.Select(v => v - foot).ToArray(),
                    m_Normals = normals.ToArray(),
                    m_Uvs = uvs.ToArray(),
                    m_Indices = indices.ToArray(),
                    Height = max.y - min.y,
                    Width = Mathf.Max(max.x - min.x, max.z - min.z),
                    Triangles = indices.Count / 3,
                };
            }

            /// <summary>One source per mesh in the model (a Poly Haven collection of separate sprigs).</summary>
            public static GrassSource[] EachMesh(GameObject fbx) =>
                fbx.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                    .Select(f => FromFilters(fbx, new List<MeshFilter> { f })).Where(g => g != null).ToArray();

            public void AppendTo(Matrix4x4 placement, List<Vector3> vertices, List<Vector2> uvs, List<int> indices,
                List<Vector3> normals = null)
            {
                var start = vertices.Count;
                foreach (var v in m_Vertices)
                    vertices.Add(placement.MultiplyPoint3x4(v));
                uvs.AddRange(m_Uvs);
                if (normals != null)
                    foreach (var n in m_Normals)
                        normals.Add(placement.MultiplyVector(n).normalized);
                foreach (var i in m_Indices)
                    indices.Add(start + i);
            }
        }

        /// <summary>One old road strip (a quad): its long centreline and the footpath width that follows it.</summary>
        sealed class Strip
        {
            Vector2 m_A, m_B, m_Axis;
            float m_Seed;
            public float PathHalf;

            public static Strip From(List<Vector2[]> triangles)
            {
                var rect = OrientedRect.From(triangles.SelectMany(t => t));
                if (rect == null)
                    return null;
                return new Strip
                {
                    m_A = rect.ToWorld(-rect.HalfLength, 0f),
                    m_B = rect.ToWorld(rect.HalfLength, 0f),
                    m_Axis = rect.Axis,
                    m_Seed = Mathf.Repeat(rect.Center.x * 0.137f + rect.Center.y * 0.291f, 100f),
                    PathHalf = Mathf.Clamp(rect.HalfWidth * k_PathShare, k_PathMinHalf, k_PathMaxHalf),
                };
            }

            public float CenterDistance(Vector2 p) => SegmentDistance(p, m_A, m_B);

            /// <summary>The laid half-width beside p: it wanders a little along the path, as hand-laid stone does.</summary>
            public float HalfAt(Vector2 p)
            {
                var along = Vector2.Dot(p - m_A, m_Axis);
                var n = Mathf.PerlinNoise(along * k_PathWobbleFreq + m_Seed, m_Seed * 0.37f) * 2f - 1f;
                return PathHalf * (1f + k_PathWobble * Mathf.Clamp(n, -1f, 1f));
            }
        }

        /// <summary>The oriented rectangle around a set of XZ points (a quad's corners): long axis = Axis.</summary>
        sealed class OrientedRect
        {
            public Vector2 Center, Axis, Side;
            public float HalfLength, HalfWidth;

            public static OrientedRect From(IEnumerable<Vector2> source)
            {
                // Distinct corners only: a quad's shared diagonal vertices would tilt the principal axis.
                var points = source.GroupBy(v => (Mathf.RoundToInt(v.x * 1000f), Mathf.RoundToInt(v.y * 1000f)))
                    .Select(g => g.First()).ToList();
                if (points.Count < 3)
                    return null;
                var center = points.Aggregate(Vector2.zero, (acc, v) => acc + v) / points.Count;
                float xx = 0f, xy = 0f, yy = 0f;
                foreach (var v in points)
                {
                    var d = v - center;
                    xx += d.x * d.x; xy += d.x * d.y; yy += d.y * d.y;
                }
                var angle = 0.5f * Mathf.Atan2(2f * xy, xx - yy);
                var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var side = new Vector2(-axis.y, axis.x);
                float minA = float.MaxValue, maxA = float.MinValue, minS = float.MaxValue, maxS = float.MinValue;
                foreach (var v in points)
                {
                    var d = v - center;
                    var a = Vector2.Dot(d, axis);
                    var s = Vector2.Dot(d, side);
                    minA = Mathf.Min(minA, a); maxA = Mathf.Max(maxA, a);
                    minS = Mathf.Min(minS, s); maxS = Mathf.Max(maxS, s);
                }
                var rect = new OrientedRect
                {
                    Center = center + axis * ((minA + maxA) * 0.5f) + side * ((minS + maxS) * 0.5f),
                    Axis = axis,
                    Side = side,
                    HalfLength = (maxA - minA) * 0.5f,
                    HalfWidth = (maxS - minS) * 0.5f,
                };
                if (rect.HalfWidth > rect.HalfLength)
                {
                    (rect.HalfLength, rect.HalfWidth) = (rect.HalfWidth, rect.HalfLength);
                    rect.Axis = side;
                    rect.Side = -axis;
                }
                return rect;
            }

            public Vector2 ToLocal(Vector2 p)
            {
                var d = p - Center;
                return new Vector2(Vector2.Dot(d, Axis), Vector2.Dot(d, Side));
            }

            public Vector2 ToWorld(float along, float across) => Center + Axis * along + Side * across;

            /// <summary>0 inside, else the distance to the rectangle.</summary>
            public float Distance(Vector2 p)
            {
                var l = ToLocal(p);
                var dx = Mathf.Max(Mathf.Abs(l.x) - HalfLength, 0f);
                var dy = Mathf.Max(Mathf.Abs(l.y) - HalfWidth, 0f);
                return Mathf.Sqrt(dx * dx + dy * dy);
            }
        }

        // ------------------------------------------------------------------ geometry helpers
        static bool Uses(Renderer r, string materialName) =>
            r.sharedMaterials.Any(m => m != null && m.name == materialName);

        static IEnumerable<Vector2[]> WorldTrianglesXZ(MeshRenderer r)
        {
            var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            var vertices = mesh != null ? mesh.vertices : null;
            var indices = mesh != null ? mesh.triangles : null;
            if (vertices == null || vertices.Length == 0 || indices == null || indices.Length == 0)
            {
                // Unreadable mesh: fall back to its world bounds as a rectangle.
                var b = r.bounds;
                var q = new[] { new Vector2(b.min.x, b.min.z), new Vector2(b.max.x, b.min.z), new Vector2(b.max.x, b.max.z), new Vector2(b.min.x, b.max.z) };
                yield return new[] { q[0], q[1], q[2] };
                yield return new[] { q[0], q[2], q[3] };
                yield break;
            }
            var m = r.transform.localToWorldMatrix;
            for (var i = 0; i + 2 < indices.Length; i += 3)
            {
                var a = m.MultiplyPoint3x4(vertices[indices[i]]);
                var b = m.MultiplyPoint3x4(vertices[indices[i + 1]]);
                var c = m.MultiplyPoint3x4(vertices[indices[i + 2]]);
                yield return new[] { new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z) };
            }
        }

        /// <summary>Distance in XZ to the union of triangles: negative inside (depth to the nearest edge).</summary>
        static float SignedDistance(Vector2 p, List<Vector2[]> triangles)
        {
            var inside = false;
            var best = float.MaxValue;
            foreach (var tri in triangles)
            {
                if (!inside && InTriangle(p, tri[0], tri[1], tri[2]))
                    inside = true;
                best = Mathf.Min(best, Mathf.Min(SegmentDistance(p, tri[0], tri[1]),
                    Mathf.Min(SegmentDistance(p, tri[1], tri[2]), SegmentDistance(p, tri[2], tri[0]))));
            }
            if (!inside)
                return best;
            // Inside: interior edges between a strip's own triangles would read as "edges"; depth is approximated by the
            // distance to the nearest edge that no other triangle shares (outline edges only).
            return -OutlineDistance(p, triangles);
        }

        static float OutlineDistance(Vector2 p, List<Vector2[]> triangles)
        {
            var best = float.MaxValue;
            foreach (var tri in triangles)
            for (var e = 0; e < 3; e++)
            {
                var a = tri[e];
                var b = tri[(e + 1) % 3];
                var mid = (a + b) * 0.5f;
                var normal = new Vector2(-(b - a).y, (b - a).x).normalized * 0.02f;
                // An outline edge has empty space on one side of its midpoint.
                if (Covered(mid + normal, triangles) && Covered(mid - normal, triangles))
                    continue;
                best = Mathf.Min(best, SegmentDistance(p, a, b));
            }
            return best == float.MaxValue ? 0f : best;
        }

        static bool Covered(Vector2 p, List<Vector2[]> triangles) => triangles.Any(t => InTriangle(p, t[0], t[1], t[2]));

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var d1 = Cross(p, a, b);
            var d2 = Cross(p, b, c);
            var d3 = Cross(p, c, a);
            var hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
            var hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNeg && hasPos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        static Bounds MeshWorldBounds(MeshRenderer r)
        {
            var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            if (mesh == null)
                return r.bounds;
            var local = mesh.bounds;
            var m = r.transform.localToWorldMatrix;
            var world = new Bounds(m.MultiplyPoint3x4(local.center), Vector3.zero);
            for (var i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                world.Encapsulate(m.MultiplyPoint3x4(corner));
            }
            return world;
        }

        static Rect? WorldBoundsXZ(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
                return null;
            var b = rs[0].bounds;
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            return Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
        }

        static float DistanceToRect(Vector2 p, Rect r)
        {
            var dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax);
            var dy = Mathf.Max(r.yMin - p.y, 0f, p.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
