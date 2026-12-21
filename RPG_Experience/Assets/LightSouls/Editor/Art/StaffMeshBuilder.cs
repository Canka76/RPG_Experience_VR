using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Shapes the wizard staff: a slightly crooked, knotted ash shaft (1.65 m) whose top splits into three curling
    /// branches that cage a quartz crystal, a leather-wrapped grip and iron fittings (butt ferrule, head band).
    /// Staff space matches the QuestStaff prefab: the hand's grip at the origin, the staff along +Z (the casting
    /// direction), the butt end behind the hand. No Unity asset access here, only geometry.
    /// </summary>
    public static class StaffMeshBuilder
    {
        /// <summary>Submesh (material slot) of the wood in the staff mesh.</summary>
        public const int WoodSubmesh = 0;
        /// <summary>Submesh of the leather grip wrap.</summary>
        public const int LeatherSubmesh = 1;
        /// <summary>Submesh of the iron ferrule and head band.</summary>
        public const int IronSubmesh = 2;
        const int k_SubmeshCount = 3;

        /// <summary>Butt end of the staff (z, metres from the grip).</summary>
        public const float BottomZ = -0.505f;
        /// <summary>Highest point: the tips of the three head branches.</summary>
        public const float TopZ = 1.17f;
        /// <summary>Centre of the crystal (the "Focus").</summary>
        public const float FocusZ = 1.045f;
        /// <summary>Where spells leave the staff ("Staff Tip"), just above the crown.</summary>
        public const float TipZ = 1.19f;
        /// <summary>Widest radius of the head (branch bulge plus branch thickness), for collider sizing.</summary>
        public const float HeadRadius = 0.052f;

        const float k_ShaftTopZ = 0.95f;
        const float k_ShaftStep = 0.012f;
        const int k_ShaftSegments = 16;
        const float k_WoodMetresPerV = 0.6f;

        const float k_WrapStartZ = -0.10f;
        const float k_WrapEndZ = 0.10f;
        const float k_WrapThickness = 0.0028f;
        const float k_WrapRidge = 0.0008f;
        const float k_WrapPitch = 0.021f;
        const float k_WrapMetresPerV = 0.12f;

        const float k_FerruleEndZ = -0.445f;
        const float k_BandStartZ = 0.845f;
        const float k_BandEndZ = 0.873f;
        const float k_MetalThickness = 0.0024f;
        const float k_MetalMetresPerV = 0.15f;

        const int k_BranchCount = 3;
        const float k_BranchStartZ = 0.87f;
        const int k_BranchRings = 30;
        const int k_BranchSegments = 8;

        const float k_CrystalBaseZ = 0.93f;
        const float k_CrystalShoulderLowZ = 0.957f;
        const float k_CrystalShoulderHighZ = 1.075f;
        const float k_CrystalApexZ = 1.15f;
        const float k_CrystalRadius = 0.022f;
        const int k_CrystalSides = 6;

        const float k_MinimumRadius = 0.0002f;

        // Profile of the bare shaft: (z, radius). Thin worn butt, thicker under the hand, a swelling knob at the head.
        static readonly Vector2[] s_ShaftProfile =
        {
            new Vector2(-0.505f, 0.0150f), new Vector2(-0.30f, 0.0172f), new Vector2(0.00f, 0.0180f),
            new Vector2(0.40f, 0.0168f), new Vector2(0.72f, 0.0180f), new Vector2(0.84f, 0.0205f),
            new Vector2(0.893f, 0.0285f), new Vector2(0.922f, 0.0245f), new Vector2(k_ShaftTopZ, 0.0120f)
        };

        // Knots: (z, angle in radians, height, length sigma). None under the leather wrap.
        static readonly Vector4[] s_Knots =
        {
            new Vector4(-0.26f, 0.7f, 0.0042f, 0.018f), new Vector4(0.27f, 3.4f, 0.0036f, 0.016f),
            new Vector4(0.46f, 1.9f, 0.0050f, 0.022f), new Vector4(0.66f, 5.1f, 0.0034f, 0.015f),
            new Vector4(0.78f, 2.6f, 0.0030f, 0.014f)
        };

        /// <summary>The staff's (slightly crooked) centre line at height <paramref name="z"/>; exactly on axis at the grip.</summary>
        public static Vector3 AxisPoint(float z) => Wobble(z) - Wobble(0f) + new Vector3(0f, 0f, z);

        /// <summary>Wood, leather wrap and iron fittings in one mesh (submeshes: wood, leather, iron).</summary>
        public static void BuildStaff(Mesh mesh)
        {
            var builder = new TubeMeshBuilder(k_SubmeshCount);
            AddShaft(builder);
            AddBranches(builder);
            AddGripWrap(builder);
            AddMetalBand(builder, BottomZ - 0.0005f, k_FerruleEndZ, roundedStart: true);
            AddMetalBand(builder, k_BandStartZ, k_BandEndZ, roundedStart: false);
            builder.WriteTo(mesh);
            mesh.name = "WizardStaff_Shaft";
        }

        /// <summary>The quartz crystal, centred on its own origin (placed at <see cref="FocusZ"/> on the axis).</summary>
        public static void BuildCrystal(Mesh mesh)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var focus = new Vector3(0f, 0f, FocusZ);
            var baseApex = new Vector3(0.0015f, -0.001f, k_CrystalBaseZ) - focus;
            var apex = new Vector3(-0.002f, 0.0015f, k_CrystalApexZ) - focus;
            var low = new Vector3[k_CrystalSides];
            var high = new Vector3[k_CrystalSides];
            for (var i = 0; i < k_CrystalSides; i++)
            {
                // Natural quartz: uneven face widths, a slightly tilted termination.
                var angle = Mathf.PI * 2f * i / k_CrystalSides + 0.12f * Mathf.Sin(i * 2.3f);
                var radius = k_CrystalRadius * (1f + 0.09f * Mathf.Sin(i * 1.7f + 0.5f));
                var ring = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                low[i] = ring + new Vector3(0f, 0f, k_CrystalShoulderLowZ + 0.003f * Mathf.Sin(i * 2.1f)) - focus;
                high[i] = ring * 0.97f + new Vector3(0f, 0f, k_CrystalShoulderHighZ + 0.006f * Mathf.Sin(i * 1.3f + 1f)) - focus;
            }

            for (var i = 0; i < k_CrystalSides; i++)
            {
                var next = (i + 1) % k_CrystalSides;
                AddFacet(vertices, triangles, baseApex, low[next], low[i]);
                AddFacet(vertices, triangles, low[i], low[next], high[next]);
                AddFacet(vertices, triangles, low[i], high[next], high[i]);
                AddFacet(vertices, triangles, high[i], high[next], apex);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var uvs = new List<Vector2>(vertices.Count);
            foreach (var v in vertices)
                uvs.Add(new Vector2(Mathf.Atan2(v.y, v.x) / (Mathf.PI * 2f) + 0.5f, v.z * 4f));
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals(); // unshared vertices: flat, faceted shading
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.name = "WizardStaff_Crystal";
        }

        // ------------------------------------------------------------------ parts
        static void AddShaft(TubeMeshBuilder builder)
        {
            var length = k_ShaftTopZ - BottomZ;
            var rings = Mathf.CeilToInt(length / k_ShaftStep);
            builder.AddTube(WoodSubmesh, t => AxisPoint(ZAt(t)), (t, angle) =>
            {
                var z = ZAt(t);
                return Mathf.Max(k_MinimumRadius, ShaftRadius(z) + Knots(z, angle) + Grain(z, angle));
            }, rings, k_ShaftSegments, k_WoodMetresPerV, 1f);

            float ZAt(float t) => Mathf.Lerp(BottomZ, k_ShaftTopZ, t);
        }

        /// <summary>Three branches grow out of the head knob, bulge outwards around the crystal and curl back in.</summary>
        static void AddBranches(TubeMeshBuilder builder)
        {
            for (var b = 0; b < k_BranchCount; b++)
            {
                var startAngle = Mathf.PI * 2f * b / k_BranchCount + 0.26f;
                var lean = 1f + 0.08f * Mathf.Sin(b * 2.4f);     // no two branches alike
                var height = TopZ - 0.012f * b;
                builder.AddTube(WoodSubmesh, s =>
                {
                    var z = Mathf.Lerp(k_BranchStartZ, height, s);
                    var reach = 0.012f + 0.032f * Mathf.Sin(Mathf.PI * s) * lean - 0.004f * s;
                    var angle = startAngle + 0.55f * s;               // a slight spiral, like twisted wood
                    return AxisPoint(z) + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * reach;
                }, (s, angle) =>
                {
                    var thickness = Mathf.Lerp(0.011f, 0.005f, s) * (1f + 0.08f * Mathf.Sin(angle * 2f + s * 9f));
                    var pointed = Mathf.SmoothStep(0f, 1f, (1f - s) / 0.14f); // the last 14 % tapers to a point
                    return Mathf.Max(k_MinimumRadius, thickness * pointed);
                }, k_BranchRings, k_BranchSegments, k_WoodMetresPerV * 0.5f, 1f);
            }
        }

        /// <summary>A spiral leather strap over the grip, blending into the wood at both ends.</summary>
        static void AddGripWrap(TubeMeshBuilder builder)
        {
            const int rings = 64;
            const int segments = 20;
            builder.AddTube(LeatherSubmesh, t => AxisPoint(Mathf.Lerp(k_WrapStartZ, k_WrapEndZ, t)), (t, angle) =>
            {
                var z = Mathf.Lerp(k_WrapStartZ, k_WrapEndZ, t);
                var strap = Mathf.Repeat(angle / (Mathf.PI * 2f) + z / k_WrapPitch, 1f);
                var ridge = Mathf.SmoothStep(0f, 1f, strap / 0.18f) * Mathf.SmoothStep(0f, 1f, (1f - strap) / 0.18f);
                var ends = EndBlend(t, 0.03f);
                return ShaftRadius(z) - 0.0004f + (k_WrapThickness + k_WrapRidge * ridge) * ends;
            }, rings, segments, k_WrapMetresPerV, 1f);
        }

        /// <summary>An iron band (or, with a rounded start, the butt ferrule that closes the staff's end).</summary>
        static void AddMetalBand(TubeMeshBuilder builder, float startZ, float endZ, bool roundedStart)
        {
            const int rings = 12;
            builder.AddTube(IronSubmesh, t => AxisPoint(Mathf.Lerp(startZ, endZ, t)), (t, angle) =>
            {
                var z = Mathf.Lerp(startZ, endZ, t);
                var outer = ShaftRadius(Mathf.Max(z, BottomZ)) + k_MetalThickness;
                if (roundedStart && t < 0.25f)
                    return Mathf.Max(k_MinimumRadius, outer * Mathf.Sqrt(Mathf.Clamp01(t / 0.25f)));
                return outer - 0.0006f + 0.0006f * EndBlend(t, roundedStart ? 0.15f : 0.12f);
            }, rings, k_ShaftSegments, k_MetalMetresPerV, 1f);
        }

        // ------------------------------------------------------------------ shape functions
        static Vector3 Wobble(float z) => new Vector3(
            0.0035f * Mathf.Sin(2.3f * z + 0.4f) + 0.0020f * Mathf.Sin(6.1f * z + 1.3f),
            0.0030f * Mathf.Sin(1.9f * z + 2.1f) + 0.0018f * Mathf.Sin(5.2f * z + 0.2f),
            0f);

        static float ShaftRadius(float z)
        {
            if (z <= s_ShaftProfile[0].x)
                return s_ShaftProfile[0].y;
            for (var i = 1; i < s_ShaftProfile.Length; i++)
            {
                var a = s_ShaftProfile[i - 1];
                var b = s_ShaftProfile[i];
                if (z > b.x)
                    continue;
                var t = Mathf.SmoothStep(0f, 1f, (z - a.x) / (b.x - a.x));
                // The very top closes like a rounded knob rather than a cone.
                return i == s_ShaftProfile.Length - 1
                    ? Mathf.Lerp(a.y, k_MinimumRadius, 1f - Mathf.Sqrt(1f - t * t))
                    : Mathf.Lerp(a.y, b.y, t);
            }

            return k_MinimumRadius;
        }

        static float Knots(float z, float angle)
        {
            var sum = 0f;
            foreach (var knot in s_Knots)
            {
                var dz = (z - knot.x) / knot.w;
                var da = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, knot.y * Mathf.Rad2Deg) * Mathf.Deg2Rad / 0.55f;
                sum += knot.z * Mathf.Exp(-(dz * dz) - (da * da));
            }

            return sum;
        }

        /// <summary>Gentle irregularity, so the shaft reads as hand-cut wood, not a lathe-turned rod.</summary>
        static float Grain(float z, float angle) =>
            0.0007f * Mathf.Sin(3f * angle + 9f * z) + 0.0005f * Mathf.Sin(5f * angle - 13f * z + 1f) +
            0.0004f * Mathf.Sin(2f * angle + 31f * z + 2f);

        /// <summary>0 at both ends of t = 0..1, rising to 1 over <paramref name="width"/>.</summary>
        static float EndBlend(float t, float width) =>
            Mathf.SmoothStep(0f, 1f, t / width) * Mathf.SmoothStep(0f, 1f, (1f - t) / width);

        static void AddFacet(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            // Convex crystal: make every facet face away from the axis.
            var normal = Vector3.Cross(b - a, c - a);
            var centre = (a + b + c) / 3f;
            var outward = new Vector3(centre.x, centre.y, 0f);
            if (outward.sqrMagnitude < 1e-10f)
                outward = new Vector3(0f, 0f, centre.z);
            if (Vector3.Dot(normal, outward) < 0f)
                (b, c) = (c, b);

            var first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            triangles.Add(first);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
        }
    }
}
