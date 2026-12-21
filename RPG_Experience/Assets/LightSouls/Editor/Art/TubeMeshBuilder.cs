using System;
using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Builds organic tube meshes (staff shafts, branches, wraps, metal bands) by sweeping a ring along a curve, and
    /// collects them into one <see cref="Mesh"/> with one submesh per material. UVs wrap around the tube (u) and run
    /// along it in metres (v), so tileable PBR textures keep a believable real-world scale.
    /// </summary>
    internal sealed class TubeMeshBuilder
    {
        const float k_Tau = Mathf.PI * 2f;
        const float k_TangentStep = 0.001f;

        readonly List<Vector3> m_Vertices = new List<Vector3>();
        readonly List<Vector2> m_Uvs = new List<Vector2>();
        readonly List<List<int>> m_Triangles = new List<List<int>>();
        readonly List<(int first, int second)> m_SeamPairs = new List<(int, int)>();

        /// <summary>Creates a builder for a mesh with <paramref name="submeshCount"/> submeshes (materials).</summary>
        public TubeMeshBuilder(int submeshCount)
        {
            for (var i = 0; i < submeshCount; i++)
                m_Triangles.Add(new List<int>());
        }

        /// <summary>Triangles added so far.</summary>
        public int TriangleCount
        {
            get
            {
                var count = 0;
                foreach (var list in m_Triangles)
                    count += list.Count / 3;
                return count;
            }
        }

        /// <summary>
        /// Sweeps a ring along <paramref name="centre"/>(t), t = 0..1. <paramref name="radius"/>(t, angle) gives the
        /// surface distance from the centre line, so knots, wraps and tapers are just radius functions. Let the radius
        /// fall to (almost) zero at an end to close it: no caps are added.
        /// </summary>
        /// <param name="submesh">Material slot of the tube.</param>
        /// <param name="rings">Number of segments along the tube (rings + 1 vertex rings).</param>
        /// <param name="segments">Vertices around the tube.</param>
        /// <param name="metresPerV">Length along the tube that one texture repeat (v = 0..1) covers.</param>
        /// <param name="uWraps">Texture repeats around the tube.</param>
        public void AddTube(int submesh, Func<float, Vector3> centre, Func<float, float, float> radius,
            int rings, int segments, float metresPerV, float uWraps)
        {
            var ringSize = segments + 1; // the seam vertex is doubled so u can run 0..uWraps
            var firstVertex = m_Vertices.Count;
            var tangent = Tangent(centre, 0f);
            var normal = InitialNormal(tangent);
            var arcLength = 0f;
            var previousCentre = centre(0f);

            for (var i = 0; i <= rings; i++)
            {
                var t = (float)i / rings;
                var c = centre(t);
                arcLength += Vector3.Distance(c, previousCentre);
                previousCentre = c;

                // Parallel transport: turn the frame with the curve, so the ring never twists by itself.
                var nextTangent = Tangent(centre, t);
                normal = Quaternion.FromToRotation(tangent, nextTangent) * normal;
                tangent = nextTangent;
                normal = Vector3.ProjectOnPlane(normal, tangent).normalized;
                var binormal = Vector3.Cross(tangent, normal);

                for (var j = 0; j <= segments; j++)
                {
                    var angle = k_Tau * j / segments;
                    var direction = Mathf.Cos(angle) * normal + Mathf.Sin(angle) * binormal;
                    m_Vertices.Add(c + direction * radius(t, angle));
                    m_Uvs.Add(new Vector2(uWraps * j / segments, arcLength / metresPerV));
                }

                m_SeamPairs.Add((firstVertex + i * ringSize, firstVertex + i * ringSize + segments));
            }

            var triangles = m_Triangles[submesh];
            for (var i = 0; i < rings; i++)
            {
                for (var j = 0; j < segments; j++)
                {
                    var a = firstVertex + i * ringSize + j;
                    var b = a + ringSize; // next ring
                    var c = a + 1;        // next around
                    var d = b + 1;
                    // Winding (a, c, b) faces outward: Unity's front face normal is cross(c - a, b - a) = +radial here.
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(c); triangles.Add(d); triangles.Add(b);
                }
            }
        }

        /// <summary>Writes everything into <paramref name="mesh"/> (cleared first, so the asset keeps its identity).</summary>
        public void WriteTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = m_Vertices.Count > ushort.MaxValue
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(m_Vertices);
            mesh.SetUVs(0, m_Uvs);
            mesh.subMeshCount = m_Triangles.Count;
            for (var i = 0; i < m_Triangles.Count; i++)
                mesh.SetTriangles(m_Triangles[i], i);

            mesh.RecalculateNormals();
            SmoothSeams(mesh);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }

        /// <summary>The doubled seam vertices get separate normals from RecalculateNormals: average them.</summary>
        void SmoothSeams(Mesh mesh)
        {
            var normals = mesh.normals;
            foreach (var (first, second) in m_SeamPairs)
            {
                var averaged = (normals[first] + normals[second]).normalized;
                normals[first] = averaged;
                normals[second] = averaged;
            }

            mesh.normals = normals;
        }

        static Vector3 Tangent(Func<float, Vector3> centre, float t)
        {
            var t0 = Mathf.Clamp01(t - k_TangentStep);
            var t1 = Mathf.Clamp01(t + k_TangentStep);
            var direction = centre(t1) - centre(t0);
            return direction.sqrMagnitude > 1e-12f ? direction.normalized : Vector3.forward;
        }

        static Vector3 InitialNormal(Vector3 tangent)
        {
            var reference = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
            return Vector3.Cross(reference, tangent).normalized;
        }
    }
}
