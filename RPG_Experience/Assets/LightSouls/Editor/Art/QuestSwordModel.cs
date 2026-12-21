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

                // The steel starts above the guard (about 0.165 m up); fit the hit box from there to the tip.
                float bladeStart = b.min.y + 0.236f;
                float bladeEnd = b.max.y;
                if (blade != null)
                {
                    blade.localPosition = new Vector3(0f, (bladeStart + bladeEnd) * 0.5f, 0f);
                    blade.localRotation = Quaternion.identity;
                    blade.localScale = new Vector3(Mathf.Max(0.05f, b.size.x + 0.01f), bladeEnd - bladeStart, 0.03f);
                }
                if (tip != null)
                    tip.localPosition = new Vector3(0f, bladeEnd - 0.01f, 0f);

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

        /// <summary>Bounds of the model's meshes in <paramref name="space"/>.</summary>
        static Bounds LocalBounds(Transform space, GameObject model)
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
