using LightSouls.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>G4 – Unit tests for <see cref="HdriSunMath"/>.</summary>
    public class HdriSunMathTests
    {
        [TestCase(0.10f, 0.65f, 0f)]
        [TestCase(0.25f, 0.75f, 90f)]
        [TestCase(0.50f, 0.80f, 180f)]
        [TestCase(0.75f, 0.60f, 270f)]
        [TestCase(0.92f, 0.55f, 45f)]
        public void UvAndWorldDirection_RoundTripAcrossRotations(float u, float v, float rotationDeg)
        {
            var dir = HdriSunMath.UvToWorldDirection(u, v, rotationDeg);
            var roundTrip = HdriSunMath.WorldDirectionToUv(dir, rotationDeg);

            var du = Mathf.Abs(Mathf.DeltaAngle(u * 360f, roundTrip.x * 360f)) / 360f;
            Assert.AreEqual(1f, dir.magnitude, 1e-4f);
            Assert.Less(du, 1e-4f, $"u mismatch: {u} vs {roundTrip.x}");
            Assert.AreEqual(v, roundTrip.y, 1e-4f, $"v mismatch: {v} vs {roundTrip.y}");
        }

        [Test]
        public void DirectionToLightRotation_PointsForwardAwayFromSun()
        {
            var dirToSun = new Vector3(0.4f, 0.7f, -0.5f).normalized;
            var rot = HdriSunMath.DirectionToLightRotation(dirToSun);
            var forward = rot * Vector3.forward;

            Assert.Greater(Vector3.Dot(forward, -dirToSun), 0.9999f);
        }

        [Test]
        public void FindBrightestUpperHemisphere_IgnoresLowerHemisphereAndHonorsRotation()
        {
            const int width = 32;
            const int height = 16;
            var pixels = new Color[width * height];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(0.05f, 0.05f, 0.08f, 1f);

            // Brighter decoy in lower hemisphere (must be ignored).
            pixels[3 * width + 10] = new Color(100f, 100f, 100f, 1f);

            // Warm sun in upper hemisphere.
            const int sunX = 20;
            const int sunY = 12;
            pixels[sunY * width + sunX] = new Color(20f, 16f, 10f, 1f);

            HdriSunMath.FindBrightestUpperHemisphere(pixels, width, height, 60f, out var dirToSun, out var sunColorSrgb);
            var expectedDir = HdriSunMath.UvToWorldDirection((sunX + 0.5f) / width, (sunY + 0.5f) / height, 60f);

            Assert.Greater(dirToSun.y, 0.3f);
            Assert.Greater(Vector3.Dot(dirToSun, expectedDir), 0.999f);
            Assert.AreEqual(1f, sunColorSrgb.r, 1e-3f);
            Assert.Less(sunColorSrgb.b, sunColorSrgb.r);
        }

        [Test]
        public void ComputeHorizonFogColor_AveragesHorizonBandAndClampsOutliers()
        {
            const int width = 8;
            const int height = 100;
            var pixels = new Color[width * height];

            // Fill non-horizon with bright red so leaking outside [0.51, 0.56] is caught immediately.
            for (var y = 0; y < height; y++)
            {
                var v = (y + 0.5f) / height;
                var inBand = v >= 0.51f && v <= 0.56f;
                for (var x = 0; x < width; x++)
                    pixels[y * width + x] = inBand ? new Color(0.25f, 0.5f, 0.75f, 1f) : new Color(10f, 0f, 0f, 1f);
            }

            var fog = HdriSunMath.ComputeHorizonFogColor(pixels, width, height, exposure: 1f);
            Assert.AreEqual(Mathf.LinearToGammaSpace(0.25f), fog.r, 1e-3f);
            Assert.AreEqual(Mathf.LinearToGammaSpace(0.50f), fog.g, 1e-3f);
            Assert.AreEqual(Mathf.LinearToGammaSpace(0.75f), fog.b, 1e-3f);

            // Add a huge white sun spike in the band and confirm luminance clamping prevents whiteout.
            pixels[53 * width + 2] = new Color(500f, 500f, 500f, 1f);
            var clampedFog = HdriSunMath.ComputeHorizonFogColor(pixels, width, height, exposure: 1f);
            Assert.Less(clampedFog.r, 0.85f);
        }
    }
}
