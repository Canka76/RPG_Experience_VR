using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace LightSouls.Combat
{
    /// <summary>Placeholder enemy state machine with NavMesh movement and IDamageable combat hooks.</summary>
    public sealed class EnemyAI : MonoBehaviour, LightSouls.Player.IDamageable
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
        [Tooltip("Optional player transform. If empty, PlayerStats is searched at runtime.")]
        [SerializeField] private Transform playerTarget;
        [Tooltip("Optional component implementing IDamageable, usually Can's PlayerStats.")]
        [SerializeField] private MonoBehaviour playerDamageableComponent;
        [SerializeField] private NavMeshAgent agent;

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

        private float currentHealth;
        private float nextAttackTime;
        private bool isDead;

        public EnemyState State { get; private set; }
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public UnityEvent AttackPerformed => onAttack;
        public UnityEvent Died => onDied;

        private void Awake()
        {
            if (agent == null)
                agent = GetComponentInChildren<NavMeshAgent>();

            if (onAttack == null)
                onAttack = new UnityEvent();
            if (onDied == null)
                onDied = new UnityEvent();

            currentHealth = maxHealth;
            State = EnemyState.Idle;
        }

        private void Update()
        {
            if (isDead)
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
                Die();

            return applied;
        }

        public void ResetHealth()
        {
            isDead = false;
            currentHealth = maxHealth;
            nextAttackTime = 0f;
            State = EnemyState.Idle;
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
        }

        private void StopMoving()
        {
            if (agent == null || !agent.isOnNavMesh)
                return;

            agent.isStopped = true;
            agent.ResetPath();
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
            onDied.Invoke();
            if (destroyOnDeath)
                Destroy(gameObject);
        }
    }
}
