using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K5.4 / K12.1 – Measures renderers in the local space of another transform (e.g. a prefab root), from each
    /// renderer's local bounds, so it also works for objects that have not been rendered yet (prefab contents, new models).
    /// Used to fit colliders, triggers and spouts to imported models.
    /// </summary>
    public static class RendererBoundsUtility
    {
        const int k_BoxCorners = 8;

        /// <summary>Bounds of every renderer under <paramref name="visualRoot"/> (inactive ones included), in <paramref name="space"/>.</summary>
        public static bool TryGetBounds(Transform space, Transform visualRoot, out Bounds bounds) =>
            TryGetBounds(space, visualRoot.GetComponentsInChildren<Renderer>(true), out bounds);

        /// <summary>Bounds of <paramref name="renderers"/> in the local space of <paramref name="space"/>. False if there are none.</summary>
        public static bool TryGetBounds(Transform space, IEnumerable<Renderer> renderers, out Bounds bounds)
        {
            bounds = default;
            var found = false;

            foreach (var renderer in renderers)
            {
                var local = renderer.localBounds;
                for (var i = 0; i < k_BoxCorners; i++)
                {
                    var corner = local.center + Vector3.Scale(local.extents, CornerSign(i));
                    var point = space.InverseTransformPoint(renderer.transform.TransformPoint(corner));

                    if (found)
                    {
                        bounds.Encapsulate(point);
                    }
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        found = true;
                    }
                }
            }

            return found;
        }

        static Vector3 CornerSign(int index) => new Vector3(
            (index & 1) == 0 ? -1f : 1f,
            (index & 2) == 0 ? -1f : 1f,
            (index & 4) == 0 ? -1f : 1f);
    }
}
