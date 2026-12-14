using System;
using System.Collections.Generic;
using System.Linq;
using LightSouls.World;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 – Builds the transition door's look from Poly Haven's "large_castle_door" (CC0), a double door with three
    /// nodes: "*_frame", "*_left" and "*_right". The model keeps its real size (≈ 2.0 m × 2.95 m); the trigger is sized to it.
    /// Each leaf gets its own upright hinge at the leaf's pivot (the outer edge) with a <see cref="DoorSwing"/>, so both
    /// leaves swing away from the player (toward +Z). The leaves ship slightly ajar, so they are closed first, because
    /// DoorSwing treats the rotation it starts with as "closed". The FBX has no colliders: box colliders are added for the
    /// frame posts, the lintel and each leaf.
    /// </summary>
    internal static class CastleDoorBuilder
    {
        const string k_LeftLeafSuffix = "_left";
        const string k_RightLeafSuffix = "_right";
        const string k_FrameSuffix = "_frame";

        // Verified via preview render: at 0° the ring handles face +Z, so 180° turns the ring-handle front toward -Z (the approaching player).
        const float k_ModelYaw = 180f;
        const float k_OpenAngle = 100f;
        const float k_MinColliderSize = 0.01f;
        const float k_HalfTurn = 180f;
        const float k_QuarterTurn = 90f;
        const float k_MaxHorizontalAxisY = 0.5f; // a local axis counts as horizontal when |up component| is below this

        /// <summary>Builds the castle door under <paramref name="root"/> from <paramref name="model"/> (the FBX asset).</summary>
        public static DoorVisual Build(Transform root, GameObject model)
        {
            var visual = EditorAssetUtility.CreateEmpty("Visual", root, Vector3.zero);
            visual.localRotation = Quaternion.Euler(0f, k_ModelYaw, 0f);

            var instance = InstantiateUnpacked(model, visual);
            ApplyGeneratedMaterial(instance);

            var leaves = FindNodes(instance, k_LeftLeafSuffix).Concat(FindNodes(instance, k_RightLeafSuffix)).ToList();
            if (leaves.Count == 0)
                Debug.LogWarning($"[LightSouls] '{model.name}' has no '*{k_LeftLeafSuffix}' / '*{k_RightLeafSuffix}' nodes – the door will not swing.");

            var hinges = new List<Transform>();
            foreach (var leaf in leaves)
            {
                CloseLeaf(root, leaf);
                hinges.Add(CreateHinge(root, visual, leaf));
                leaf.gameObject.AddComponent<BoxCollider>(); // sized to the leaf mesh; swings with the hinge
            }

            var leafRenderers = leaves.SelectMany(leaf => leaf.GetComponentsInChildren<Renderer>(true)).ToList();
            RendererBoundsUtility.TryGetBounds(root, visual, out var whole);
            var opening = RendererBoundsUtility.TryGetBounds(root, leafRenderers, out var leafBounds) ? leafBounds : whole;

            // Centre the doorway on the root (X/Z) and stand the model on the floor (y = 0).
            var offset = new Vector3(opening.center.x, whole.min.y, opening.center.z);
            visual.localPosition -= offset;
            opening.center -= offset;
            whole.center -= offset;

            var frameRenderers = FindNodes(instance, k_FrameSuffix).SelectMany(node => node.GetComponentsInChildren<Renderer>(true));
            var frame = RendererBoundsUtility.TryGetBounds(root, frameRenderers, out var frameBounds) ? frameBounds : whole;
            AddFrameColliders(root, frame, opening);

            var swings = hinges.Select(hinge => AddSwing(root, hinge)).ToArray();
            return new DoorVisual(opening, swings);
        }

        static GameObject InstantiateUnpacked(GameObject model, Transform parent)
        {
            // Unpacked so the leaves can be moved under hinges (children of a prefab instance cannot be re-parented).
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.transform.SetParent(parent, false);
            return instance;
        }

        /// <summary>Uses the material made by "LightSouls/Art/Create URP Materials From PBR Folder" when it exists.</summary>
        static void ApplyGeneratedMaterial(GameObject instance)
        {
            var material = ThirdPartyArt.LoadMaterial(ThirdPartyArt.CastleDoorMaterialPath);
            if (material == null)
            {
                Debug.LogWarning($"[LightSouls] '{ThirdPartyArt.CastleDoorMaterialPath}' not found – the door uses the FBX's imported " +
                                 "material (no roughness/metal maps). Run 'LightSouls/Art/Create URP Materials From PBR Folder' on its folder first.");
                return;
            }

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
        }

        static IEnumerable<Transform> FindNodes(GameObject instance, string suffix) =>
            instance.GetComponentsInChildren<Transform>(true)
                .Where(node => node.name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Rotates the leaf about the vertical axis through its pivot until its width lies along the root's X axis
        /// (the door plane). The width axis is the leaf mesh's longest horizontal local axis.
        /// </summary>
        static void CloseLeaf(Transform root, Transform leaf)
        {
            var mesh = leaf.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            if (mesh == null)
                return;

            var widthAxis = Vector3.zero;
            var widestExtent = 0f;
            for (var axis = 0; axis < 3; axis++)
            {
                var direction = root.InverseTransformDirection(leaf.TransformDirection(UnitAxis(axis)));
                if (Mathf.Abs(direction.y) > k_MaxHorizontalAxisY || mesh.bounds.size[axis] <= widestExtent)
                    continue;

                widestExtent = mesh.bounds.size[axis];
                widthAxis = direction;
            }

            if (widestExtent <= 0f)
                return;

            widthAxis.y = 0f;
            var yaw = Vector3.SignedAngle(Vector3.right, widthAxis, Vector3.up);
            if (yaw > k_QuarterTurn)
                yaw -= k_HalfTurn; // the width axis may point either way along the door plane
            else if (yaw < -k_QuarterTurn)
                yaw += k_HalfTurn;

            leaf.rotation = Quaternion.AngleAxis(-yaw, root.up) * leaf.rotation;
        }

        static Vector3 UnitAxis(int axis)
        {
            var unit = Vector3.zero;
            unit[axis] = 1f;
            return unit;
        }

        /// <summary>An upright hinge (same axes as the root) at the leaf's pivot, with the leaf re-parented under it.</summary>
        static Transform CreateHinge(Transform root, Transform visual, Transform leaf)
        {
            var hinge = new GameObject($"Hinge_{leaf.name}").transform;
            hinge.SetParent(visual, false);
            hinge.SetPositionAndRotation(leaf.position, root.rotation);
            leaf.SetParent(hinge, true);
            return hinge;
        }

        /// <summary>
        /// DoorSwing rotates about the hinge's local Y. A negative angle swings a leaf hinged on the left (-X) toward +Z,
        /// so a leaf hinged on the right needs the positive angle.
        /// </summary>
        static DoorSwing AddSwing(Transform root, Transform hinge)
        {
            var hingedOnLeft = root.InverseTransformPoint(hinge.position).x < 0f;
            var swing = hinge.gameObject.AddComponent<DoorSwing>();

            var serialized = new SerializedObject(swing);
            serialized.FindProperty("m_OpenAngle").floatValue = hingedOnLeft ? -k_OpenAngle : k_OpenAngle;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return swing;
        }

        /// <summary>Solid posts left and right of the opening and a lintel above it, matching the frame's depth.</summary>
        static void AddFrameColliders(Transform root, Bounds frame, Bounds opening)
        {
            var colliders = EditorAssetUtility.CreateEmpty("FrameColliders", root, Vector3.zero);
            AddBox(colliders, "PostLeft", new Vector3(frame.min.x, frame.min.y, frame.min.z),
                new Vector3(opening.min.x, frame.max.y, frame.max.z));
            AddBox(colliders, "PostRight", new Vector3(opening.max.x, frame.min.y, frame.min.z),
                new Vector3(frame.max.x, frame.max.y, frame.max.z));
            AddBox(colliders, "Lintel", new Vector3(opening.min.x, opening.max.y, frame.min.z),
                new Vector3(opening.max.x, frame.max.y, frame.max.z));
        }

        static void AddBox(Transform parent, string name, Vector3 min, Vector3 max)
        {
            var size = max - min;
            if (size.x < k_MinColliderSize || size.y < k_MinColliderSize || size.z < k_MinColliderSize)
                return;

            var box = new GameObject(name).AddComponent<BoxCollider>();
            box.transform.SetParent(parent, false);
            box.center = (min + max) * 0.5f;
            box.size = size;
        }
    }
}
