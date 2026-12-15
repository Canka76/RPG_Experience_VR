using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace LightSouls.Combat
{
    /// <summary>Hybrid boss controller with melee, ranged, telegraph, phase, and IDamageable hooks.</summary>
    public sealed class BossAI : MonoBehaviour, LightSouls.Player.IDamageable
    {
        public enum BossPhase { PhaseOne, PhaseTwo, Dead }
        private enum AttackType { Melee, Ranged }

        [Header("References")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private MonoBehaviour playerDamageableComponent;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Transform projectileSpawnPoint;
        [SerializeField] private BossProjectile rangedProjectilePrefab;

        [Header("Health and phases")]
        [SerializeField, Min(0.01f)] private float maxHealth = 200f;
        [SerializeField, Range(0.05f, 0.95f)] private float phaseTwoHealthThreshold = 0.5f;
        [SerializeField, Min(0f)] private float phaseTwoCooldownMultiplier = 0.7f;
        [SerializeField] private bool destroyOnDeath;

        [Header("Melee attack")]
        [SerializeField, Min(0f)] private float meleeRange = 2f;
        [SerializeField, Min(0f)] private float meleeDamage = 20f;
        [SerializeField, Min(0f)] private float meleeCooldown = 2f;

        [Header("Ranged attack")]
        [SerializeField, Min(0f)] private float rangedRange = 12f;
        [SerializeField, Min(0f)] private float rangedDamage = 12f;
        [SerializeField, Min(0f)] private float rangedSpeed = 10f;
        [SerializeField, Min(0f)] private float rangedCooldown = 3f;

        [Header("Telegraph")]
        [SerializeField, Min(0f)] private float telegraphDuration = 0.35f;
        [SerializeField, Min(0f)] private float phaseTwoTelegraphMultiplier = 0.75f;
        [SerializeField] private UnityEvent onTelegraph = new UnityEvent();
        [SerializeField] private UnityEvent onMeleeAttack = new UnityEvent();
        [SerializeField] private UnityEvent onRangedAttack = new UnityEvent();
        [SerializeField] private UnityEvent onPhaseChanged = new UnityEvent();
        [SerializeField] private UnityEvent onDied = new UnityEvent();

        private float currentHealth;
        private float nextAttackTime;
        private bool useMeleeNext = true;
        private Coroutine attackRoutine;
        private BossPhase phase;
        private bool isDead;

        public BossPhase Phase => phase;
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public UnityEvent TelegraphStarted => onTelegraph;
        public UnityEvent Died => onDied;

        private void Awake()
        {
            if (agent == null)
                agent = GetComponentInChildren<NavMeshAgent>();
            if (onTelegraph == null) onTelegraph = new UnityEvent();
            if (onMeleeAttack == null) onMeleeAttack = new UnityEvent();
            if (onRangedAttack == null) onRangedAttack = new UnityEvent();
            if (onPhaseChanged == null) onPhaseChanged = new UnityEvent();
            if (onDied == null) onDied = new UnityEvent();

            currentHealth = maxHealth;
            phase = BossPhase.PhaseOne;
        }

        private void Update()
        {
            if (isDead || attackRoutine != null)
                return;

            if (!TryResolvePlayer(out Transform target, out LightSouls.Player.IDamageable damageable))
            {
                StopMoving();
                return;
            }

            float distance = Vector3.Distance(transform.position, target.position);
            if (distance > rangedRange)
            {
                MoveTowards(target.position);
                return;
            }

            StopMoving();
            FaceTarget(target.position);
            if (Time.time < nextAttackTime)
                return;

            AttackType attack = ChooseAttack(distance);
            attackRoutine = StartCoroutine(AttackAfterTelegraph(attack, target, damageable));
        }

        public float TakeDamage(float amount)
        {
            if (isDead || amount <= 0f)
                return 0f;

            float applied = Mathf.Min(amount, currentHealth);
            currentHealth -= applied;
            UpdatePhase();
            if (currentHealth <= 0f)
                Die();

            return applied;
        }

        private AttackType ChooseAttack(float distance)
        {
            if (distance <= meleeRange && rangedProjectilePrefab == null)
                return AttackType.Melee;
            if (distance <= meleeRange && useMeleeNext)
                return AttackType.Melee;

            return AttackType.Ranged;
        }

        private IEnumerator AttackAfterTelegraph(AttackType attack, Transform target, LightSouls.Player.IDamageable damageable)
        {
            onTelegraph.Invoke();
            float duration = telegraphDuration;
            if (phase == BossPhase.PhaseTwo)
                duration *= phaseTwoTelegraphMultiplier;
            if (duration > 0f)
                yield return new WaitForSeconds(duration);

            attackRoutine = null;
            if (isDead || target == null || damageable == null || damageable.IsDead)
                yield break;

            float distance = Vector3.Distance(transform.position, target.position);
            if (attack == AttackType.Melee && distance <= meleeRange)
            {
                damageable.TakeDamage(meleeDamage);
                onMeleeAttack.Invoke();
                nextAttackTime = Time.time + GetCooldown(meleeCooldown);
            }
            else if (attack == AttackType.Ranged && distance <= rangedRange)
            {
                LaunchRangedProjectile(target.position);
                onRangedAttack.Invoke();
                nextAttackTime = Time.time + GetCooldown(rangedCooldown);
            }

            useMeleeNext = !useMeleeNext;
        }

        private void LaunchRangedProjectile(Vector3 targetPosition)
        {
            if (rangedProjectilePrefab == null || projectileSpawnPoint == null)
                return;

            Vector3 direction = targetPosition - projectileSpawnPoint.position;
            if (direction.sqrMagnitude <= Mathf.Epsilon)
                return;

            BossProjectile projectile = Instantiate(
                rangedProjectilePrefab,
                projectileSpawnPoint.position,
                Quaternion.LookRotation(direction.normalized));
            projectile.Launch(direction.normalized, rangedSpeed, rangedDamage);
        }

        private void UpdatePhase()
        {
            if (phase != BossPhase.PhaseOne || currentHealth / maxHealth > phaseTwoHealthThreshold)
                return;

            phase = BossPhase.PhaseTwo;
            onPhaseChanged.Invoke();
        }

        private float GetCooldown(float baseCooldown)
        {
            return phase == BossPhase.PhaseTwo
                ? baseCooldown * phaseTwoCooldownMultiplier
                : baseCooldown;
        }

        private bool TryResolvePlayer(out Transform target, out LightSouls.Player.IDamageable damageable)
        {
            target = playerTarget;
            damageable = playerDamageableComponent as LightSouls.Player.IDamageable;
            if (target == null && playerDamageableComponent != null)
                target = playerDamageableComponent.transform;

            if (damageable == null && target != null)
            {
                foreach (MonoBehaviour component in target.GetComponentsInParent<MonoBehaviour>())
                {
                    damageable = component as LightSouls.Player.IDamageable;
                    if (damageable != null)
                        break;
                }
            }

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

        private void Die()
        {
            if (isDead)
                return;

            isDead = true;
            phase = BossPhase.Dead;
            if (attackRoutine != null)
                StopCoroutine(attackRoutine);
            attackRoutine = null;
            StopMoving();
            onDied.Invoke();
            if (destroyOnDeath)
                Destroy(gameObject);
        }
    }
}
