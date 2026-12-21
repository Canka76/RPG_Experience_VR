using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Puts the Poly Haven "Antique Estoc" into QuestSword.prefab. The root and all its components stay as they are;
    /// "Handle" and "Blade" lose their primitive meshes but keep their colliders (refitted to the new hilt and blade),
    /// "Blade Tip" moves to the new point, the model is added as the child "Visual" and a solid "Guard" box matches the
    /// cross-guard (the deepest part of the sword, so it rests on it when laid flat).
    /// Sword space (as the inventory and SwordDamage expect it): the hand's grip at the origin, the blade along +Y,
    /// the cross-guard along X.
    /// </summary>
    public static class SwordModelSwap
    {
        public const string PrefabPath = "Assets/LightSouls/Prefabs/Gear/QuestSword.prefab";

        const string k_HandleName = "Handle";
        const string k_BladeName = "Blade";
        const string k_TipName = "Blade Tip";
        const string k_VisualName = "Visual";
        const string k_GuardName = "Guard";

        // The estoc is 1.49 m (a two-hander); scaled to a one-handed length for VR.
        const float k_Length = 1.04f;
        // Measured on the model (fractions of its length from the pommel end): grip centre, guard bottom, guard top.
        const float k_GripCentreFraction = 0.140f;
        const float k_GuardBottomFraction = 0.214f;
        const float k_BladeStartFraction = 0.254f;
        // Cross-guard half extents as fractions of the length: across (X) and front to back (Z).
        const float k_GuardHalfWidthFraction = 0.1245f;
        const float k_GuardHalfDepthFraction = 0.0505f;
        // Point of balance up the blade from the guard (the blade's hit box is a trigger, so it adds no mass of its own).
        const float k_BalanceAboveGuard = 0.1f;

        const float k_GripRadius = 0.03f;      // generous: easy to grab, not a physics-accurate grip
        const float k_GripExtra = 0.02f;
        const float k_BladeHitWidth = 0.06f;   // a little wider than the steel, so fast swings still register
        const float k_BladeHitThickness = 0.03f;

        /// <summary>Builds the sword material and swaps the model in. False (and logged) when something is missing.</summary>
        public static bool Apply()
        {
            var model = ThirdPartyArt.LoadModel(WeaponArt.SwordModelPath);
            if (model == null)
            {
                Debug.LogError($"[Weapons] Sword model missing: {WeaponArt.SwordModelPath}");
                return false;
            }

            var material = WeaponArt.BuildSwordMaterial();
            return WeaponPrefabEditing.Edit(PrefabPath, root => Swap(root.transform, model, material));
        }

        static bool Swap(Transform root, GameObject model, Material material)
        {
            var handle = WeaponPrefabEditing.FindChild(root, k_HandleName);
            var blade = WeaponPrefabEditing.FindChild(root, k_BladeName);
            var tip = WeaponPrefabEditing.FindChild(root, k_TipName);
            if (handle == null || blade == null || tip == null)
                return false;

            WeaponPrefabEditing.RemovePlaceholderMesh(handle);
            WeaponPrefabEditing.RemovePlaceholderMesh(blade);

            var bottom = PlaceVisual(root, model, material);
            var guardBottom = bottom + k_GuardBottomFraction * k_Length;
            var bladeStart = bottom + k_BladeStartFraction * k_Length;
            var point = bottom + k_Length;

            // Grab collider around grip and pommel.
            WeaponPrefabEditing.SetLocalPose(handle, new Vector3(0f, (bottom + guardBottom) * 0.5f, 0f));
            var grip = handle.GetComponent<CapsuleCollider>();
            if (grip != null)
            {
                grip.center = Vector3.zero;
                grip.direction = 1; // Y
                grip.radius = k_GripRadius;
                grip.height = guardBottom - bottom + k_GripExtra;
            }

            // Damage trigger along the blade, from the guard to the point.
            WeaponPrefabEditing.SetLocalPose(blade, new Vector3(0f, (bladeStart + point) * 0.5f, 0f));
            var hit = blade.GetComponent<BoxCollider>();
            if (hit != null)
            {
                hit.center = Vector3.zero;
                hit.size = new Vector3(k_BladeHitWidth, point - bladeStart, k_BladeHitThickness);
            }

            // Solid guard: laid flat the sword rests on it instead of sinking its visual guard into the surface.
            var guard = WeaponPrefabEditing.RecreateChild(root, k_GuardName);
            WeaponPrefabEditing.SetLocalPose(guard, new Vector3(0f, (guardBottom + bladeStart) * 0.5f, 0f));
            var guardBox = guard.gameObject.AddComponent<BoxCollider>();
            guardBox.size = new Vector3(2f * k_GuardHalfWidthFraction * k_Length, bladeStart - guardBottom,
                2f * k_GuardHalfDepthFraction * k_Length);
            if (root.TryGetComponent<Rigidbody>(out var body))
            {
                body.automaticCenterOfMass = false;
                body.centerOfMass = new Vector3(0f, bladeStart + k_BalanceAboveGuard, 0f);
            }

            WeaponPrefabEditing.SetLocalPose(tip, new Vector3(0f, point, 0f));
            return true;
        }

        /// <summary>Adds the model under "Visual", scaled to <see cref="k_Length"/>, grip on the origin. Returns the pommel's y.</summary>
        static float PlaceVisual(Transform root, GameObject model, Material material)
        {
            var visual = WeaponPrefabEditing.RecreateChild(root, k_VisualName);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.gameObject.scene);
            instance.transform.SetParent(visual, false); // keeps the model's own import rotation/scale

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                    materials[i] = material != null ? material : materials[i];
                renderer.sharedMaterials = materials;
            }

            var raw = WeaponPrefabEditing.MeshBoundsIn(root, visual);
            visual.localScale = Vector3.one * (k_Length / raw.size.y);
            var scaled = WeaponPrefabEditing.MeshBoundsIn(root, visual);
            var bottom = -k_GripCentreFraction * k_Length;
            visual.localPosition = new Vector3(-scaled.center.x, bottom - scaled.min.y, -scaled.center.z);
            return bottom;
        }
    }
}
