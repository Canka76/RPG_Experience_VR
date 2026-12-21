using LightSouls.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>Graphics overhaul – Deterministic environment scatter, ring layout and tileable noise.</summary>
    public class ScatterMathTests
    {
        [Test]
        public void ScatterInAnnulus_SameSeed_GivesSameLayout()
        {
            var a = ScatterMath.ScatterInAnnulus(42, Vector2.zero, 10f, 20f, 25, 2f);
            var b = ScatterMath.ScatterInAnnulus(42, Vector2.zero, 10f, 20f, 25, 2f);

            CollectionAssert.AreEqual(a, b);
        }

        [Test]
        public void ScatterInAnnulus_PointsStayInBandAndApart()
        {
            var center = new Vector2(3f, -2f);
            var points = ScatterMath.ScatterInAnnulus(7, center, 10f, 20f, 40, 2.5f);

            Assert.Greater(points.Count, 20);
            for (var i = 0; i < points.Count; i++)
            {
                var distance = Vector2.Distance(points[i], center);
                Assert.That(distance, Is.InRange(10f - 1e-3f, 20f + 1e-3f));

                for (var j = i + 1; j < points.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(points[i], points[j]), 2.5f - 1e-4f);
            }
        }

        [Test]
        public void ScatterInAnnulus_KeepsAwayFromBlockedPoints()
        {
            var blocked = new[] { new Vector2(15f, 0f), new Vector2(-15f, 0f) };
            var points = ScatterMath.ScatterInAnnulus(3, Vector2.zero, 10f, 20f, 30, 3f, blocked);

            foreach (var point in points)
            foreach (var block in blocked)
                Assert.GreaterOrEqual(Vector2.Distance(point, block), 3f - 1e-4f);
        }

        [Test]
        public void ScatterInAnnulus_InvalidRadii_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => ScatterMath.ScatterInAnnulus(1, Vector2.zero, 5f, 5f, 3, 1f));
        }

        [Test]
        public void Ring_WithoutJitter_PlacesPointsOnTheCircleEvenly()
        {
            var points = ScatterMath.Ring(1, Vector2.zero, 8f, 4, 0f, 0f);

            Assert.AreEqual(4, points.Count);
            Assert.That(Vector2.Distance(points[0], new Vector2(8f, 0f)), Is.LessThan(1e-4f));
            Assert.That(Vector2.Distance(points[1], new Vector2(0f, 8f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void SquarePerimeter_PointsAreOnOrOutsideTheSquareAndCoverAllSides()
        {
            var center = new Vector2(1f, 2f);
            var points = ScatterMath.SquarePerimeter(9, center, 9f, 20, 1.5f);

            Assert.AreEqual(20, points.Count);
            var sides = new bool[4];
            foreach (var point in points)
            {
                var local = point - center;
                var edge = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y));
                Assert.That(edge, Is.InRange(9f - 1e-4f, 10.5f + 1e-4f));

                if (local.y <= -9f + 1e-4f) sides[0] = true;
                if (local.x >= 9f - 1e-4f) sides[1] = true;
                if (local.y >= 9f - 1e-4f) sides[2] = true;
                if (local.x <= -9f + 1e-4f) sides[3] = true;
            }

            CollectionAssert.AreEqual(new[] { true, true, true, true }, sides);
        }

        [Test]
        public void OutsideSquare_DropsPointsInsideOnly()
        {
            var points = new[] { new Vector2(0f, 0f), new Vector2(8.9f, 8.9f), new Vector2(9.5f, 0f), new Vector2(0f, -12f) };
            var kept = ScatterMath.OutsideSquare(points, Vector2.zero, 9f);

            CollectionAssert.AreEqual(new[] { new Vector2(9.5f, 0f), new Vector2(0f, -12f) }, kept);
        }

        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, 0f, 90f)]
        [TestCase(0f, -1f, 180f)]
        public void YawTowards_MatchesUnityYaw(float x, float y, float expected)
        {
            var yaw = ScatterMath.YawTowards(Vector2.zero, new Vector2(x, y));
            Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, expected), 1e-3f);
        }

        [Test]
        public void TileableNoise_IsInUnitRangeAndWrapsAtTheEdges()
        {
            const int size = 64;
            var noise = ScatterMath.TileableNoise(5, size, 4, 2);

            foreach (var value in noise)
                Assert.That(value, Is.InRange(0f, 1f));

            // The step across the wrap (last column -> first column) is no larger than a typical interior step.
            var maxInterior = 0f;
            var maxWrap = 0f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size - 1; x++)
                    maxInterior = Mathf.Max(maxInterior, Mathf.Abs(noise[y * size + x + 1] - noise[y * size + x]));
                maxWrap = Mathf.Max(maxWrap, Mathf.Abs(noise[y * size] - noise[y * size + size - 1]));
            }

            Assert.LessOrEqual(maxWrap, maxInterior * 1.5f + 1e-4f);
        }
    }
}
