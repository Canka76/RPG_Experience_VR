using System;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// G4 – Serialized placement settings for a baked box-projected <see cref="ReflectionProbe"/> stored in a
    /// <see cref="SceneAtmospherePreset"/>.
    /// </summary>
    [Serializable]
    public struct ReflectionProbeLayout
    {
        public string Name;
        public Vector3 Position;
        public Vector3 Size;
        public int Resolution;
        public bool BoxProjection;
        public int Importance;
        public float BlendDistance;

        public ReflectionProbeLayout(
            string name,
            Vector3 position,
            Vector3 size,
            int resolution = 128,
            bool boxProjection = true,
            int importance = 1,
            float blendDistance = 1.5f)
        {
            Name = name;
            Position = position;
            Size = size;
            Resolution = resolution;
            BoxProjection = boxProjection;
            Importance = importance;
            BlendDistance = blendDistance;
        }
    }
}
