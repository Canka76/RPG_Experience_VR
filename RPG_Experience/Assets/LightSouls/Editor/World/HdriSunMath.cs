using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G4 – Pure, unit-testable equirectangular (lat-long) HDRI math matching <c>LightSouls/Skybox HDRI Fog</c>:
    /// UV ↔ world-direction conversion honoring skybox Y rotation, brightest upper-hemisphere sun detection,
    /// and horizon-band fog color sampling.
    /// </summary>
    public static class HdriSunMath
    {
        const float k_HorizonMinV = 0.51f;
        const float k_HorizonMaxV = 0.56f;
        const float k_MaxHorizonSampleLuminance = 2.0f;

        /// <summary>
        /// Rotates a direction vector around the world Y axis using the exact same matrix as
        /// <c>LightSoulsSkyboxFog.shader</c>'s <c>RotateAroundYInDegrees</c>.
        /// </summary>
        public static Vector3 RotateAroundY(Vector3 direction, float angleDegrees)
        {
            var angle = angleDegrees * Mathf.Deg2Rad;
            var sinA = Mathf.Sin(angle);
            var cosA = Mathf.Cos(angle);
            var x = cosA * direction.x - sinA * direction.z;
            var z = sinA * direction.x + cosA * direction.z;
            return new Vector3(x, direction.y, z);
        }

        /// <summary>
        /// Converts a world-space direction (pointing from origin toward the sky) into equirectangular UV coordinates,
        /// honoring the skybox <c>_Rotation</c> value.
        /// </summary>
        public static Vector2 WorldDirectionToUv(Vector3 worldDirection, float rotationDegrees)
        {
            var dir = RotateAroundY(worldDirection.normalized, -rotationDegrees).normalized;
            var longitude = Mathf.Atan2(dir.z, dir.x);
            var latitude = Mathf.Acos(Mathf.Clamp(dir.y, -1f, 1f));
            var u = Mathf.Repeat(0.5f - longitude / (2f * Mathf.PI), 1f);
            var v = 1f - latitude / Mathf.PI;
            return new Vector2(u, v);
        }

        /// <summary>
        /// Converts equirectangular UV coordinates back into a unit world-space direction pointing toward the sky,
        /// honoring the skybox <c>_Rotation</c> value (exact inverse of <see cref="WorldDirectionToUv"/>).
        /// </summary>
        public static Vector3 UvToWorldDirection(float u, float v, float rotationDegrees)
        {
            var longitude = (0.5f - u) * (2f * Mathf.PI);
            var latitude = (1f - Mathf.Clamp01(v)) * Mathf.PI;
            var sinLat = Mathf.Sin(latitude);
            var dirRot = new Vector3(
                sinLat * Mathf.Cos(longitude),
                Mathf.Cos(latitude),
                sinLat * Mathf.Sin(longitude));
            return RotateAroundY(dirRot, rotationDegrees).normalized;
        }

        /// <summary>
        /// Converts a direction pointing toward the sun into a Directional Light rotation
        /// (light <c>transform.forward</c> shines away from the sun).
        /// </summary>
        public static Quaternion DirectionToLightRotation(Vector3 directionToSun)
        {
            var fromSun = -directionToSun.normalized;
            var up = Mathf.Abs(Vector3.Dot(fromSun, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(fromSun, up);
        }

        /// <summary>Rec.709 linear luminance.</summary>
        public static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>Normalizes a linear HDR color to peak-1 hue and converts it to sRGB (for <c>Light.color</c>).</summary>
        public static Color NormalizeLinearHueToSrgb(Color linearColor)
        {
            var r = Mathf.Max(0f, linearColor.r);
            var g = Mathf.Max(0f, linearColor.g);
            var b = Mathf.Max(0f, linearColor.b);
            var max = Mathf.Max(r, Mathf.Max(g, b));
            if (max <= 1e-6f)
                return Color.white;

            return new Color(
                Mathf.LinearToGammaSpace(r / max),
                Mathf.LinearToGammaSpace(g / max),
                Mathf.LinearToGammaSpace(b / max),
                1f);
        }

        /// <summary>
        /// Finds the brightest region in the upper hemisphere (<c>v &gt;= 0.5</c>) of a linear equirectangular pixel array
        /// (row 0 = bottom, row <paramref name="height"/>-1 = top) and returns the world direction to the sun and its
        /// normalized sRGB hue.
        /// </summary>
        public static void FindBrightestUpperHemisphere(
            Color[] linearPixels,
            int width,
            int height,
            float rotationDegrees,
            out Vector3 directionToSun,
            out Color sunColorSrgb)
        {
            var startY = height / 2;
            var peakX = 0;
            var peakY = startY;
            var peakLum = -1f;

            for (var y = startY; y < height; y++)
            {
                var rowOffset = y * width;
                for (var x = 0; x < width; x++)
                {
                    var lum = Luminance(linearPixels[rowOffset + x]);
                    if (lum > peakLum)
                    {
                        peakLum = lum;
                        peakX = x;
                        peakY = y;
                    }
                }
            }

            if (peakLum <= 1e-6f)
            {
                directionToSun = new Vector3(0.3f, 0.8f, 0.5f).normalized;
                sunColorSrgb = Color.white;
                return;
            }

            var threshold = peakLum * 0.5f;
            var weightSum = 0.0;
            var weightedU = 0.0;
            var weightedV = 0.0;
            var colorSum = Color.black;
            var colorWeight = 0.0;

            var peakU = (peakX + 0.5f) / width;

            for (var dy = -1; dy <= 1; dy++)
            {
                var ny = Mathf.Clamp(peakY + dy, startY, height - 1);
                for (var dx = -1; dx <= 1; dx++)
                {
                    var nx = (peakX + dx + width) % width;
                    var px = linearPixels[ny * width + nx];
                    var lum = Luminance(px);
                    if (lum < threshold)
                        continue;

                    var uOffset = dx / (double)width;
                    var v = (ny + 0.5) / height;
                    weightedU += (peakU + uOffset) * lum;
                    weightedV += v * lum;
                    weightSum += lum;

                    colorSum += new Color(Mathf.Max(0f, px.r), Mathf.Max(0f, px.g), Mathf.Max(0f, px.b), 0f) * lum;
                    colorWeight += lum;
                }
            }

            var finalU = weightSum > 0.0 ? Mathf.Repeat((float)(weightedU / weightSum), 1f) : peakU;
            var finalV = weightSum > 0.0 ? Mathf.Clamp01((float)(weightedV / weightSum)) : (peakY + 0.5f) / height;
            directionToSun = UvToWorldDirection(finalU, finalV, rotationDegrees);

            var meanLinear = colorWeight > 0.0 ? colorSum / (float)colorWeight : Color.white;
            sunColorSrgb = NormalizeLinearHueToSrgb(meanLinear);
        }

        /// <summary>
        /// Computes the scene fog color by averaging a thin band just above the horizon (<c>v in [0.51, 0.56]</c>),
        /// clamping extreme sun-disc luminance so the fog never blows out, scaling by <paramref name="exposure"/>,
        /// and converting linear HDR to sRGB for <c>RenderSettings.fogColor</c>.
        /// </summary>
        public static Color ComputeHorizonFogColor(
            Color[] linearPixels,
            int width,
            int height,
            float exposure = 1f)
        {
            var rSum = 0.0;
            var gSum = 0.0;
            var bSum = 0.0;
            var count = 0;

            for (var y = 0; y < height; y++)
            {
                var v = (y + 0.5f) / height;
                if (v < k_HorizonMinV || v > k_HorizonMaxV)
                    continue;

                var rowOffset = y * width;
                for (var x = 0; x < width; x++)
                {
                    var px = linearPixels[rowOffset + x];
                    var r = Mathf.Max(0f, px.r);
                    var g = Mathf.Max(0f, px.g);
                    var b = Mathf.Max(0f, px.b);
                    var lum = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                    if (lum > k_MaxHorizonSampleLuminance)
                    {
                        var scale = k_MaxHorizonSampleLuminance / lum;
                        r *= scale;
                        g *= scale;
                        b *= scale;
                    }

                    rSum += r;
                    gSum += g;
                    bSum += b;
                    count++;
                }
            }

            if (count == 0)
                return new Color(0.65f, 0.72f, 0.80f, 1f);

            var inv = 1.0 / count;
            var linR = Mathf.Clamp01((float)(rSum * inv) * exposure);
            var linG = Mathf.Clamp01((float)(gSum * inv) * exposure);
            var linB = Mathf.Clamp01((float)(bSum * inv) * exposure);
            return new Color(
                Mathf.LinearToGammaSpace(linR),
                Mathf.LinearToGammaSpace(linG),
                Mathf.LinearToGammaSpace(linB),
                1f);
        }
    }
}
