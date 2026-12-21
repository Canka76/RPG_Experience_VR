using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace LightSouls.Combat
{
    /// <summary>
    /// Placeholder enemy state machine with NavMesh movement and IDamageable combat hooks.
    /// An optional <see cref="IEnemyAttack"/> on the same object replaces the direct melee hit.
    /// </summary>
    public sealed class EnemyAI : MonoBehaviour, LightSouls.Player.IDamageable, IEnemyHealth
    {
        public enum EnemyState
        {
            Idle,
            Detecting,
            Chasing,
            Attacking,
            AttackCooldown,
            Dead
        }

        [Header("References")]
        [Tooltip("Optional player/root target. If empty, PlayerStats is searched at runtime.")]
        [SerializeField] private Transform playerTarget;
        [Tooltip("Optional component implementing IDamageable, usually Can's PlayerStats.")]
        [SerializeField] private MonoBehaviour playerDamageableComponent;
        [Tooltip("Optional agent; it can live on this object or a child.")]
        [SerializeField] private NavMeshAgent agent;
        [Tooltip("Optional visual Animator. Missing animators or parameters are ignored safely.")]
        [SerializeField] private Animator animator;
        [SerializeField] private string movingBool = "IsMoving";
        [SerializeField] private string attackTrigger = "Attack";
        [SerializeField] private string deathTrigger = "Die";
        [Tooltip("Trigger of the hit-reaction state; skipped when the controller has no such parameter.")]
        [SerializeField] private string hitTrigger = "Hit";

        [Header("Hit reaction")]
        [Tooltip("Seconds the enemy stops moving and attacking after a hit that does not kill it.")]
        [SerializeField, Min(0f)] private float hitStagger = 0.35f;

        [Header("Detection and attack")]
        [SerializeField, Min(0f)] private float detectionRange = 8f;
        [SerializeField, Min(0f)] private float attackRange = 1.5f;
        [SerializeField, Min(0f)] private float attackCooldown = 1.5f;
        [SerializeField, Min(0f)] private float attackDamage = 10f;

        [Header("Health and events")]
        [SerializeField, Min(0.01f)] private float maxHealth = 50f;
        [SerializeField] private bool destroyOnDeath;
        [SerializeField] private UnityEvent onAttack = new UnityEvent();
        [SerializeField] private UnityEvent onDied = new UnityEvent();

        private IEnemyAttack attackBehaviour;
        private float currentHealth;
        private float nextAttackTime;
        private bool isDead;
        private int movingBoolHash;
        private int attackTriggerHash;
        private int deathTriggerHash;
        private int hitTriggerHash;
        private bool hasHitTrigger;
        private float staggerUntil;
        private bool hasMovingBool;
        private bool hasAttackTrigger;
        private bool hasDeathTrigger;

        public EnemyState State { get; private set; }
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public UnityEvent AttackPerformed => onAttack;
        public UnityEvent Died => onDied;
        public event Action<float> Damaged;

        private void Awake()
        {
            if (agent == null)
                agent = GetComponentInChildren<NavMeshAgent>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            attackBehaviour = GetComponent<IEnemyAttack>();

            if (onAttack == null)
                onAttack = new UnityEvent();
            if (onDied == null)
                onDied = new UnityEvent();

            currentHealth = maxHealth;
            State = EnemyState.Idle;
            CacheAnimatorParameters();

            if (GetComponent<EnemyHitFeedback>() == null)
                gameObject.AddComponent<EnemyHitFeedback>();
        }

        private void Update()
        {
            if (isDead || Time.time < staggerUntil)
                return;

            if (!TryResolvePlayer(out Transform target, out LightSouls.Player.IDamageable damageable))
            {
                SetIdle();
                return;
            }

            float distance = Vector3.Distance(transform.position, target.position);
            if (distance > detectionRange)
            {
                SetIdle();
                return;
            }

            if (distance > attackRange)
            {
                State = State == EnemyState.Idle ? EnemyState.Detecting : EnemyState.Chasing;
                MoveTowards(target.position);
                return;
            }

            StopMoving();
            FaceTarget(target.position);
            if (Time.time < nextAttackTime)
            {
                State = EnemyState.AttackCooldown;
                return;
            }

            State = EnemyState.Attacking;
            TriggerAnimation(attackTriggerHash, hasAttackTrigger);
            if (attackBehaviour != null)
                attackBehaviour.PerformAttack(target, damageable);
            else
                damageable.TakeDamage(attackDamage);
            onAttack.Invoke();
            nextAttackTime = Time.time + attackCooldown;
            State = EnemyState.AttackCooldown;
        }

        public float TakeDamage(float amount)
        {
            if (isDead || amount <= 0f)
                return 0f;

            float applied = Mathf.Min(amount, currentHealth);
            currentHealth -= applied;
            if (currentHealth <= 0f)
            {
                Die();
            }
            else
            {
                // A short stagger: the hit reaction plays and the enemy pauses before it can strike back.
                TriggerAnimation(hitTriggerHash, hasHitTrigger);
                if (hitStagger > 0f)
                {
                    staggerUntil = Time.time + hitStagger;
                    nextAttackTime = Mathf.Max(nextAttackTime, staggerUntil);
                    StopMoving();
                }
            }

            Damaged?.Invoke(applied);
            return applied;
        }

        public void ResetHealth()
        {
            isDead = false;
            currentHealth = maxHealth;
            nextAttackTime = 0f;
            staggerUntil = 0f;
            State = EnemyState.Idle;
            SetMovingAnimation(false);
            if (agent != null)
                agent.isStopped = false;
        }

        private bool TryResolvePlayer(out Transform target, out LightSouls.Player.IDamageable damageable)
        {
            target = playerTarget;
            damageable = playerDamageableComponent as LightSouls.Player.IDamageable;

            if (damageable == null && target != null)
            {
                foreach (MonoBehaviour component in target.GetComponentsInParent<MonoBehaviour>())
                {
                    damageable = component as LightSouls.Player.IDamageable;
                    if (damageable != null)
                        break;
                }
            }

            if (target == null && playerDamageableComponent != null)
                target = playerDamageableComponent.transform;

            if (target == null || damageable == null)
            {
                LightSouls.Player.PlayerStats playerStats = FindFirstObjectByType<LightSouls.Player.PlayerStats>();
                if (playerStats != null)
                {
                    target = playerStats.transform;
                    damageable = playerStats;
                }
            }

            return target != null && damageable != null && !damageable.IsDead;
        }

        private void MoveTowards(Vector3 targetPosition)
        {
            if (agent == null || !agent.isOnNavMesh)
                return;

            agent.isStopped = false;
            agent.SetDestination(targetPosition);
            SetMovingAnimation(true);
        }

        private void StopMoving()
        {
            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            SetMovingAnimation(false);
        }

        private void FaceTarget(Vector3 targetPosition)
        {
            Vector3 direction = targetPosition - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > Mathf.Epsilon)
                transform.rotation = Quaternion.LookRotation(direction.normalized);
        }

        private void SetIdle()
        {
            State = EnemyState.Idle;
            StopMoving();
        }

        private void Die()
        {
            if (isDead)
                return;

            isDead = true;
            State = EnemyState.Dead;
            StopMoving();
            if (animator != null && hasHitTrigger)
                animator.ResetTrigger(hitTriggerHash);
            TriggerAnimation(deathTriggerHash, hasDeathTrigger);
            onDied.Invoke();
            if (destroyOnDeath)
                Destroy(gameObject);
        }

        private void CacheAnimatorParameters()
        {
            if (animator == null)
                return;

            movingBoolHash = string.IsNullOrEmpty(movingBool) ? 0 : Animator.StringToHash(movingBool);
            attackTriggerHash = string.IsNullOrEmpty(attackTrigger) ? 0 : Animator.StringToHash(attackTrigger);
            deathTriggerHash = string.IsNullOrEmpty(deathTrigger) ? 0 : Animator.StringToHash(deathTrigger);
            hasMovingBool = HasAnimatorParameter(movingBoolHash, AnimatorControllerParameterType.Bool);
            hasAttackTrigger = HasAnimatorParameter(attackTriggerHash, AnimatorControllerParameterType.Trigger);
            hasDeathTrigger = HasAnimatorParameter(deathTriggerHash, AnimatorControllerParameterType.Trigger);
            hitTriggerHash = string.IsNullOrEmpty(hitTrigger) ? 0 : Animator.StringToHash(hitTrigger);
            hasHitTrigger = HasAnimatorParameter(hitTriggerHash, AnimatorControllerParameterType.Trigger);
        }

        private bool HasAnimatorParameter(int hash, AnimatorControllerParameterType type)
        {
            if (animator == null || hash == 0)
                return false;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.nameHash == hash && parameter.type == type)
                    return true;
            return false;
        }

        private void SetMovingAnimation(bool moving)
        {
            if (animator != null && hasMovingBool)
                animator.SetBool(movingBoolHash, moving);
        }

        private void TriggerAnimation(int hash, bool available)
        {
            if (animator != null && available)
                animator.SetTrigger(hash);
        }
    }
}
