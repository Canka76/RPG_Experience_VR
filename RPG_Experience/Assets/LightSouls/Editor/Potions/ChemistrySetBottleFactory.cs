using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K5.4 – Builds a potion "Visual" from three meshes of Poly Haven's "chemistry_set" (CC0): a clear reagent bottle,
    /// its cork and a liquid ("content") mesh. The FBX lays its 50 parts out on a grid, and every part has its pivot at the
    /// bottom centre of its own mesh, so the three parts are stacked at the local origin with the neck along +Y.
    /// The liquid gets its own renderer named "Liquid" with the potion's liquid material (tinted by PotionLiquidTint).
    /// The clear bottle is used rather than the brown one so the red/blue liquid stays readable; "bottle_dark_d" has the
    /// same shape if the art direction prefers it.
    /// </summary>
    internal static class ChemistrySetBottleFactory
    {
        const string k_BottleNode = "chemistry_set_bottle_clear_d";
        const string k_StopperNode = "chemistry_set_bottle_clear_d_cork";
        const string k_LiquidNode = "chemistry_set_bottle_content_d";
        const string k_GlassMaterialKeyword = "glass";

        // The real bottle is 5 cm × 10.7 cm. Scaled up to read as a game potion in VR (the placeholder was 20 cm).
        const float k_TargetHeight = 0.16f;
        // The content mesh is 0.3–3.4 cm high; the bottle shoulder starts around ~7 cm.
        // Stretching 1.25× keeps the fill comfortably below the shoulder without accentuating the top dome.
        const float k_LiquidFillScale = 1.25f;
        // The content radius (2.3 cm) equals the inner wall radius; shrink slightly so the glass does not z-fight with it.
        const float k_LiquidRadiusScale = 0.93f;

        /// <summary>True when the chemistry set FBX and the three nodes used here are in the project.</summary>
        public static bool IsAvailable => TryFindParts(out _, out _, out _, out _);

        /// <summary>
        /// Creates the "Visual" child under <paramref name="root"/>. Returns null (and logs) when the model is missing.
        /// </summary>
        public static Transform CreateVisual(Transform root, Material liquidMaterial, out Renderer liquid)
        {
            liquid = null;
            if (!TryFindParts(out var modelRoot, out var bottleNode, out var stopperNode, out var liquidNode))
            {
                Debug.LogError($"[Potions] '{ThirdPartyArt.ChemistrySetModelPath}' or its bottle nodes are missing.");
                return null;
            }

            WarnIfGlassMaterialMissing();

            var visual = EditorAssetUtility.CreateEmpty(PotionEditorUtility.VisualName, root, Vector3.zero);
            CopyPart(modelRoot, bottleNode, visual, "Bottle");
            CopyPart(modelRoot, stopperNode, visual, "Stopper");

            var fill = EditorAssetUtility.CreateEmpty("LiquidFill", visual, Vector3.zero);
            fill.localScale = new Vector3(k_LiquidRadiusScale, k_LiquidFillScale, k_LiquidRadiusScale);
            liquid = CopyPart(modelRoot, liquidNode, fill, "Liquid");
            liquid.sharedMaterial = liquidMaterial;

            ScaleToHeight(visual);
            return visual;
        }

        static bool TryFindParts(out Transform modelRoot, out Transform bottle, out Transform stopper, out Transform liquid)
        {
            var model = ThirdPartyArt.LoadModel(ThirdPartyArt.ChemistrySetModelPath);
            modelRoot = model != null ? model.transform : null;
            bottle = FindMeshNode(modelRoot, k_BottleNode);
            stopper = FindMeshNode(modelRoot, k_StopperNode);
            liquid = FindMeshNode(modelRoot, k_LiquidNode);
            return bottle != null && stopper != null && liquid != null;
        }

        static Transform FindMeshNode(Transform modelRoot, string nodeName)
        {
            if (modelRoot == null)
                return null;

            foreach (var filter in modelRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.name == nodeName && filter.sharedMesh != null)
                    return filter.transform;
            }

            return null;
        }

        /// <summary>A new GameObject showing <paramref name="source"/>'s mesh with its import rotation/scale, at the local origin.</summary>
        static Renderer CopyPart(Transform modelRoot, Transform source, Transform parent, string partName)
        {
            var part = new GameObject(partName).transform;
            part.SetParent(parent, false);
            part.localRotation = Quaternion.Inverse(modelRoot.rotation) * source.rotation;
            part.localScale = Divide(source.lossyScale, modelRoot.lossyScale);

            part.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var partRenderer = part.gameObject.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterials = RemapMaterials(source.GetComponent<MeshRenderer>().sharedMaterials);
            return partRenderer;
        }

        /// <summary>
        /// Swaps the FBX's imported materials for the generated URP ones (glass → transparent variant) when they exist.
        /// </summary>
        static Material[] RemapMaterials(Material[] imported)
        {
            var opaque = ThirdPartyArt.LoadMaterial(ThirdPartyArt.ChemistrySetMaterialPath);
            var glass = ThirdPartyArt.LoadMaterial(ThirdPartyArt.ChemistrySetGlassMaterialPath);

            var materials = new Material[imported.Length];
            for (var i = 0; i < imported.Length; i++)
            {
                var isGlass = imported[i] != null && imported[i].name.Contains(k_GlassMaterialKeyword);
                var generated = isGlass ? glass : opaque;
                materials[i] = generated != null ? generated : imported[i];
            }

            return materials;
        }

        static void ScaleToHeight(Transform visual)
        {
            if (RendererBoundsUtility.TryGetBounds(visual, visual, out var bounds) && bounds.size.y > 0f)
                visual.localScale = Vector3.one * (k_TargetHeight / bounds.size.y);
        }

        static Vector3 Divide(Vector3 value, Vector3 divisor) =>
            new Vector3(value.x / divisor.x, value.y / divisor.y, value.z / divisor.z);

        static void WarnIfGlassMaterialMissing()
        {
            if (ThirdPartyArt.LoadMaterial(ThirdPartyArt.ChemistrySetGlassMaterialPath) == null)
            {
                Debug.LogWarning($"[Potions] '{ThirdPartyArt.ChemistrySetGlassMaterialPath}' not found – the bottle uses the FBX's " +
                                 "imported (opaque) glass and hides the liquid. Run 'LightSouls/Art/Create URP Materials From PBR Folder' " +
                                 "on Assets/ThirdParty/PolyHaven/ChemistrySet, then rebuild the potion visuals.");
            }
        }
    }
}
