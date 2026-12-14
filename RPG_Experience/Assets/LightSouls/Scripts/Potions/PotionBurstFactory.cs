using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.3 – Builds the potion consume burst (coloured droplets) entirely in code, so the effect works
    /// without any FX asset. Every burst is its own self-destroying scene object, independent of the bottle
    /// that is about to be removed.
    /// </summary>
    public static class PotionBurstFactory
    {
        const string k_ParticleShader = "Universal Render Pipeline/Particles/Unlit";
        const string k_FallbackShader = "Universal Render Pipeline/Unlit";
        const string k_BurstObjectName = "PotionConsumeBurst";
        const float k_MinLifetimeFactor = 0.5f;
        const float k_MinSpeedFactor = 0.3f;
        const float k_MinSizeFactor = 0.5f;
        const float k_HighlightBlend = 0.4f; // second start colour = liquid colour blended towards white

        static Material s_DefaultMaterial;
        static Mesh s_DropletMesh;

        /// <summary>Spawns and plays a code-built droplet burst. <paramref name="material"/> null = runtime default.</summary>
        public static ParticleSystem Spawn(Vector3 position, Color color, PotionBurstSettings settings, Material material = null)
        {
            var burstObject = new GameObject(k_BurstObjectName);
            burstObject.transform.position = position;

            var particles = burstObject.AddComponent<ParticleSystem>();
            // A new ParticleSystem starts playing at once; its duration cannot be changed while playing.
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ConfigureMain(particles, color, settings);
            ConfigureEmission(particles, settings);
            ConfigureShape(particles, settings);
            ConfigureShrinkOverLifetime(particles);
            ConfigureRenderer(burstObject.GetComponent<ParticleSystemRenderer>(), material != null ? material : DefaultMaterial);

            particles.Play();
            return particles;
        }

        /// <summary>Spawns a designer-made burst prefab (should be non-looping), tinted with <paramref name="color"/>.</summary>
        public static ParticleSystem SpawnFromPrefab(ParticleSystem prefab, Vector3 position, Color color)
        {
            var particles = Object.Instantiate(prefab, position, Quaternion.identity);
            var main = particles.main;
            main.startColor = color;
            main.stopAction = ParticleSystemStopAction.Destroy;
            particles.Play(true);
            return particles;
        }

        /// <summary>
        /// Creates an opaque URP particle material that shows the per-particle colour.
        /// Returns null (with a warning) if no suitable shader is available.
        /// </summary>
        public static Material CreateDefaultMaterial()
        {
            var shader = Shader.Find(k_ParticleShader);
            if (shader == null)
                shader = Shader.Find(k_FallbackShader);

            if (shader == null)
            {
                Debug.LogWarning($"[PotionBurstFactory] Shader '{k_ParticleShader}' not found; assign a burst material on PotionConsumeFeedback.");
                return null;
            }

            return new Material(shader) { name = "PotionBurst" };
        }

        static Material DefaultMaterial
        {
            get
            {
                if (s_DefaultMaterial == null)
                    s_DefaultMaterial = CreateDefaultMaterial();

                return s_DefaultMaterial;
            }
        }

        static Mesh DropletMesh
        {
            get
            {
                if (s_DropletMesh == null)
                {
                    // Borrow Unity's built-in sphere mesh; the temporary object is removed immediately.
                    var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    s_DropletMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
                    Object.DestroyImmediate(sphere);
                }

                return s_DropletMesh;
            }
        }

        static void ConfigureMain(ParticleSystem particles, Color color, PotionBurstSettings settings)
        {
            var main = particles.main;
            main.duration = settings.Lifetime;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(settings.Lifetime * k_MinLifetimeFactor, settings.Lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(settings.Speed * k_MinSpeedFactor, settings.Speed);
            main.startSize = new ParticleSystem.MinMaxCurve(settings.Size * k_MinSizeFactor, settings.Size);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, k_HighlightBlend));
            main.gravityModifier = settings.Gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = settings.Count;
            main.stopAction = ParticleSystemStopAction.Destroy;
        }

        static void ConfigureEmission(ParticleSystem particles, PotionBurstSettings settings)
        {
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)settings.Count) });
        }

        static void ConfigureShape(ParticleSystem particles, PotionBurstSettings settings)
        {
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = settings.SpawnRadius;
        }

        static void ConfigureShrinkOverLifetime(ParticleSystem particles)
        {
            var sizeOverLifetime = particles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        }

        static void ConfigureRenderer(ParticleSystemRenderer particleRenderer, Material material)
        {
            var mesh = DropletMesh;
            if (mesh != null)
            {
                particleRenderer.renderMode = ParticleSystemRenderMode.Mesh;
                particleRenderer.mesh = mesh;
            }

            if (material != null)
                particleRenderer.sharedMaterial = material;

            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;
        }
    }
}
