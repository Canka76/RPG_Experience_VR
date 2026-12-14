using LightSouls.World;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 – Fallback door look used when the Poly Haven castle door is not in the project: a primitive stone frame and
    /// one wooden panel on a hinge at the left edge of the opening (driven by <see cref="DoorSwing"/>).
    /// </summary>
    internal static class PlaceholderDoorBuilder
    {
        // Dimensions in metres. Pivot = floor, centre of the doorway; the player approaches from -Z.
        const float k_OpeningWidth = 1.05f;
        const float k_OpeningHeight = 2.2f;
        const float k_PostWidth = 0.15f;
        const float k_FrameDepth = 0.2f;
        const float k_PanelThickness = 0.06f;
        const float k_PanelGap = 0.035f;

        static readonly Color s_StoneColor = new Color(0.45f, 0.45f, 0.48f);
        static readonly Color s_DoorWoodColor = new Color(0.32f, 0.2f, 0.11f);

        public static DoorVisual Build(Transform root)
        {
            var stone = EditorAssetUtility.GetOrCreateMaterial("Placeholder_Stone", s_StoneColor);
            var doorWood = EditorAssetUtility.GetOrCreateMaterial("Placeholder_DoorWood", s_DoorWoodColor);

            // Frame (solid colliders).
            var frame = EditorAssetUtility.CreateEmpty("Frame", root, Vector3.zero);
            var postHeight = k_OpeningHeight + k_PostWidth;
            var postX = (k_OpeningWidth + k_PostWidth) * 0.5f;
            var postScale = new Vector3(k_PostWidth, postHeight, k_FrameDepth);
            EditorAssetUtility.CreatePart("PostLeft", PrimitiveType.Cube, frame, new Vector3(-postX, postHeight * 0.5f, 0f),
                postScale, stone, keepCollider: true);
            EditorAssetUtility.CreatePart("PostRight", PrimitiveType.Cube, frame, new Vector3(postX, postHeight * 0.5f, 0f),
                postScale, stone, keepCollider: true);
            EditorAssetUtility.CreatePart("Lintel", PrimitiveType.Cube, frame,
                new Vector3(0f, k_OpeningHeight + k_PostWidth * 0.5f, 0f),
                new Vector3(k_OpeningWidth + 2f * k_PostWidth, k_PostWidth, k_FrameDepth), stone, keepCollider: true);

            // Panel on a hinge at the left edge of the opening; DoorSwing rotates the hinge (default angle swings toward +Z).
            var hinge = EditorAssetUtility.CreateEmpty("Hinge", root, new Vector3(-k_OpeningWidth * 0.5f, 0f, 0f));
            var panelWidth = k_OpeningWidth - k_PanelGap;
            var panelHeight = k_OpeningHeight - k_PanelGap;
            EditorAssetUtility.CreatePart("Panel", PrimitiveType.Cube, hinge,
                new Vector3(panelWidth * 0.5f, panelHeight * 0.5f, 0f),
                new Vector3(panelWidth, panelHeight, k_PanelThickness), doorWood, keepCollider: true);
            var swing = hinge.gameObject.AddComponent<DoorSwing>();

            // The trigger covers the opening plus one post width, as before the castle door existed.
            var opening = new Bounds(new Vector3(0f, k_OpeningHeight * 0.5f, 0f),
                new Vector3(k_OpeningWidth + k_PostWidth, k_OpeningHeight, k_PanelThickness));
            return new DoorVisual(opening, new[] { swing });
        }
    }
}
