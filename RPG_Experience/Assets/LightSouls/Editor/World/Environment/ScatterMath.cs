using System;
using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Graphics overhaul – Pure, deterministic placement maths for the environment builders (no scene access, unit-tested):
    /// scattering points in a ring-shaped band with a minimum spacing, evenly spaced ring positions and a tileable value
    /// noise used as a ground blend mask. The same seed always gives the same layout, so rebuilding a scene is stable.
    /// </summary>
    public static class ScatterMath
    {
        /// <summary>Tries per requested point before a crowded band gives up (keeps the cost bounded).</summary>
        const int k_AttemptsPerPoint = 30;

        /// <summary>
        /// Up to <paramref name="count"/> XZ points between <paramref name="innerRadius"/> and <paramref name="outerRadius"/>
        /// around <paramref name="center"/>, at least <paramref name="minSpacing"/> apart from each other and from
        /// <paramref name="blocked"/> points (pass null for none). Area-uniform in the band. May return fewer points when
        /// the band is too crowded.
        /// </summary>
        public static List<Vector2> ScatterInAnnulus(int seed, Vector2 center, float innerRadius, float outerRadius,
            int count, float minSpacing, IReadOnlyList<Vector2> blocked = null)
        {
            if (innerRadius < 0f || outerRadius <= innerRadius)
                throw new ArgumentException("Need 0 <= innerRadius < outerRadius.");

            var random = new System.Random(seed);
            var points = new List<Vector2>(count);
            var minSqr = minSpacing * minSpacing;
            var innerSqr = innerRadius * innerRadius;
            var outerSqr = outerRadius * outerRadius;

            for (var attempt = 0; attempt < count * k_AttemptsPerPoint && points.Count < count; attempt++)
            {
                // Sampling r² uniformly keeps the density even across the band (no clumping at the inner edge).
                var radius = Mathf.Sqrt(Mathf.Lerp(innerSqr, outerSqr, (float)random.NextDouble()));
                var angle = (float)(random.NextDouble() * Math.PI * 2.0);
                var candidate = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                if (IsFree(candidate, points, minSqr) && IsFree(candidate, blocked, minSqr))
                    points.Add(candidate);
            }

            return points;
        }

        /// <summary>
        /// <paramref name="count"/> XZ points evenly spaced on a circle, starting at <paramref name="startAngleDegrees"/>
        /// (0° = +X, counter-clockwise seen from above), each pushed in or out by up to <paramref name="radialJitter"/>.
        /// </summary>
        public static List<Vector2> Ring(int seed, Vector2 center, float radius, int count, float startAngleDegrees,
            float radialJitter)
        {
            var random = new System.Random(seed);
            var points = new List<Vector2>(count);
            var step = Mathf.PI * 2f / Mathf.Max(1, count);
            var start = startAngleDegrees * Mathf.Deg2Rad;

            for (var i = 0; i < count; i++)
            {
                var angle = start + i * step;
                var r = radius + ((float)random.NextDouble() * 2f - 1f) * radialJitter;
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }

            return points;
        }

        /// <summary>
        /// <paramref name="count"/> XZ points spread evenly along the outline of an axis-aligned square of half size
        /// <paramref name="halfSize"/> around <paramref name="center"/>, each pushed outwards by 0..<paramref name="outwardJitter"/>
        /// (never inwards, so the square itself stays free).
        /// </summary>
        public static List<Vector2> SquarePerimeter(int seed, Vector2 center, float halfSize, int count, float outwardJitter)
        {
            var random = new System.Random(seed);
            var points = new List<Vector2>(count);
            var perimeter = halfSize * 8f;
            var step = perimeter / Mathf.Max(1, count);

            for (var i = 0; i < count; i++)
            {
                // Walk the outline: side 0 = -Z edge (left to right), then +X, +Z, -X, counter-clockwise from above.
                var distance = (i + 0.5f) * step;
                var side = Mathf.Min(3, Mathf.FloorToInt(distance / (halfSize * 2f)));
                var along = distance - side * halfSize * 2f - halfSize;
                var push = halfSize + (float)random.NextDouble() * outwardJitter;

                var local = side switch
                {
                    0 => new Vector2(along, -push),
                    1 => new Vector2(push, along),
                    2 => new Vector2(-along, push),
                    _ => new Vector2(-push, -along)
                };
                points.Add(center + local);
            }

            return points;
        }

        /// <summary>Removes the points that lie inside the square of half size <paramref name="halfSize"/> around <paramref name="center"/>.</summary>
        public static List<Vector2> OutsideSquare(IEnumerable<Vector2> points, Vector2 center, float halfSize)
        {
            var kept = new List<Vector2>();
            foreach (var point in points)
                if (Mathf.Abs(point.x - center.x) >= halfSize || Mathf.Abs(point.y - center.y) >= halfSize)
                    kept.Add(point);

            return kept;
        }

        /// <summary>Yaw in degrees (Unity, clockwise from +Z seen from above) that makes +Z face from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static float YawTowards(Vector2 from, Vector2 to)
        {
            var direction = to - from;
            return Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        }

        /// <summary>Deterministic value in [min, max) for the <paramref name="index"/>-th object of a layout.</summary>
        public static float Range(int seed, int index, float min, float max)
        {
            var random = new System.Random(unchecked(seed * 7919 + index));
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        /// <summary>
        /// Square, seamlessly tileable value noise (bilinear cells with smoothstep, <paramref name="octaves"/> octaves).
        /// Returns values in [0, 1], row-major, <paramref name="size"/> × <paramref name="size"/>.
        /// <paramref name="cells"/> must divide evenly into every octave (each octave doubles it).
        /// </summary>
        public static float[] TileableNoise(int seed, int size, int cells, int octaves)
        {
            var result = new float[size * size];
            var amplitude = 1f;
            var total = 0f;

            for (var octave = 0; octave < octaves; octave++)
            {
                var octaveCells = cells << octave;
                var lattice = Lattice(seed + octave * 101, octaveCells);

                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                    result[y * size + x] += amplitude * SampleLattice(lattice, octaveCells,
                        (float)x / size * octaveCells, (float)y / size * octaveCells);

                total += amplitude;
                amplitude *= 0.5f;
            }

            for (var i = 0; i < result.Length; i++)
                result[i] /= total;

            return result;
        }

        static bool IsFree(Vector2 candidate, IReadOnlyList<Vector2> others, float minSqr)
        {
            if (others == null)
                return true;

            for (var i = 0; i < others.Count; i++)
                if ((others[i] - candidate).sqrMagnitude < minSqr)
                    return false;

            return true;
        }

        static float[] Lattice(int seed, int cells)
        {
            var random = new System.Random(seed);
            var lattice = new float[cells * cells];
            for (var i = 0; i < lattice.Length; i++)
                lattice[i] = (float)random.NextDouble();
            return lattice;
        }

        // Lattice indices wrap, so the right/bottom edge blends back into the left/top one: the texture tiles.
        static float SampleLattice(float[] lattice, int cells, float u, float v)
        {
            var x0 = Mathf.FloorToInt(u);
            var y0 = Mathf.FloorToInt(v);
            var tx = SmoothStep(u - x0);
            var ty = SmoothStep(v - y0);

            float At(int x, int y) => lattice[Wrap(y, cells) * cells + Wrap(x, cells)];

            var top = Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), tx);
            var bottom = Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), tx);
            return Mathf.Lerp(top, bottom, ty);
        }

        static int Wrap(int value, int modulus) => ((value % modulus) + modulus) % modulus;

        static float SmoothStep(float t) => t * t * (3f - 2f * t);
    }
}
