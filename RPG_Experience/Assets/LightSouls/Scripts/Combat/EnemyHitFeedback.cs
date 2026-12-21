using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>
    /// Makes every hit on an enemy readable: the body flashes red (emission, so it shows even in the dark mine),
    /// the model flinches back from the player with a short shake, a damage number pops out, and a health bar
    /// appears above the head after the first hit. EnemyAI and BossAI add it themselves when it is missing.
    /// </summary>
    /// <remarks>
    /// Only the visual model (the Animator's transform, a child of the root) is moved, never the root, so the
    /// NavMeshAgent and the AI are unaffected. Bosses keep their own nameplate, so the bar is skipped for them.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class EnemyHitFeedback : MonoBehaviour
    {
        [Header("Flash")]
        [SerializeField] Color m_FlashColor = new Color(1f, 0.12f, 0.06f);
        [SerializeField, Min(0f)] float m_FlashIntensity = 1.6f;
        [SerializeField, Min(0.01f)] float m_FlashDuration = 0.2f;

        [Header("Flinch")]
        [Tooltip("Model that flinches. Empty: the Animator's transform, if it is a child of this object.")]
        [SerializeField] Transform m_Visual;
        [SerializeField, Min(0.01f)] float m_FlinchDuration = 0.3f;
        [SerializeField, Min(0f)] float m_KnockbackDistance = 0.14f;
        [SerializeField, Min(0f)] float m_FlinchTilt = 10f;
        [SerializeField, Min(0f)] float m_ShakeAmplitude = 0.025f;

        [Header("Health bar and numbers")]
        [Tooltip("Off for bosses, which have their own nameplate.")]
        [SerializeField] bool m_HealthBar = true;
        [SerializeField] bool m_DamageNumbers = true;
        [SerializeField, Min(0.1f)] float m_BarWidth = 0.7f;
        [SerializeField, Min(0.01f)] float m_BarThickness = 0.07f;
        [Tooltip("Gap between the top of the model and the bar.")]
        [SerializeField, Min(0f)] float m_BarClearance = 0.25f;

        static readonly int k_EmissionColor = Shader.PropertyToID("_EmissionColor");
        static Mesh s_Quad;

        IEnemyHealth m_Health;
        readonly List<Renderer> m_Renderers = new List<Renderer>();
        MaterialPropertyBlock m_Block;
        bool m_RenderersReady;
        bool m_Flashing;
        float m_HitTime = -10f;

        Vector3 m_VisualLocalPosition;
        Quaternion m_VisualLocalRotation;
        bool m_Flinching;
        Vector3 m_HitDirection;

        Transform m_Bar;
        Transform m_FillPivot;
        Transform m_TrailPivot;
        Material m_FillMaterial;
        float m_BarHeight;
        float m_TrailFraction = 1f;
        float m_TrailHoldUntil;

        /// <summary>Tunes the feedback for a boss: a lighter flinch and no extra bar over its nameplate.</summary>
        public void ConfigureForBoss()
        {
            m_HealthBar = false;
            m_KnockbackDistance = 0.06f;
            m_FlinchTilt = 3.5f;
            m_ShakeAmplitude = 0.015f;
        }

        void Awake()
        {
            m_Health = GetComponent<IEnemyHealth>();
            if (m_Visual == null)
            {
                var animator = GetComponentInChildren<Animator>(true);
                if (animator != null && animator.transform != transform)
                    m_Visual = animator.transform;
            }

            if (m_Visual != null)
            {
                m_VisualLocalPosition = m_Visual.localPosition;
                m_VisualLocalRotation = m_Visual.localRotation;
            }

            if (GetComponentInChildren<BossNameplate>(true) != null)
                m_HealthBar = false;
        }

        void OnEnable()
        {
            if (m_Health != null)
                m_Health.Damaged += OnDamaged;
            if (m_Bar != null)
                m_Bar.gameObject.SetActive(m_Health == null || !m_Health.IsDead);
        }

        void OnDisable()
        {
            if (m_Health != null)
                m_Health.Damaged -= OnDamaged;
            if (m_Bar != null)
                m_Bar.gameObject.SetActive(false);
            EndFlash();
            EndFlinch();
        }

        void OnDestroy()
        {
            if (m_Bar != null)
                Destroy(m_Bar.gameObject);
        }

        void OnDamaged(float amount)
        {
            bool lethal = m_Health.IsDead;
            m_HitTime = Time.time;

            var camera = Camera.main;
            var from = camera != null ? camera.transform.position : transform.position - transform.forward;
            m_HitDirection = transform.position - from;
            m_HitDirection.y = 0f;
            m_HitDirection = m_HitDirection.sqrMagnitude > 0.0001f ? m_HitDirection.normalized : -transform.forward;

            StartFlash();
            // The death animation takes over on the lethal hit, so it does not flinch.
            if (!lethal && m_Visual != null)
                m_Flinching = true;
            else
                EndFlinch();

            if (m_HealthBar)
                UpdateBarOnHit(lethal);

            if (m_DamageNumbers)
                FloatingDamageNumber.Spawn(TopOfModel() + Vector3.up * 0.1f, amount, lethal);
        }

        void LateUpdate()
        {
            float since = Time.time - m_HitTime;

            if (m_Flashing)
            {
                float k = 1f - since / m_FlashDuration;
                if (k <= 0f)
                    EndFlash();
                else
                    ApplyFlash(k * k);
            }

            if (m_Flinching)
            {
                float p = since / m_FlinchDuration;
                if (p >= 1f)
                    EndFlinch();
                else
                    ApplyFlinch(since, p);
            }

            if (m_Bar != null && m_Bar.gameObject.activeSelf)
                UpdateBar();
        }

        // ------------------------------------------------------------------ flash
        void StartFlash()
        {
            if (!m_RenderersReady)
                PrepareRenderers();
            m_Flashing = true;
        }

        /// <summary>
        /// Collects the model's renderers and turns on emission in their (instanced) materials with a black emission
        /// colour, so the property block can light the body up without changing its look between hits.
        /// </summary>
        void PrepareRenderers()
        {
            m_RenderersReady = true;
            m_Block = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer
                    || r.GetComponent<TMP_Text>() != null || r.GetComponentInParent<BossNameplate>(true) != null)
                    continue;

                bool any = false;
                foreach (var material in r.materials)
                {
                    if (material == null || !material.HasProperty(k_EmissionColor))
                        continue;
                    any = true;
                    if (!material.IsKeywordEnabled("_EMISSION"))
                    {
                        material.EnableKeyword("_EMISSION");
                        material.SetColor(k_EmissionColor, Color.black);
                        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                }

                if (any)
                    m_Renderers.Add(r);
            }
        }

        void ApplyFlash(float k)
        {
            m_Block.SetColor(k_EmissionColor, m_FlashColor * (m_FlashIntensity * k));
            foreach (var r in m_Renderers)
                if (r != null)
                    r.SetPropertyBlock(m_Block);
        }

        void EndFlash()
        {
            if (!m_Flashing)
                return;
            m_Flashing = false;
            foreach (var r in m_Renderers)
                if (r != null)
                    r.SetPropertyBlock(null);
        }

        // ------------------------------------------------------------------ flinch
        void ApplyFlinch(float since, float p)
        {
            float envelope = (1f - p) * (1f - p);
            // Snaps back fast, then eases home; a fast side-to-side shake rides on top.
            float push = m_KnockbackDistance * envelope * Mathf.Clamp01(since / 0.04f);
            var side = Vector3.Cross(Vector3.up, m_HitDirection);
            float shake = Mathf.Sin(since * 70f) * m_ShakeAmplitude * envelope;
            var worldOffset = m_HitDirection * push + side * shake;

            var parent = m_Visual.parent;
            m_Visual.localPosition = m_VisualLocalPosition
                + (parent != null ? parent.InverseTransformVector(worldOffset) : worldOffset);

            // Tips the top of the body away from the blow.
            var tilt = Quaternion.AngleAxis(m_FlinchTilt * envelope, side);
            var parentRotation = parent != null ? parent.rotation : Quaternion.identity;
            m_Visual.localRotation = Quaternion.Inverse(parentRotation) * tilt * parentRotation * m_VisualLocalRotation;
        }

        void EndFlinch()
        {
            if (!m_Flinching)
                return;
            m_Flinching = false;
            if (m_Visual != null)
            {
                m_Visual.localPosition = m_VisualLocalPosition;
                m_Visual.localRotation = m_VisualLocalRotation;
            }
        }

        // ------------------------------------------------------------------ health bar
        void UpdateBarOnHit(bool lethal)
        {
            if (m_Bar == null)
                BuildBar();

            m_TrailHoldUntil = Time.time + 0.45f;
            if (lethal)
                m_Bar.gameObject.SetActive(false);
        }

        void BuildBar()
        {
            if (s_Quad == null)
                s_Quad = BuildQuad();

            m_BarHeight = TopOfModel().y - transform.position.y + m_BarClearance;
            m_Bar = new GameObject($"{name} Health Bar").transform;
            m_Bar.position = transform.position + Vector3.up * m_BarHeight;

            float frame = m_BarThickness * 0.25f;
            AddQuad("Back", m_Bar, new Vector3(0f, 0f, 0f), new Vector2(m_BarWidth + frame * 2f, m_BarThickness + frame * 2f),
                new Color(0.05f, 0.03f, 0.03f, 0.85f), 3000);

            m_TrailPivot = new GameObject("Trail Pivot").transform;
            m_TrailPivot.SetParent(m_Bar, false);
            m_TrailPivot.localPosition = new Vector3(-m_BarWidth * 0.5f, 0f, -0.002f);
            AddQuad("Trail", m_TrailPivot, new Vector3(m_BarWidth * 0.5f, 0f, 0f), new Vector2(m_BarWidth, m_BarThickness),
                new Color(1f, 0.85f, 0.6f, 0.95f), 3001);

            m_FillPivot = new GameObject("Fill Pivot").transform;
            m_FillPivot.SetParent(m_Bar, false);
            m_FillPivot.localPosition = new Vector3(-m_BarWidth * 0.5f, 0f, -0.004f);
            m_FillMaterial = AddQuad("Fill", m_FillPivot, new Vector3(m_BarWidth * 0.5f, 0f, 0f), new Vector2(m_BarWidth, m_BarThickness),
                new Color(0.85f, 0.12f, 0.08f, 1f), 3002);

            m_TrailFraction = Fraction();
        }

        void UpdateBar()
        {
            if (m_Health != null && m_Health.IsDead)
            {
                m_Bar.gameObject.SetActive(false);
                return;
            }

            m_Bar.position = transform.position + Vector3.up * m_BarHeight;
            var camera = Camera.main;
            if (camera != null)
            {
                var away = m_Bar.position - camera.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.0001f)
                    m_Bar.rotation = Quaternion.LookRotation(away);
            }

            float fraction = Fraction();
            m_FillPivot.localScale = new Vector3(Mathf.Max(0.0001f, fraction), 1f, 1f);
            // The light "lost health" part lingers a moment, then drains to the new value.
            if (Time.time >= m_TrailHoldUntil)
                m_TrailFraction = Mathf.MoveTowards(m_TrailFraction, fraction, Time.deltaTime * 1.2f);
            m_TrailFraction = Mathf.Max(m_TrailFraction, fraction);
            m_TrailPivot.localScale = new Vector3(Mathf.Max(0.0001f, m_TrailFraction), 1f, 1f);

            // Red when low, warmer when healthy.
            m_FillMaterial.color = Color.Lerp(new Color(0.9f, 0.08f, 0.05f), new Color(0.95f, 0.45f, 0.1f), fraction);
        }

        float Fraction()
        {
            return m_Health == null || m_Health.MaxHealth <= 0f ? 0f : Mathf.Clamp01(m_Health.CurrentHealth / m_Health.MaxHealth);
        }

        Material AddQuad(string label, Transform parent, Vector3 localPosition, Vector2 size, Color color, int queue)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = s_Quad;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            // Sprites/Default is unlit, always included in builds and reads well in the dark.
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader) { color = color, renderQueue = queue };
            r.sharedMaterial = material;
            return material;
        }

        static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "Health Bar Quad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        Vector3 TopOfModel()
        {
            bool found = false;
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r.GetComponent<TMP_Text>() != null)
                    continue;
                if (!found)
                {
                    bounds = r.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }

            var center = transform.position;
            return new Vector3(center.x, found ? bounds.max.y : center.y + 1.5f, center.z);
        }
    }
}
