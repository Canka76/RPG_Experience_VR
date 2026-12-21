using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Menu "LightSouls/Art/Use Saber Model For Quest Sword": puts Poly Haven's wooden handle saber on the quest sword.
    /// The prefab keeps its Handle and Blade objects for their colliders and the SwordDamage links; only their placeholder
    /// meshes are hidden. The blade's hit box and tip are fitted to the model. The saber's URP material is built from its
    /// textures first (same builder as "Create URP Materials From PBR Folder"). Safe to run again.
    /// </summary>
    /// <remarks>
    /// Physics fit: the grip capsule ("Handle", the only grab collider) runs from the pommel to the guard, and a solid
    /// "Guard" box covers the cross-guard. Both reach <see cref="k_RestHalfDepth"/> to either flat side, so the sword
    /// lies flat on a table on its grip and guard instead of sinking its hilt. The balance point sits at the guard.
    /// The blade's hit box (a trigger) covers the curved steel from the guard to the point, and "Blade Tip" is the point.
    /// </remarks>
    public static class QuestSwordModel
    {
        const string k_Menu = "LightSouls/Art/Use Saber Model For Quest Sword";
        const string k_Folder = "Assets/ThirdParty/PolyHaven/WoodenHandleSaber";
        const string k_SetName = "wooden_handle_saber";
        const string k_ModelPath = k_Folder + "/wooden_handle_saber_2k.fbx";
        const string k_PrefabPath = "Assets/LightSouls/Prefabs/Gear/QuestSword.prefab";
        const string k_ModelName = "Saber_Model";

        // The exported model: grip centre at the origin, 0.935 m from pommel to tip.
        const float k_ExpectedLength = 0.935f;

        // Measured on the model, up from the pommel: the cross-guard spans 0.170 … 0.221 m, the steel starts at its top.
        const float k_GuardBottomAbovePommel = 0.170f;
        const float k_GuardTopAbovePommel = 0.221f;
        // Grip and guard colliders reach this far to either flat side (the hilt is 0.026 m thick, the guard 0.018 m).
        const float k_RestHalfDepth = 0.02f;
        const float k_GripRadius = k_RestHalfDepth;
        const float k_GripExtra = 0.02f;           // the capsule's rounded ends overlap pommel and guard a little
        const float k_BladeHitMargin = 0.02f;      // wider than the steel, so fast swings still register
        const float k_BladeHitThickness = 0.03f;
        const string k_GuardName = "Guard";

        [MenuItem(k_Menu)]
        public static void Apply()
        {
            var material = BuildMaterial();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(k_ModelPath);
            if (model == null)
            {
                Debug.LogError($"[Art] Saber model missing: {k_ModelPath}");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(k_PrefabPath);
            try
            {
                var old = root.transform.Find(k_ModelName);
                if (old != null)
                    Object.DestroyImmediate(old.gameObject);

                var handle = root.transform.Find("Handle");
                var blade = root.transform.Find("Blade");
                var tip = root.transform.Find("Blade Tip");
                foreach (var placeholder in new[] { handle, blade })
                    if (placeholder != null && placeholder.TryGetComponent<MeshRenderer>(out var r))
                        r.enabled = false;

                var saber = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                saber.name = k_ModelName;
                foreach (var c in saber.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
                var t = saber.transform;
                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
                t.localScale = Vector3.one;

                var b = LocalBounds(root.transform, saber);
                // The blade must run along the prefab's +Y (like the placeholder) with its flat side facing Z.
                if (b.size.x > b.size.y && b.size.x > b.size.z)
                    t.localRotation = Quaternion.Euler(0f, 0f, b.center.x > 0f ? 90f : -90f) * t.localRotation;
                else if (b.size.z > b.size.y)
                    t.localRotation = Quaternion.Euler(b.center.z > 0f ? -90f : 90f, 0f, 0f) * t.localRotation;
                b = LocalBounds(root.transform, saber);
                if (b.center.y < 0f)
                {
                    t.localRotation = Quaternion.Euler(180f, 0f, 0f) * t.localRotation;
                    b = LocalBounds(root.transform, saber);
                }
                if (b.size.z > b.size.x)
                {
                    t.localRotation = Quaternion.Euler(0f, 90f, 0f) * t.localRotation;
                    b = LocalBounds(root.transform, saber);
                }

                // Unit differences between Blender and Unity: bring it to its real length.
                if (Mathf.Abs(b.size.y - k_ExpectedLength) > k_ExpectedLength * 0.1f && b.size.y > 0.0001f)
                {
                    t.localScale *= k_ExpectedLength / b.size.y;
                    t.localPosition *= k_ExpectedLength / b.size.y;
                    b = LocalBounds(root.transform, saber);
                }

                foreach (var r in saber.GetComponentsInChildren<Renderer>(true))
                {
                    if (material != null)
                        r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }

                float pommel = b.min.y;
                float guardBottom = pommel + k_GuardBottomAbovePommel;
                float bladeStart = pommel + k_GuardTopAbovePommel;
                float bladeEnd = b.max.y;

                // The curved steel from the guard to the point; the box (a trigger) covers its sideways sweep.
                var steel = LocalBounds(root.transform, saber, bladeStart, float.MaxValue);
                if (blade != null)
                {
                    blade.localPosition = new Vector3(steel.center.x, (bladeStart + bladeEnd) * 0.5f, 0f);
                    blade.localRotation = Quaternion.identity;
                    blade.localScale = new Vector3(steel.size.x + k_BladeHitMargin, bladeEnd - bladeStart, k_BladeHitThickness);
                }
                if (tip != null)
                    tip.localPosition = new Vector3(PointX(root.transform, saber, bladeEnd), bladeEnd, 0f);

                FitGrip(handle, pommel, guardBottom);
                var guard = LocalBounds(root.transform, saber, guardBottom, bladeStart);
                FitGuard(root.transform, guard, guardBottom, bladeStart);
                if (root.TryGetComponent<Rigidbody>(out var body))
                {
                    body.automaticCenterOfMass = false;
                    body.centerOfMass = new Vector3(0f, (guardBottom + bladeStart) * 0.5f, 0f);
                }

                PrefabUtility.SaveAsPrefabAsset(root, k_PrefabPath);
                Debug.Log($"[Art] Quest sword now uses the saber ({b.size.y:0.00} m long, blade hit box {bladeEnd - bladeStart:0.00} m). " +
                          "Scenes with the sword pick it up from the prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Material BuildMaterial()
        {
            var set = new PbrTextureSet(k_SetName, k_Folder);
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { k_Folder + "/textures" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (PbrTextureName.TryParse(Path.GetFileNameWithoutExtension(path), out var name, out var slot) && name == k_SetName)
                    set.Add(slot, path);
            }

            if (!PbrMaterialBuilder.Build(set))
                Debug.LogWarning("[Art] Saber material could not be built; the model keeps its imported material.");
            return AssetDatabase.LoadAssetAtPath<Material>(PbrMaterialPaths.MaterialPath(k_Folder, k_SetName, transparent: false));
        }

        /// <summary>Grab and rest collider around grip and pommel (the placeholder's scale is reset, the capsule sized directly).</summary>
        static void FitGrip(Transform handle, float pommel, float guardBottom)
        {
            if (handle == null || !handle.TryGetComponent<CapsuleCollider>(out var grip))
                return;
            handle.localPosition = new Vector3(0f, (pommel + guardBottom) * 0.5f, 0f);
            handle.localRotation = Quaternion.identity;
            handle.localScale = Vector3.one;
            grip.center = Vector3.zero;
            grip.direction = 1;   // Y
            grip.radius = k_GripRadius;
            grip.height = guardBottom - pommel + k_GripExtra;
        }

        /// <summary>A solid box over the cross-guard, as deep as the grip, so the sword rests on it when laid flat.</summary>
        static void FitGuard(Transform root, Bounds guard, float bottom, float top)
        {
            var old = root.Find(k_GuardName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(k_GuardName);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(guard.center.x, (bottom + top) * 0.5f, 0f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(guard.size.x, top - bottom, 2f * k_RestHalfDepth);
        }

        /// <summary>Sideways position (X) of the model's highest vertex: the saber's point is off its centre line.</summary>
        static float PointX(Transform space, GameObject model, float top)
        {
            var point = LocalBounds(space, model, top - 0.005f, float.MaxValue);
            return point.center.x;
        }

        /// <summary>Bounds of the model's meshes in <paramref name="space"/>.</summary>
        static Bounds LocalBounds(Transform space, GameObject model) => LocalBounds(space, model, float.MinValue, float.MaxValue);

        /// <summary>Bounds of the model's vertices in <paramref name="space"/> whose Y lies in [<paramref name="minY"/>, <paramref name="maxY"/>].</summary>
        static Bounds LocalBounds(Transform space, GameObject model, float minY, float maxY)
        {
            var found = false;
            var bounds = new Bounds();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                    continue;
                var toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (var v in filter.sharedMesh.vertices)
                {
                    var p = toSpace.MultiplyPoint3x4(v);
                    if (p.y < minY || p.y > maxY)
                        continue;
                    if (!found)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        found = true;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }
            return bounds;
        }
    }
}
