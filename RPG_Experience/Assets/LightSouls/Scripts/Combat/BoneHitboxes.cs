using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Gives an animated enemy trigger capsules on its skeleton, so the blade hits what the player sees. The single
    /// body box stayed where the creature stood: when an attack, a lunge or a stagger moved the body out of it, a clean
    /// cut went through without damage. Each limb bone gets a capsule from the bone to its child, so the hit zones move
    /// with every animation. Fingers, toes, ears and twist bones are left out (too small, too many). Safe to call twice.
    /// </summary>
    public static class BoneHitboxes
    {
        public const string HitboxName = "Bone Hitbox";

        // Bone names (lower case) that are skipped: tiny or redundant parts of the rig.
        static readonly string[] k_Skip = { "finger", "toe", "ear", "twist", "jaw", "eye", "nub", "hand", "foot" };

        /// <summary>Ignore Raycast, like the wolves' body box: the hands' rays and other queries pass through.</summary>
        const int k_Layer = 2;

        /// <summary>Adds the capsules under every skinned mesh of <paramref name="root"/>.</summary>
        public static void Build(Transform root, int layer = k_Layer)
        {
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Build(skin, layer);
        }

        static void Build(SkinnedMeshRenderer skin, int layer)
        {
            var bones = skin.bones;
            if (bones == null || bones.Length == 0)
                return;
            var set = new HashSet<Transform>();
            foreach (var bone in bones)
                if (bone != null)
                    set.Add(bone);

            // Sizes follow the creature: its half size from the mesh bounds (world space).
            var half = skin.bounds.extents;
            var size = Mathf.Max(half.x, half.y, half.z);
            if (size <= 0.0001f)
                return;
            var minRadius = size * 0.08f;
            var maxRadius = size * 0.22f;

            foreach (var bone in set)
            {
                if (Skipped(bone.name) || bone.Find(HitboxName) != null)
                    continue;
                var child = FirstChildBone(bone, set);
                var scale = Mathf.Max(0.0001f, Mathf.Abs(bone.lossyScale.x));

                var go = new GameObject(HitboxName) { layer = layer };
                go.transform.SetParent(bone, false);
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.isTrigger = true;

                if (child == null)
                {
                    // End of a chain (the head, the tail tip): a ball around the bone.
                    capsule.radius = maxRadius * 0.8f / scale;
                    capsule.height = 0f;
                    capsule.center = Vector3.zero;
                    continue;
                }

                var local = bone.InverseTransformPoint(child.position);   // in the bone's own (scaled) units
                var length = local.magnitude * scale;
                var radius = Mathf.Clamp(length * 0.5f, minRadius, maxRadius);
                var axis = Mathf.Abs(local.x) >= Mathf.Abs(local.y) && Mathf.Abs(local.x) >= Mathf.Abs(local.z) ? 0
                    : Mathf.Abs(local.y) >= Mathf.Abs(local.z) ? 1 : 2;
                capsule.direction = axis;
                capsule.center = local * 0.5f;
                capsule.radius = radius / scale;
                capsule.height = Mathf.Abs(local[axis]) + 2f * radius / scale;
            }
        }

        static bool Skipped(string boneName)
        {
            var lower = boneName.ToLowerInvariant();
            foreach (var part in k_Skip)
                if (lower.Contains(part))
                    return true;
            return false;
        }

        static Transform FirstChildBone(Transform bone, HashSet<Transform> bones)
        {
            Transform best = null;
            var bestDistance = 0f;
            foreach (Transform child in bone)
            {
                if (!bones.Contains(child))
                    continue;
                // The longest link (the spine onward, not a clavicle sitting at the joint).
                var distance = (child.position - bone.position).sqrMagnitude;
                if (best == null || distance > bestDistance)
                {
                    best = child;
                    bestDistance = distance;
                }
            }
            return best;
        }
    }
}
