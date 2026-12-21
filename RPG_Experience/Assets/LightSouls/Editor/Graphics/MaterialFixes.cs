using System.Text;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>Material corrections shared by the story builders and <see cref="SceneLookDirector"/>.</summary>
    public static class MaterialFixes
    {
        public const string SunTempleUrpFolder = "Assets/LightSouls/Data/Materials/SunTempleURP";
        const float k_MinTintBrightness = 0.6f;
        const float k_TargetTintBrightness = 0.8f;

        /// <summary>
        /// SunTemple's built-in VertexBlend/Foliage materials keep a dark _Color (≈0.3) that their own shaders brightened
        /// again. Copied into URP Lit it multiplies the albedo down to ~0.1, which renders black in any shade (the forest
        /// stones). Lifts the tint to a believable brightness and keeps its hue.
        /// </summary>
        public static Color LiftDarkTint(Color tint)
        {
            var max = Mathf.Max(tint.r, Mathf.Max(tint.g, tint.b));
            if (max <= 0f || max >= k_MinTintBrightness)
                return tint;
            var lifted = tint * (k_TargetTintBrightness / max);
            lifted.a = tint.a;
            return lifted;
        }

        /// <summary>Applies <see cref="LiftDarkTint"/> to the existing SunTemple URP copies. Idempotent.</summary>
        public static string FixSunTempleTints()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { SunTempleUrpFolder }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || !mat.HasProperty("_BaseColor"))
                    continue;
                var before = mat.GetColor("_BaseColor");
                var after = LiftDarkTint(before);
                if (after == before)
                    continue;
                mat.SetColor("_BaseColor", after);
                EditorUtility.SetDirty(mat);
                sb.Append($"{mat.name} ");
            }
            return sb.Length > 0 ? $"lifted dark tints: {sb}" : string.Empty;
        }
    }
}
