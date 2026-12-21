using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace LightSouls.Combat
{
    /// <summary>Hybrid boss controller with melee, ranged, telegraph, phase, and IDamageable hooks.</summary>
    public sealed class BossAI : MonoBehaviour, LightSouls.Player.IDamageable, IEnemyHealth
    {
        public enum BossPhase { PhaseOne, PhaseTwo, Dead }
        private enum AttackType { Melee, Ranged }

        [Header("References")]
        [Tooltip("Optional player/root target. If empty, PlayerStats is searched at runtime.")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private MonoBehaviour playerDamageableComponent;
        [Tooltip("Optional agent; it can live on this object or a child.")]
        [SerializeField] private NavMeshAgent agent;
        [Tooltip("Child transform used as the ranged projectile spawn point and aim origin.")]
        [SerializeField] private Transform projectileSpawnPoint;
        [Tooltip("Ranged projectile prefab carrying BossProjectile.")]
        [SerializeField] private BossProjectile rangedProjectilePrefab;
        [Tooltip("Optional visual Animator. Missing animators or parameters are ignored safely.")]
        [SerializeField] private Animator animator;
        [SerializeField] private string movingBool = "IsMoving";
        [SerializeField] private string meleeAttackTrigger = "MeleeAttack";
        [SerializeField] private string rangedAttackTrigger = "RangedAttack";
        [SerializeField] private string deathTrigger = "Die";
        [Tooltip("Trigger of the hit-reaction state; skipped when the controller has no such parameter.")]
        [SerializeField] private string hitTrigger = "Hit";
        [Tooltip("A boss flinches visibly at most this often, and never in the middle of an attack.")]
        [SerializeField, Min(0f)] private float hitReactionInterval = 1.2f;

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
        private int movingBoolHash;
        private int meleeAttackTriggerHash;
        private int rangedAttackTriggerHash;
        private int deathTriggerHash;
        private int hitTriggerHash;
        private bool hasHitTrigger;
        private float nextHitReactionTime;
        private bool hasMovingBool;
        private bool hasMeleeAttackTrigger;
        private bool hasRangedAttackTrigger;
        private bool hasDeathTrigger;

        public BossPhase Phase => phase;
        public bool IsDead => isDead;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public UnityEvent TelegraphStarted => onTelegraph;
        public UnityEvent Died => onDied;
        public event Action<float> Damaged;

        private void Awake()
        {
            if (agent == null)
                agent = GetComponentInChildren<NavMeshAgent>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (onTelegraph == null) onTelegraph = new UnityEvent();
            if (onMeleeAttack == null) onMeleeAttack = new UnityEvent();
            if (onRangedAttack == null) onRangedAttack = new UnityEvent();
            if (onPhaseChanged == null) onPhaseChanged = new UnityEvent();
            if (onDied == null) onDied = new UnityEvent();

            currentHealth = maxHealth;
            phase = BossPhase.PhaseOne;
            CacheAnimatorParameters();

            var feedback = GetComponent<EnemyHitFeedback>();
            if (feedback == null)
            {
                feedback = gameObject.AddComponent<EnemyHitFeedback>();
                feedback.ConfigureForBoss();
            }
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
            {
                Die();
            }
            else if (attackRoutine == null && Time.time >= nextHitReactionTime)
            {
                nextHitReactionTime = Time.time + hitReactionInterval;
                TriggerAnimation(hitTriggerHash, hasHitTrigger);
            }

            Damaged?.Invoke(applied);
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
                TriggerAnimation(meleeAttackTriggerHash, hasMeleeAttackTrigger);
                damageable.TakeDamage(meleeDamage);
                onMeleeAttack.Invoke();
                nextAttackTime = Time.time + GetCooldown(meleeCooldown);
            }
            else if (attack == AttackType.Ranged && distance <= rangedRange)
            {
                TriggerAnimation(rangedAttackTriggerHash, hasRangedAttackTrigger);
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
            meleeAttackTriggerHash = string.IsNullOrEmpty(meleeAttackTrigger) ? 0 : Animator.StringToHash(meleeAttackTrigger);
            rangedAttackTriggerHash = string.IsNullOrEmpty(rangedAttackTrigger) ? 0 : Animator.StringToHash(rangedAttackTrigger);
            deathTriggerHash = string.IsNullOrEmpty(deathTrigger) ? 0 : Animator.StringToHash(deathTrigger);
            hasMovingBool = HasAnimatorParameter(movingBoolHash, AnimatorControllerParameterType.Bool);
            hasMeleeAttackTrigger = HasAnimatorParameter(meleeAttackTriggerHash, AnimatorControllerParameterType.Trigger);
            hasRangedAttackTrigger = HasAnimatorParameter(rangedAttackTriggerHash, AnimatorControllerParameterType.Trigger);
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
