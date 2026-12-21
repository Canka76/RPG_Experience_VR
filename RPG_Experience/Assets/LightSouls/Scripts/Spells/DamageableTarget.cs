using System;
using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Spells
{
    /// <summary>Simple placeholder target implementing the shared IDamageable contract.</summary>
    public sealed class DamageableTarget : MonoBehaviour, LightSouls.Player.IDamageable, LightSouls.Combat.IHealthSource
    {
        [SerializeField, Min(0.01f)] private float maxHealth = 50f;
        [SerializeField] private bool destroyOnDeath = true;
        [SerializeField] private UnityEvent onDied = new UnityEvent();

        public bool IsDead { get; private set; }
        public float CurrentHealth { get; private set; }
        public float MaxHealth => maxHealth;
        public event Action Damaged;

        /// <summary>Raised after every hit that removed health, with the amount removed (the killing hit too).</summary>
        public event Action<float> DamageTaken;

        public UnityEvent Died
        {
            get
            {
                if (onDied == null)
                    onDied = new UnityEvent();
                return onDied;
            }
        }

        private void Awake()
        {
            CurrentHealth = maxHealth;
        }

        public float TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f)
                return 0f;

            float applied = Mathf.Min(amount, CurrentHealth);
            CurrentHealth -= applied;
            if (CurrentHealth <= 0f)
                Die();

            Damaged?.Invoke();
            if (applied > 0f)
                DamageTaken?.Invoke(applied);
            return applied;
        }

        public void ResetHealth()
        {
            IsDead = false;
            CurrentHealth = maxHealth;
        }

        private void Die()
        {
            if (IsDead)
                return;

            IsDead = true;
            Died.Invoke();
            if (destroyOnDeath)
                Destroy(gameObject);
        }
    }
}
