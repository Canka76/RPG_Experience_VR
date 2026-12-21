using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu "LightSouls/World/Hub Roof (Workshop Becomes A House)": closes Usta's workshop overhead so it reads as a room
    /// inside a house instead of an open courtyard. Tiles the Decrepit Dungeon kit's ceiling over the walls' footprint,
    /// adds dark timber cross-beams and two lanterns hanging from them (baked warm lights). Lives in its own
    /// "Environment/Roof" group, rebuilt on every run; <see cref="HubEnvironmentBuilder"/> calls it too, so a courtyard
    /// rebuild keeps the roof. Rebake the Hub's lighting afterwards.
    /// </summary>
    public static class HubRoofBuilder
    {
        const string k_MenuPath = "LightSouls/World/Hub Roof (Workshop Becomes A House)";
        const string k_SceneName = "Hub";
        const string k_EnvironmentRoot = "Environment";
        const string k_WallsGroup = "Walls";
        const string k_RoofGroup = "Roof";
        const string k_CeilingPath = "Assets/Decrepit Dungeon LITE/Prefabs/Walls/Ceiling.prefab";
        const string k_BeamMaterialSource = "Assets/ThirdParty/PolyHaven/DarkWoodenPlanks/dark_wooden_planks_URP.mat";
        const string k_BeamMaterialPath = "Assets/LightSouls/Data/Materials/M_Hub_Beam.mat";
        const string k_BoardMaterialSource = "Assets/ThirdParty/PolyHaven/WeatheredBrownPlanks/weathered_brown_planks_URP.mat";
        const string k_BoardMaterialPath = "Assets/LightSouls/Data/Materials/M_Hub_CeilingBoards.mat";
        const string k_IronMaterialSource = "Assets/ThirdParty/PolyHaven/MetalPlate02/metal_plate_02_URP.mat";

        const float k_CeilingSink = 0.05f;      // tiles rest a hair into the wall tops: no light leak along the seam
        const float k_BeamSpacing = 2.6f;
        const float k_BeamWidth = 0.24f;
        const float k_BeamDepth = 0.3f;
        const float k_LanternDrop = 1.1f;       // below the beams, still well above a raised hand (~2.4 m)
        const float k_LanternHeight = 0.45f;
        static readonly Color k_LanternLight = new Color(1f, 0.67f, 0.32f);   // torchlight #FFAB52

        [MenuItem(k_MenuPath)]
        static void Menu()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != k_SceneName)
            {
                EditorUtility.DisplayDialog("Hub Roof", $"Open the {k_SceneName} scene first.", "OK");
                return;
            }
            Debug.Log(Build(scene));
            EnvironmentPlacer.Save(scene);
        }

        /// <summary>Builds (or rebuilds) the roof in the open Hub scene. Does not save.</summary>
        public static string Build(Scene scene)
        {
            var environment = scene.GetRootGameObjects().FirstOrDefault(r => r.name == k_EnvironmentRoot);
            var walls = environment != null ? environment.transform.Find(k_WallsGroup) : null;
            if (walls == null || !EnvironmentPlacer.TryGetWorldBounds(walls.gameObject, out var footprint))
                return "[HubRoof] No Environment/Walls in this scene: build the courtyard first.";

            var old = environment.transform.Find(k_RoofGroup);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var roof = EnvironmentPlacer.Group(environment.transform, k_RoofGroup);

            var top = footprint.max.y;
            var tiles = BuildCeiling(roof, footprint, top);
            var beams = BuildBeams(roof, footprint, top, out var beamY);
            var lanterns = BuildLanterns(roof, footprint, beamY);
            return $"[HubRoof] Roof over {footprint.size.x:0.0}×{footprint.size.z:0.0} m at {top:0.00} m: {tiles} ceiling tiles, {beams} beams, {lanterns} lanterns.";
        }

        static int BuildCeiling(Transform roof, Bounds footprint, float top)
        {
            var ceiling = AssetDatabase.LoadAssetAtPath<GameObject>(k_CeilingPath);
            if (ceiling == null)
                return 0;

            var probe = EnvironmentPlacer.Place(ceiling, roof, Vector3.zero, 0f);
            EnvironmentPlacer.TryGetWorldBounds(probe, out var tile);
            Object.DestroyImmediate(probe);
            var tileSize = Mathf.Max(0.5f, Mathf.Max(tile.size.x, tile.size.z));

            var nx = Mathf.Max(1, Mathf.CeilToInt(footprint.size.x / tileSize));
            var nz = Mathf.Max(1, Mathf.CeilToInt(footprint.size.z / tileSize));
            var scale = Mathf.Max(footprint.size.x / (nx * tileSize), footprint.size.z / (nz * tileSize));
            var step = tileSize * scale;

            // The kit tile is dungeon brick; a house is boarded overhead.
            var boards = CopyMaterial(k_BoardMaterialSource, k_BoardMaterialPath, new Vector2(2f, 2f), new Color(0.62f, 0.54f, 0.47f));
            var group = EnvironmentPlacer.Group(roof, "Ceiling");
            var count = 0;
            for (var x = 0; x < nx; x++)
            for (var z = 0; z < nz; z++)
            {
                var center = new Vector3(footprint.min.x + (x + 0.5f) * step, top, footprint.min.z + (z + 0.5f) * step);
                var instance = EnvironmentPlacer.Place(ceiling, group, center, 90f * ((x * 7 + z * 3) % 4), scale);
                // Re-centre on the cell and seat the underside on the wall tops.
                EnvironmentPlacer.TryGetWorldBounds(instance, out var b);
                instance.transform.position += new Vector3(center.x - b.center.x, top - k_CeilingSink - b.min.y, center.z - b.center.z);
                instance.name = $"Ceiling {x},{z}";
                EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.SceneryFlags);
                foreach (var r in instance.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = ShadowCastingMode.TwoSided;
                    if (boards != null)
                        EnvironmentPlacer.SetMaterial(r, boards);
                }   // seals the room for the moon's shadow map too
                count++;
            }
            return count;
        }

        static int BuildBeams(Transform roof, Bounds footprint, float top, out float beamY)
        {
            // Dark planks along the beam, tiled to its length so the grain is not smeared, slightly warmer.
            var material = CopyMaterial(k_BeamMaterialSource, k_BeamMaterialPath, new Vector2(0.25f, 4f), new Color(0.5f, 0.4f, 0.33f));
            var group = EnvironmentPlacer.Group(roof, "Beams");
            beamY = top - k_CeilingSink - k_BeamDepth * 0.5f;

            var count = Mathf.Max(2, Mathf.RoundToInt(footprint.size.x / k_BeamSpacing));
            var spacing = footprint.size.x / (count + 1);
            for (var i = 1; i <= count; i++)
            {
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(beam.GetComponent<Collider>());   // out of reach overhead: no physics cost
                beam.name = $"Beam {i}";
                beam.transform.SetParent(group, false);
                beam.transform.position = new Vector3(footprint.min.x + i * spacing, beamY, footprint.center.z);
                beam.transform.localScale = new Vector3(k_BeamWidth, k_BeamDepth, footprint.size.z);
                if (material != null)
                    beam.GetComponent<Renderer>().sharedMaterial = material;
                EnvironmentPlacer.SetStaticRecursive(beam, EnvironmentPlacer.SceneryFlags);
            }
            return count;
        }

        static int BuildLanterns(Transform roof, Bounds footprint, float beamY)
        {
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>(EnvironmentArt.LanternPath);
            if (lantern == null)
                return 0;

            var iron = AssetDatabase.LoadAssetAtPath<Material>(k_IronMaterialSource);
            var group = EnvironmentPlacer.Group(roof, "Hanging Lanterns");
            var count = Mathf.Max(2, Mathf.RoundToInt(footprint.size.x / k_BeamSpacing));
            var spacing = footprint.size.x / (count + 1);
            var placed = 0;
            // Two lanterns, on the second beam from each side wall, over the middle of the room.
            foreach (var beamIndex in new[] { 2, count - 1 }.Distinct())
            {
                if (beamIndex < 1 || beamIndex > count)
                    continue;
                var x = footprint.min.x + beamIndex * spacing;
                var hang = new Vector3(x, beamY - k_BeamDepth * 0.5f, footprint.center.z);
                var bottom = hang - Vector3.up * k_LanternDrop;

                var instance = EnvironmentPlacer.Place(lantern, group, bottom, 0f);
                EnvironmentPlacer.ScaleToSize(instance, k_LanternHeight);
                EnvironmentPlacer.RemoveColliders(instance);
                EnvironmentPlacer.TryGetWorldBounds(instance, out var b);
                instance.transform.position += new Vector3(x - b.center.x, bottom.y - b.min.y, footprint.center.z - b.center.z);
                instance.name = $"Hanging Lantern {placed + 1}";
                EnvironmentPlacer.SetStaticRecursive(instance, EnvironmentPlacer.DynamicLookFlags);
                EnvironmentPlacer.TryGetWorldBounds(instance, out b);

                var chain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(chain.GetComponent<Collider>());
                chain.name = "Chain";
                chain.transform.SetParent(instance.transform, true);
                var length = Mathf.Max(0.05f, hang.y - b.max.y);
                chain.transform.position = new Vector3(x, b.max.y + length * 0.5f, footprint.center.z);
                chain.transform.localScale = Vector3.one;
                chain.transform.localScale = DivideByLossy(new Vector3(0.025f, length * 0.5f, 0.025f), chain.transform.parent.lossyScale);
                if (iron != null)
                    chain.GetComponent<Renderer>().sharedMaterial = iron;
                chain.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                var light = new GameObject("Lantern Light").AddComponent<Light>();
                light.transform.SetParent(instance.transform, false);
                light.transform.position = b.center;
                light.type = LightType.Point;
                light.color = k_LanternLight;
                light.intensity = 4.5f;
                light.range = 10f;
                light.shadows = LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Baked;
                placed++;
            }
            return placed;
        }

        static Vector3 DivideByLossy(Vector3 world, Vector3 lossy) =>
            new Vector3(world.x / Mathf.Max(1e-4f, Mathf.Abs(lossy.x)), world.y / Mathf.Max(1e-4f, Mathf.Abs(lossy.y)), world.z / Mathf.Max(1e-4f, Mathf.Abs(lossy.z)));

        /// <summary>A project-owned copy of a Poly Haven material with its own tiling and tint, refreshed on every build.</summary>
        static Material CopyMaterial(string sourcePath, string path, Vector2 tiling, Color tint)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (source == null)
                return null;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(source);
            }
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
