using System;
using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.Spells
{

/// <summary>
/// Recognizes a single closed, inverted-triangle stroke. The stroke is projected
/// into a stable frame when assigned (recommended: XR camera), resampled, normalized,
/// then compared with the rune shape. A best-fit plane is used as a fallback.
/// </summary>
public sealed class UnistrokeRuneRecognizer : MonoBehaviour
{
    private const int ResampledPointCount = 48;
    private const float TemplateHeight = 0.85f;
    private static readonly List<Vector2> Template = CreateInvertedTriangleTemplate(ResampledPointCount);

    public enum Rejection { None, TooShort, OpenStroke, ShapeMismatch }
    public float RequiredSimilarity => requiredSimilarity;
    public bool IsConfigured => gestureInput != null;

    [Tooltip("SpellGestureInput that receives the right-controller wand gesture.")]
    [SerializeField] private SpellGestureInput gestureInput;
    [Tooltip("Assign the XR camera or another stable drawing plane so upright and inverted runes stay distinct.")]
    [SerializeField] private Transform projectionFrame;
    [SerializeField] private bool useMainCameraFrame;
    [Tooltip("Minimum normalized similarity required to accept the inverted-triangle rune. Tune from desktop test results.")]
    [SerializeField, Range(0f, 1f)] private float requiredSimilarity = 0.8f;
    [Tooltip("Maximum endpoint gap as a fraction of the stroke length before the stroke is considered open.")]
    [SerializeField, Range(0.05f, 0.5f)] private float maximumClosureRatio = 0.3f;
    [SerializeField] private RuneAttempts attempts = new RuneAttempts();
    public RuneAttempts Attempts => attempts;

    public void ResetAttempts() => attempts.Clear();

    /// <summary>Invoked when the inverted-triangle rune passes the similarity threshold.</summary>
    public event Action<float> RuneAccepted;

    /// <summary>Invoked when a completed stroke does not pass the similarity threshold.</summary>
    public event Action<float> RuneRejected;

    private void Awake()
    {
        if (attempts == null)
            attempts = new RuneAttempts();
    }

    private void OnEnable()
    {
        if (gestureInput != null)
            gestureInput.GestureCompleted += HandleGestureCompleted;
    }

    private void OnDisable()
    {
        if (gestureInput != null)
            gestureInput.GestureCompleted -= HandleGestureCompleted;
    }

    /// <summary>
    /// Scores a captured world-space stroke from 0 to 1. This public method also
    /// allows recorded or simulated strokes to be passed in without an XR device.
    /// </summary>
    public bool TryRecognize(IReadOnlyList<Vector3> worldPoints, out float similarity)
    {
        similarity = 0f;
        if (worldPoints == null || worldPoints.Count < 8)
            return false;

        if (!TryProjectGesture(worldPoints, out List<Vector2> projected))
            return false;

        return TryRecognize2D(projected, out similarity);
    }

    /// <summary>Uses drawing-plane coordinates (positive Y is up), including desktop mouse input.</summary>
    public bool TryRecognize2D(IReadOnlyList<Vector2> projected, out float similarity)
        => TryRecognize2D(projected, out similarity, out _);

    public bool TryRecognize2D(IReadOnlyList<Vector2> projected, out float similarity, out Rejection reason)
    {
        similarity = 0f;
        reason = Rejection.TooShort;
        if (projected == null || projected.Count < 8)
            return false;
        for (int i = 0; i < projected.Count; i++)
            if (float.IsNaN(projected[i].x) || float.IsNaN(projected[i].y) ||
                float.IsInfinity(projected[i].x) || float.IsInfinity(projected[i].y))
                return false;

        float pathLength = GetPathLength(projected, closePath: false);
        if (pathLength <= Mathf.Epsilon)
            return false;

        float closureRatio = Vector2.Distance(projected[0], projected[projected.Count - 1]) / pathLength;
        if (closureRatio > maximumClosureRatio)
        {
            reason = Rejection.OpenStroke;
            return false;
        }

        // Bound the work even for long strokes. Only allow a small tilt so that
        // turning an upright triangle upside down is never part of the match.
        List<Vector2> sampled = ResampleClosedPath(projected, ResampledPointCount);
        var rotated = new List<Vector2>(ResampledPointCount);
        float bestError = float.MaxValue;
        for (int degrees = -15; degrees <= 15; degrees += 5)
        {
            float cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
            float sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
            rotated.Clear();
            foreach (Vector2 point in sampled)
                rotated.Add(new Vector2(point.x * cos - point.y * sin, point.x * sin + point.y * cos));

            Normalize(rotated);
            // Scaling the axes separately changes the relative lengths of the sides.
            var candidate = ResampleClosedPath(rotated, ResampledPointCount);
            bestError = Mathf.Min(bestError, FindBestCyclicMatchError(candidate, Template));
        }

        // At 80% similarity, allow an average deviation of 10% of the template width.
        similarity = Mathf.Clamp01(1f - bestError / 0.5f);
        bool accepted = similarity >= requiredSimilarity;
        reason = accepted ? Rejection.None : Rejection.ShapeMismatch;
        return accepted;
    }

    private void HandleGestureCompleted(Vector3[] points)
    {
        bool accepted = TryRecognize(points, out float similarity);
        PublishResult(accepted, similarity);
    }

    /// <summary>Submit a completed mouse stroke. TryRecognize2D alone only previews a score.</summary>
    public bool Submit2D(IReadOnlyList<Vector2> points, out float similarity, out Rejection reason)
    {
        bool accepted = TryRecognize2D(points, out similarity, out reason);
        PublishResult(accepted, similarity);
        return accepted;
    }

    private void PublishResult(bool accepted, float similarity)
    {
        attempts.Record(accepted);
        if (accepted)
            RuneAccepted?.Invoke(similarity);
        else
            RuneRejected?.Invoke(similarity);
    }

    private bool TryProjectGesture(IReadOnlyList<Vector3> worldPoints, out List<Vector2> projected)
    {
        var frame = projectionFrame;
        if (frame == null && useMainCameraFrame && Camera.main is Camera camera)
            frame = camera.transform;
        if (frame == null)
            return TryProjectToBestFitPlane(worldPoints, out projected);

        projected = new List<Vector2>(worldPoints.Count);
        for (int i = 0; i < worldPoints.Count; i++)
        {
            Vector3 localPoint = frame.InverseTransformPoint(worldPoints[i]);
            projected.Add(new Vector2(localPoint.x, localPoint.y));
        }

        return true;
    }

    private static bool TryProjectToBestFitPlane(IReadOnlyList<Vector3> points, out List<Vector2> projected)
    {
        projected = null;
        Vector3 centroid = Vector3.zero;
        for (int i = 0; i < points.Count; i++)
            centroid += points[i];
        centroid /= points.Count;

        // Symmetric covariance matrix for the gesture points.
        float[,] covariance = new float[3, 3];
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 d = points[i] - centroid;
            covariance[0, 0] += d.x * d.x;
            covariance[0, 1] += d.x * d.y;
            covariance[0, 2] += d.x * d.z;
            covariance[1, 1] += d.y * d.y;
            covariance[1, 2] += d.y * d.z;
            covariance[2, 2] += d.z * d.z;
        }

        covariance[1, 0] = covariance[0, 1];
        covariance[2, 0] = covariance[0, 2];
        covariance[2, 1] = covariance[1, 2];

        Vector3 normal = FindSmallestEigenvector(covariance);
        if (normal.sqrMagnitude < 0.000001f)
            return false;
        normal.Normalize();

        // The small gap between the endpoints has no bearing on which way is up.
        Vector3 axisY = Vector3.ProjectOnPlane(Vector3.up, normal);
        if (axisY.sqrMagnitude < 0.000001f)
            axisY = Vector3.ProjectOnPlane(Vector3.forward, normal);
        axisY.Normalize();
        Vector3 axisX = Vector3.Cross(axisY, normal).normalized;
        projected = new List<Vector2>(points.Count);
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 d = points[i] - centroid;
            projected.Add(new Vector2(Vector3.Dot(d, axisX), Vector3.Dot(d, axisY)));
        }

        return true;
    }

    private static Vector3 FindSmallestEigenvector(float[,] matrix)
    {
        float[,] a = (float[,])matrix.Clone();
        float[,] vectors =
        {
            { 1f, 0f, 0f },
            { 0f, 1f, 0f },
            { 0f, 0f, 1f }
        };

        for (int iteration = 0; iteration < 16; iteration++)
        {
            int p = 0;
            int q = 1;
            float largest = Mathf.Abs(a[p, q]);
            if (Mathf.Abs(a[0, 2]) > largest)
            {
                p = 0;
                q = 2;
                largest = Mathf.Abs(a[p, q]);
            }
            if (Mathf.Abs(a[1, 2]) > largest)
            {
                p = 1;
                q = 2;
                largest = Mathf.Abs(a[p, q]);
            }
            if (largest < 0.000001f)
                break;

            float angle = 0.5f * Mathf.Atan2(2f * a[p, q], a[q, q] - a[p, p]);
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            float app = a[p, p];
            float aqq = a[q, q];
            float apq = a[p, q];

            for (int k = 0; k < 3; k++)
            {
                if (k == p || k == q)
                    continue;

                float akp = a[k, p];
                float akq = a[k, q];
                a[k, p] = a[p, k] = c * akp - s * akq;
                a[k, q] = a[q, k] = s * akp + c * akq;
            }

            a[p, p] = c * c * app - 2f * s * c * apq + s * s * aqq;
            a[q, q] = s * s * app + 2f * s * c * apq + c * c * aqq;
            a[p, q] = a[q, p] = 0f;

            for (int k = 0; k < 3; k++)
            {
                float vkp = vectors[k, p];
                float vkq = vectors[k, q];
                vectors[k, p] = c * vkp - s * vkq;
                vectors[k, q] = s * vkp + c * vkq;
            }
        }

        int smallestIndex = 0;
        if (a[1, 1] < a[smallestIndex, smallestIndex])
            smallestIndex = 1;
        if (a[2, 2] < a[smallestIndex, smallestIndex])
            smallestIndex = 2;

        return new Vector3(
            vectors[0, smallestIndex],
            vectors[1, smallestIndex],
            vectors[2, smallestIndex]);
    }

    private static float GetPathLength(IReadOnlyList<Vector2> points, bool closePath)
    {
        float length = 0f;
        for (int i = 1; i < points.Count; i++)
            length += Vector2.Distance(points[i - 1], points[i]);
        if (closePath && points.Count > 1)
            length += Vector2.Distance(points[points.Count - 1], points[0]);
        return length;
    }

    private static List<Vector2> ResampleClosedPath(IReadOnlyList<Vector2> points, int count)
    {
        List<Vector2> path = new List<Vector2>(points.Count + 1);
        for (int i = 0; i < points.Count; i++)
            path.Add(points[i]);
        path.Add(points[0]);

        float totalLength = GetPathLength(points, closePath: true);
        List<Vector2> result = new List<Vector2>(count);
        int segment = 1;
        float traversed = 0f;

        for (int sample = 0; sample < count; sample++)
        {
            float targetDistance = totalLength * sample / count;
            while (segment < path.Count - 1)
            {
                float segmentLength = Vector2.Distance(path[segment - 1], path[segment]);
                if (traversed + segmentLength >= targetDistance)
                    break;
                traversed += segmentLength;
                segment++;
            }

            float currentSegmentLength = Vector2.Distance(path[segment - 1], path[segment]);
            float t = currentSegmentLength > Mathf.Epsilon
                ? (targetDistance - traversed) / currentSegmentLength
                : 0f;
            result.Add(Vector2.Lerp(path[segment - 1], path[segment], Mathf.Clamp01(t)));
        }

        return result;
    }

    private static List<Vector2> CreateInvertedTriangleTemplate(int count)
    {
        List<Vector2> vertices = new List<Vector2>
        {
            new Vector2(-0.5f, TemplateHeight / 2),
            new Vector2(0.5f, TemplateHeight / 2),
            new Vector2(0f, -TemplateHeight / 2)
        };
        return ResampleClosedPath(vertices, count);
    }

    private static void Normalize(List<Vector2> points)
    {
        Vector2 min = points[0];
        Vector2 max = points[0];
        for (int i = 1; i < points.Count; i++)
        {
            min = Vector2.Min(min, points[i]);
            max = Vector2.Max(max, points[i]);
        }

        Vector2 center = (min + max) * 0.5f;
        Vector2 size = max - min;
        // Adapt to wide and tall gestures, but don't stretch a nearly flat stroke into a triangle.
        float scaleX = Mathf.Max(size.x, size.y / 1.5f);
        float scaleY = Mathf.Max(size.y / TemplateHeight, size.x * 0.55f);
        if (scaleX <= Mathf.Epsilon || scaleY <= Mathf.Epsilon)
            return;

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 offset = points[i] - center;
            points[i] = new Vector2(offset.x / scaleX, offset.y / scaleY);
        }
    }

    private static float FindBestCyclicMatchError(IReadOnlyList<Vector2> points, IReadOnlyList<Vector2> template)
    {
        float bestError = float.MaxValue;
        int count = points.Count;

        for (int direction = 0; direction < 2; direction++)
        {
            for (int offset = 0; offset < count; offset++)
            {
                float totalError = 0f;
                for (int i = 0; i < count; i++)
                {
                    int templateIndex = direction == 0
                        ? (i + offset) % count
                        : (offset - i + count) % count;
                    totalError += Vector2.Distance(points[i], template[templateIndex]);
                }

                bestError = Mathf.Min(bestError, totalError / count);
            }
        }

        return bestError;
    }
}
}
