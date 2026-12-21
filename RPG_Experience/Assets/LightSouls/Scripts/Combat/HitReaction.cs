using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LightSouls.Combat
{
    /// <summary>
    /// Makes a hit readable on an enemy: a short colour flash on its renderers, a scale punch on its model, a brief
    /// animator freeze (hit-stop) and a stagger with a small knockback away from the player. Listens to the
    /// <see cref="IHealthSource"/> on the same object and costs nothing between hits. Bosses keep their poise through
    /// their own <see cref="IStaggerable"/> cooldown.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HitReaction : MonoBehaviour
    {
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        struct FlashSlot
        {
            public Renderer Renderer;
            public int MaterialIndex;
            public bool HasBase;
            public Color Base;
            public bool HasEmission;
            public Color Emission;
        }

        [Header("Flash")]
        [SerializeField] Color m_FlashColor = new Color(1f, 0.3f, 0.22f);
        [SerializeField, Range(0f, 1f), Tooltip("How far the base colour moves towards the flash colour.")]
        float m_FlashTint = 0.6f;
        [SerializeField, Min(0f), Tooltip("Flash glow added on materials with emission.")]
        float m_FlashEmission = 1.2f;
        [SerializeField, Min(0f)] float m_FlashDuration = 0.12f;

        [Header("Punch")]
        [SerializeField, Tooltip("Model that is punched. Empty: the Animator's object when it is a child of this enemy.")]
        Transform m_Visual;
        [SerializeField, Range(0f, 0.5f)] float m_PunchAmount = 0.08f;
        [SerializeField, Min(0.01f)] float m_PunchDuration = 0.18f;

        [Header("Hit-stop, stagger and knockback")]
        [SerializeField, Min(0f), Tooltip("Animator freeze on impact, in seconds.")]
        float m_HitStopDuration = 0.06f;
        [SerializeField, Min(0f)] float m_StaggerDuration = 0.4f;
        [SerializeField, Min(0f), Tooltip("Metres pushed away from the player when the stagger lands.")]
        float m_KnockbackDistance = 0.3f;
        [SerializeField, Min(0.01f)] float m_KnockbackDuration = 0.12f;

        readonly List<FlashSlot> m_Slots = new List<FlashSlot>();
        IHealthSource m_Health;
        IStaggerable m_Staggerable;
        NavMeshAgent m_Agent;
        Animator m_Animator;
        MaterialPropertyBlock m_Block;
        Vector3 m_VisualScale;
        float m_AnimatorSpeed = 1f;
        bool m_Flashing;
        bool m_HitStopped;
        Coroutine m_Reaction;

        void Awake()
        {
            m_Health = GetComponent<IHealthSource>();
            m_Staggerable = GetComponent<IStaggerable>();
            m_Agent = GetComponentInChildren<NavMeshAgent>();
            m_Animator = GetComponentInChildren<Animator>();
            if (m_Visual == null && m_Animator != null && m_Animator.transform != transform)
                m_Visual = m_Animator.transform;
            if (m_Visual != null)
                m_VisualScale = m_Visual.localScale;
            if (m_Animator != null)
                m_AnimatorSpeed = m_Animator.speed;
            m_Block = new MaterialPropertyBlock();
            CacheFlashSlots();

            if (m_Health == null)
                Debug.LogWarning($"[HitReaction] {name} has no IHealthSource (EnemyAI, BossAI or DamageableTarget).", this);
        }

        void OnEnable()
        {
            if (m_Health != null)
                m_Health.DamageTaken += React;
        }

        void OnDisable()
        {
            if (m_Health != null)
                m_Health.DamageTaken -= React;
            StopReaction();
        }

        void CacheFlashSlots()
        {
            m_Slots.Clear();
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                // Only the body: not the boss nameplate's text, health bars or particles.
                if (!(renderer is SkinnedMeshRenderer || renderer is MeshRenderer) ||
                    renderer.GetComponentInParent<BossNameplate>(true) != null)
                    continue;

                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null)
                        continue;

                    var slot = new FlashSlot { Renderer = renderer, MaterialIndex = i };
                    slot.HasBase = material.HasProperty(s_BaseColor);
                    if (slot.HasBase)
                        slot.Base = material.GetColor(s_BaseColor);
                    slot.HasEmission = material.HasProperty(s_EmissionColor) && material.IsKeywordEnabled("_EMISSION");
                    if (slot.HasEmission)
                        slot.Emission = material.GetColor(s_EmissionColor);
                    if (slot.HasBase || slot.HasEmission)
                        m_Slots.Add(slot);
                }
            }
        }

        void React(float damage)
        {
            if (!isActiveAndEnabled)
                return;

            StopReaction();
            bool staggered = m_Health != null && !m_Health.IsDead && m_Staggerable != null &&
                m_Staggerable.TryStagger(m_StaggerDuration);
            m_Reaction = StartCoroutine(Play(staggered ? KnockbackOffset() : Vector3.zero));
        }

        /// <summary>Away from the player's head, on the ground plane.</summary>
        Vector3 KnockbackOffset()
        {
            var camera = Camera.main;
            if (camera == null || m_KnockbackDistance <= 0f)
                return Vector3.zero;

            var away = transform.position - camera.transform.position;
            away.y = 0f;
            return away.sqrMagnitude > 0.0001f ? away.normalized * m_KnockbackDistance : Vector3.zero;
        }

        IEnumerator Play(Vector3 knockback)
        {
            SetFlash(true);
            SetHitStop(true);
            float length = Mathf.Max(m_FlashDuration, m_PunchDuration, m_HitStopDuration,
                knockback == Vector3.zero ? 0f : m_KnockbackDuration);
            float time = 0f;
            float pushed = 0f;
            while (time < length)
            {
                yield return null;
                time += Time.deltaTime;

                if (m_Flashing && time >= m_FlashDuration)
                    SetFlash(false);
                if (m_HitStopped && time >= m_HitStopDuration)
                    SetHitStop(false);
                if (m_Visual != null)
                    m_Visual.localScale = m_VisualScale * (1f + HitReactionCurve.Punch(time, m_PunchDuration, m_PunchAmount));

                if (knockback != Vector3.zero && pushed < 1f)
                {
                    float progress = HitReactionCurve.Knockback(time, m_KnockbackDuration);
                    if (m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh)
                        m_Agent.Move(knockback * (progress - pushed));
                    pushed = progress;
                }
            }

            RestoreVisuals();
            m_Reaction = null;
        }

        void StopReaction()
        {
            if (m_Reaction != null)
                StopCoroutine(m_Reaction);
            m_Reaction = null;
            RestoreVisuals();
        }

        void RestoreVisuals()
        {
            SetFlash(false);
            SetHitStop(false);
            if (m_Visual != null)
                m_Visual.localScale = m_VisualScale;
        }

        void SetFlash(bool on)
        {
            if (m_Flashing == on)
                return;

            m_Flashing = on;
            foreach (var slot in m_Slots)
            {
                if (slot.Renderer == null)
                    continue;
                m_Block.Clear();
                if (!on)
                {
                    // An empty block removes the override (no reliance on null being accepted per material index).
                    slot.Renderer.SetPropertyBlock(m_Block, slot.MaterialIndex);
                    continue;
                }

                if (slot.HasBase)
                    m_Block.SetColor(s_BaseColor, Color.Lerp(slot.Base, m_FlashColor, m_FlashTint));
                if (slot.HasEmission)
                    m_Block.SetColor(s_EmissionColor, slot.Emission + m_FlashColor * m_FlashEmission);
                slot.Renderer.SetPropertyBlock(m_Block, slot.MaterialIndex);
            }
        }

        void SetHitStop(bool on)
        {
            if (m_HitStopped == on || m_Animator == null)
                return;

            m_HitStopped = on && m_HitStopDuration > 0f;
            m_Animator.speed = m_HitStopped ? 0f : m_AnimatorSpeed;
        }
    }
}
