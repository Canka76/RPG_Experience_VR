using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Read-only graphics audit of the active scene as markdown: environment, lights, probes, volumes, materials and
    /// shaders, geometry, LODs, particles and static flags. Changes nothing.
    /// </summary>
    public static class GraphicsAudit
    {
        const int k_ListLimit = 25;

        [MenuItem("LightSouls/Graphics/Audit Active Scene (Console)")]
        static void AuditMenu() => Debug.Log(AuditActiveScene());

        public static string AuditActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            var sb = new StringBuilder();
            sb.AppendLine($"## Audit: {scene.name} (`{scene.path}`)");
            sb.AppendLine();

            AppendEnvironment(sb);
            AppendLights(sb);
            AppendProbes(sb);
            AppendVolumes(sb);
            AppendRenderers(sb);
            AppendParticles(sb);
            return sb.ToString();
        }

        /// <summary>Renderers in the active scene whose hierarchy path contains <paramref name="token"/>: materials, GI, lightmap and UV2 state.</summary>
        public static string Inspect(string token, int max)
        {
            var sb = new StringBuilder();
            var matches = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => GraphicsCapture.PathOf(r.transform).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
            sb.AppendLine($"{matches.Count} renderers match '{token}'");
            foreach (var r in matches.Take(max))
            {
                Mesh mesh = null;
                if (r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
                else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                var mr = r as MeshRenderer;
                sb.AppendLine($"- {GraphicsCapture.PathOf(r.transform)} active={r.gameObject.activeInHierarchy && r.enabled} pos={r.transform.position:F1} scale={r.transform.lossyScale:F2}");
                sb.AppendLine($"    mesh={(mesh != null ? $"{mesh.name} tris={GraphicsCapture.TriangleCount(r)} uv2={mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1)} readable={mesh.isReadable} asset={AssetDatabase.GetAssetPath(mesh)}" : "none")}");
                sb.AppendLine($"    static={flags} receiveGI={(mr != null ? mr.receiveGI.ToString() : "-")} lightmapIndex={r.lightmapIndex} scaleInLightmap={(mr != null ? mr.scaleInLightmap : 0):F2} probes={r.lightProbeUsage} shadows={r.shadowCastingMode}");
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { sb.AppendLine("    mat=<null>"); continue; }
                    var baseMap = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    var baseColor = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.clear;
                    sb.AppendLine($"    mat={m.name} shader={m.shader.name} baseColor={baseColor} baseMap={(baseMap != null ? baseMap.name : "none")} keywords=[{string.Join(" ", m.shaderKeywords)}] path={AssetDatabase.GetAssetPath(m)}");
                }
            }
            return sb.ToString();
        }

        /// <summary>Every mesh in a model asset: vertices, UV channel and range, bounds, and the node's world transform.</summary>
        public static string DescribeModel(string assetPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (model == null)
                return $"no model at {assetPath}";
            var sb = new StringBuilder();
            sb.AppendLine($"root pos={model.transform.position} rot={model.transform.eulerAngles} scale={model.transform.lossyScale}");
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = f.sharedMesh;
                if (mesh == null) { sb.AppendLine($"- {f.name}: no mesh"); continue; }
                var uv = mesh.uv;
                var range = uv.Length > 0
                    ? $"u {uv.Min(v => v.x):0.00}..{uv.Max(v => v.x):0.00} v {uv.Min(v => v.y):0.00}..{uv.Max(v => v.y):0.00}"
                    : "none";
                sb.AppendLine($"- {f.name}: verts={mesh.vertexCount} tris={mesh.triangles.Length / 3} subMeshes={mesh.subMeshCount} " +
                              $"uv0={uv.Length} ({range}) bounds={mesh.bounds} nodeRot={f.transform.eulerAngles} nodeScale={f.transform.lossyScale} " +
                              $"mat={f.GetComponent<Renderer>()?.sharedMaterial?.name}");
            }
            return sb.ToString();
        }

        /// <summary>Materials used in the open scene with renderer count, triangles and summed bounds area (XZ), largest first.</summary>
        public static string MaterialUsage(string max)
        {
            var limit = int.TryParse(max, out var n) ? n : 40;
            var usage = new Dictionary<Material, (int count, long tris, float area, string sample)>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                var area = r.bounds.size.x * r.bounds.size.z;
                foreach (var m in r.sharedMaterials.Where(m => m != null).Distinct())
                {
                    usage.TryGetValue(m, out var u);
                    usage[m] = (u.count + 1, u.tris + GraphicsCapture.TriangleCount(r), u.area + area, u.sample ?? GraphicsCapture.PathOf(r.transform));
                }
            }
            var sb = new StringBuilder();
            foreach (var kv in usage.OrderByDescending(kv => kv.Value.area).Take(limit))
                sb.AppendLine($"- {kv.Key.name} [{kv.Key.shader.name}] renderers={kv.Value.count} tris={kv.Value.tris} areaXZ={kv.Value.area:F0} e.g. {kv.Value.sample}");
            return sb.ToString();
        }

        static void AppendEnvironment(StringBuilder sb)
        {
            Lightmapping.TryGetLightingSettings(out var settings);
            sb.AppendLine("### Environment");
            sb.AppendLine($"- skybox: {(RenderSettings.skybox != null ? $"{RenderSettings.skybox.name} ({RenderSettings.skybox.shader.name})" : "none")}");
            sb.AppendLine($"- ambient: mode={RenderSettings.ambientMode} intensity={RenderSettings.ambientIntensity:F2} sky={RenderSettings.ambientSkyColor} equator={RenderSettings.ambientEquatorColor} ground={RenderSettings.ambientGroundColor}");
            sb.AppendLine($"- fog: {RenderSettings.fog} mode={RenderSettings.fogMode} color={RenderSettings.fogColor} density={RenderSettings.fogDensity:F4} linear={RenderSettings.fogStartDistance:F0}-{RenderSettings.fogEndDistance:F0}");
            sb.AppendLine($"- reflections: {RenderSettings.defaultReflectionMode} res={RenderSettings.defaultReflectionResolution} intensity={RenderSettings.reflectionIntensity:F2}; sun={(RenderSettings.sun != null ? RenderSettings.sun.name : "none")}");
            if (settings != null)
                sb.AppendLine($"- lightingSettings: {settings.name} bakedGI={settings.bakedGI} realtimeGI={settings.realtimeGI} mixed={settings.mixedBakeMode} lightmapper={settings.lightmapper} res={settings.lightmapResolution} max={settings.lightmapMaxSize} dir={settings.directionalityMode} ao={settings.ao} bounces={settings.maxBounces}");
            else
                sb.AppendLine("- lightingSettings: none assigned");

            var lightmaps = LightmapSettings.lightmaps;
            var lmSizes = lightmaps?.Where(l => l.lightmapColor != null).Select(l => $"{l.lightmapColor.width}") ?? Enumerable.Empty<string>();
            sb.AppendLine($"- lightmaps: {lightmaps?.Length ?? 0} [{string.Join(",", lmSizes)}], lightProbes={(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)} baked probes");
            sb.AppendLine();
        }

        static void AppendLights(StringBuilder sb)
        {
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"### Lights ({lights.Length})");
            var groups = lights.GroupBy(l => $"{l.type}/{l.lightmapBakeType}/{(l.shadows == LightShadows.None ? "noShadow" : "shadow")}");
            foreach (var g in groups.OrderBy(g => g.Key))
                sb.AppendLine($"- {g.Key}: {g.Count()} (active {g.Count(l => l.isActiveAndEnabled)})");
            sb.AppendLine();
            sb.AppendLine("| light | type | mode | shadows | intensity | range | color | active |");
            sb.AppendLine("|---|---|---|---|---:|---:|---|---|");
            foreach (var l in lights.OrderByDescending(l => l.type == LightType.Directional).ThenByDescending(l => l.intensity).Take(k_ListLimit))
                sb.AppendLine($"| {GraphicsCapture.PathOf(l.transform)} | {l.type} | {l.lightmapBakeType} | {l.shadows} | {l.intensity:F2} | {l.range:F1} | #{ColorUtility.ToHtmlStringRGB(l.color)} | {l.isActiveAndEnabled} |");
            if (lights.Length > k_ListLimit) sb.AppendLine($"| … {lights.Length - k_ListLimit} more | | | | | | | |");
            sb.AppendLine();
        }

        static void AppendProbes(StringBuilder sb)
        {
            var rps = Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var lpgs = Object.FindObjectsByType<LightProbeGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine("### Probes");
            sb.AppendLine($"- reflection probes: {rps.Length} — " + string.Join("; ", rps.Select(p => $"{p.name} {p.mode} res={p.resolution} box={p.boxProjection} size={p.size} baked={(p.bakedTexture != null)}")));
            sb.AppendLine($"- light probe groups: {lpgs.Length}, probes={lpgs.Sum(g => g.probePositions.Length)}");
            sb.AppendLine();
        }

        static void AppendVolumes(StringBuilder sb)
        {
            var vols = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"### Volumes ({vols.Length})");
            foreach (var v in vols)
            {
                var p = v.sharedProfile;
                var comps = p != null ? string.Join(", ", p.components.Where(c => c.active).Select(c => c.GetType().Name)) : "no profile";
                sb.AppendLine($"- {GraphicsCapture.PathOf(v.transform)} global={v.isGlobal} prio={v.priority} weight={v.weight} profile={(p != null ? AssetDatabase.GetAssetPath(p) : "-")} [{comps}]");
            }
            sb.AppendLine();
        }

        static void AppendRenderers(StringBuilder sb)
        {
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var active = renderers.Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
            long tris = active.Sum(GraphicsCapture.TriangleCount);

            var byShader = new Dictionary<string, int>();
            var matSet = new HashSet<Material>();
            var bad = new List<string>();
            var nullSlots = new List<string>();
            var transparent = new HashSet<Material>();
            var noInstancing = new HashSet<Material>();
            foreach (var r in active)
            {
                var ms = r.sharedMaterials;
                for (var i = 0; i < ms.Length; i++)
                {
                    var m = ms[i];
                    if (m == null)
                    {
                        if (nullSlots.Count < k_ListLimit && !(r is ParticleSystemRenderer)) nullSlots.Add(GraphicsCapture.PathOf(r.transform));
                        continue;
                    }
                    matSet.Add(m);
                    var sn = m.shader != null ? m.shader.name : "<null>";
                    byShader.TryGetValue(sn, out var c);
                    byShader[sn] = c + 1;
                    if (GraphicsCapture.IsBadShader(m.shader) && bad.Count < k_ListLimit)
                        bad.Add($"{GraphicsCapture.PathOf(r.transform)} [{m.name} / {sn}]");
                    if (m.renderQueue >= (int)RenderQueue.Transparent) transparent.Add(m);
                    if (!m.enableInstancing) noInstancing.Add(m);
                }
            }

            int staticBatch = 0, contributeGi = 0, lodGroups = Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Length;
            int skinned = active.Count(r => r is SkinnedMeshRenderer);
            var nonFinite = new List<string>();
            var heavy = new List<(string, long)>();
            foreach (var r in active)
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0) staticBatch++;
                if ((flags & StaticEditorFlags.ContributeGI) != 0) contributeGi++;
                var b = r.bounds;
                if (!float.IsFinite(b.center.x) || !float.IsFinite(b.extents.x))
                    nonFinite.Add(GraphicsCapture.PathOf(r.transform));
                var t = GraphicsCapture.TriangleCount(r);
                if (t > 20000) heavy.Add((GraphicsCapture.PathOf(r.transform), t));
            }

            sb.AppendLine("### Geometry & materials");
            sb.AppendLine($"- renderers: {renderers.Length} total, {active.Count} active ({skinned} skinned); triangles (all active, no culling/LOD) = {tris:N0}");
            sb.AppendLine($"- static: batching={staticBatch}, contributeGI={contributeGi}; LODGroups={lodGroups}");
            sb.AppendLine($"- unique materials: {matSet.Count}; transparent: {transparent.Count}; instancing off: {noInstancing.Count}");
            sb.AppendLine("- shaders: " + string.Join(", ", byShader.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}×{kv.Value}")));
            if (bad.Count > 0) sb.AppendLine("- **bad/legacy shaders**: " + string.Join("; ", bad));
            if (nullSlots.Count > 0) sb.AppendLine("- **null material slots**: " + string.Join("; ", nullSlots));
            if (nonFinite.Count > 0) sb.AppendLine("- **non-finite bounds**: " + string.Join("; ", nonFinite.Take(k_ListLimit)));
            if (heavy.Count > 0) sb.AppendLine("- heavy meshes (>20k tris): " + string.Join("; ", heavy.OrderByDescending(h => h.Item2).Take(k_ListLimit).Select(h => $"{h.Item1}={h.Item2:N0}")));
            sb.AppendLine();
        }

        static void AppendParticles(StringBuilder sb)
        {
            var systems = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            sb.AppendLine($"### Particles ({systems.Length})");
            foreach (var ps in systems.Take(k_ListLimit))
            {
                var r = ps.GetComponent<ParticleSystemRenderer>();
                var m = r != null ? r.sharedMaterial : null;
                sb.AppendLine($"- {GraphicsCapture.PathOf(ps.transform)} max={ps.main.maxParticles} rate={ps.emission.rateOverTime.constantMax:F0} mode={r?.renderMode} mat={(m != null ? $"{m.name}/{m.shader.name}" : "none")}");
            }
            if (systems.Length > k_ListLimit) sb.AppendLine($"- … {systems.Length - k_ListLimit} more");
            sb.AppendLine();
        }
    }
}
