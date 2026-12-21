using UnityEngine;
using UnityEngine.Rendering;

namespace LightSouls.Combat
{
    /// <summary>
    /// Small world-space health bar above a regular enemy. It is built on the first hit, then follows the enemy's head,
    /// faces the player's camera and hides when the enemy dies. Enemies with a <see cref="BossNameplate"/> skip it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyHealthBar : MonoBehaviour
    {
        const float k_BackDepth = 0.004f;
        const float k_Border = 0.012f;

        static Mesh s_FallbackQuad;

        [SerializeField] Material m_BackMaterial;
        [SerializeField] Material m_FillMaterial;
        [SerializeField, Tooltip("Quad facing -Z. Empty: Unity's built-in quad.")]
        Mesh m_BarMesh;
        [SerializeField, Min(0.05f)] float m_Width = 0.5f;
        [SerializeField, Min(0.005f)] float m_Thickness = 0.05f;
        [SerializeField, Min(0f), Tooltip("Gap between the top of the enemy's model and the bar.")]
        float m_HeadClearance = 0.25f;

        IHealthSource m_Health;
        Transform m_Bar;
        Transform m_FillPivot;
        Transform m_Camera;
        float m_TopOffset;
        bool m_HasBeenHit;

        void Awake() => m_Health = GetComponent<IHealthSource>();

        void OnEnable()
        {
            if (m_Health != null)
                m_Health.DamageTaken += OnDamageTaken;
        }

        void OnDisable()
        {
            if (m_Health != null)
                m_Health.DamageTaken -= OnDamageTaken;
            if (m_Bar != null)
                m_Bar.gameObject.SetActive(false);
        }

        void Start()
        {
            // Bosses (Alpha Wolf, Grukk) already show a named bar.
            if (m_Health == null || GetComponentInChildren<BossNameplate>(true) != null)
                enabled = false;
        }

        void OnDamageTaken(float damage)
        {
            m_HasBeenHit = true;
            if (m_Bar == null)
                BuildBar();
        }

        void LateUpdate()
        {
            if (m_Bar == null)
                return;

            bool show = HealthBarMath.ShouldShow(m_HasBeenHit, m_Health.IsDead);
            if (m_Bar.gameObject.activeSelf != show)
                m_Bar.gameObject.SetActive(show);
            if (!show)
                return;

            var fill = m_FillPivot.localScale;
            fill.x = m_Width * HealthBarMath.Fill(m_Health.CurrentHealth, m_Health.MaxHealth);
            m_FillPivot.localScale = fill;

            // World size and height stay the same on scaled enemies (the arena wolf's root is 0.2).
            var parentScale = transform.lossyScale;
            m_Bar.localScale = new Vector3(SafeInverse(parentScale.x), SafeInverse(parentScale.y), SafeInverse(parentScale.z));
            m_Bar.position = transform.position + Vector3.up * m_TopOffset;

            if (m_Camera == null && Camera.main != null)
                m_Camera = Camera.main.transform;
            if (m_Camera != null)
            {
                var away = m_Bar.position - m_Camera.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.0001f)
                    m_Bar.rotation = Quaternion.LookRotation(away);
            }
        }

        void BuildBar()
        {
            if (m_BackMaterial == null || m_FillMaterial == null)
            {
                Debug.LogWarning($"[EnemyHealthBar] {name} has no bar materials; the bar is off.", this);
                enabled = false;
                return;
            }

            m_TopOffset = ModelTop() + m_HeadClearance;
            var mesh = m_BarMesh != null ? m_BarMesh : FallbackQuad();

            m_Bar = new GameObject("Health Bar").transform;
            m_Bar.SetParent(transform, false);
            CreateQuad("Back", m_Bar, mesh, m_BackMaterial, new Vector3(0f, 0f, k_BackDepth),
                new Vector3(m_Width + k_Border * 2f, m_Thickness + k_Border * 2f, 1f));

            // Pivot at the left edge: its X scale is the fill, so the bar empties towards the left.
            m_FillPivot = new GameObject("Fill Pivot").transform;
            m_FillPivot.SetParent(m_Bar, false);
            m_FillPivot.localPosition = new Vector3(-m_Width * 0.5f, 0f, 0f);
            m_FillPivot.localScale = new Vector3(m_Width, 1f, 1f);
            CreateQuad("Fill", m_FillPivot, mesh, m_FillMaterial, new Vector3(0.5f, 0f, 0f), new Vector3(1f, m_Thickness, 1f));
        }

        /// <summary>Height of the enemy's highest renderer above its pivot, measured once.</summary>
        float ModelTop()
        {
            bool found = false;
            float top = 0f;
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                if (!(renderer is SkinnedMeshRenderer || renderer is MeshRenderer))
                    continue;
                top = found ? Mathf.Max(top, renderer.bounds.max.y) : renderer.bounds.max.y;
                found = true;
            }
            return found ? Mathf.Max(0f, top - transform.position.y) : 1f;
        }

        static void CreateQuad(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var quad = new GameObject(name);
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = position;
            quad.transform.localScale = scale;
            quad.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static Mesh FallbackQuad()
        {
            if (s_FallbackQuad == null)
            {
                var primitive = GameObject.CreatePrimitive(PrimitiveType.Quad);
                s_FallbackQuad = primitive.GetComponent<MeshFilter>().sharedMesh;
                Destroy(primitive);
            }
            return s_FallbackQuad;
        }

        static float SafeInverse(float value) => Mathf.Abs(value) > 0.0001f ? 1f / value : 1f;
    }
}
