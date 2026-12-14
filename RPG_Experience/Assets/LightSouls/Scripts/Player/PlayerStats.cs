using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Player
{
    /// <summary>
    /// K9.1 – The player's health and mana pool. Lives on the XR Origin root.
    /// <list type="bullet">
    /// <item>Potions (K5) depend on <see cref="IHealable"/> / <see cref="IManaUser"/>.</item>
    /// <item>Enemy attacks (K9 – Can) depend on <see cref="IDamageable"/>.</item>
    /// <item>UI listens to <see cref="HealthChanged"/> / <see cref="ManaChanged"/>.</item>
    /// <item>The death / restart flow (K9 – Can) listens to <see cref="Died"/> and calls <see cref="Revive"/>.</item>
    /// </list>
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerStats : MonoBehaviour, IDamageable, IHealable, IManaUser
    {
        [System.Serializable]
        public class StatChangedEvent : UnityEvent<float, float> { } // (current, max)

        [SerializeField] ResourcePool m_Health = new ResourcePool(100f, 100f);
        [SerializeField] ResourcePool m_Mana = new ResourcePool(100f, 100f);

        [Header("Events")]
        [SerializeField] StatChangedEvent m_HealthChanged = new StatChangedEvent();
        [SerializeField] StatChangedEvent m_ManaChanged = new StatChangedEvent();
        [SerializeField] UnityEvent<float> m_Damaged = new UnityEvent<float>();
        [SerializeField] UnityEvent m_Died = new UnityEvent();

        /// <summary>The active player. Set in Awake; null when no player exists.</summary>
        public static PlayerStats Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        public float Health => m_Health.Current;
        public float MaxHealth => m_Health.Max;
        public float HealthNormalized => m_Health.Normalized;

        public float Mana => m_Mana.Current;
        public float MaxMana => m_Mana.Max;
        public float ManaNormalized => m_Mana.Normalized;

        public bool IsDead { get; private set; }

        public StatChangedEvent HealthChanged => m_HealthChanged;
        public StatChangedEvent ManaChanged => m_ManaChanged;

        /// <summary>Raised with the damage actually applied.</summary>
        public UnityEvent<float> Damaged => m_Damaged;

        public UnityEvent Died => m_Died;

        void Awake()
        {
            if (Instance != null && Instance != this)
                Debug.LogWarning($"[PlayerStats] Multiple players found ({Instance.name}, {name}); using the newest.", this);

            Instance = this;
            IsDead = m_Health.IsEmpty;
        }

        void OnEnable()
        {
            m_Health.Changed += RaiseHealthChanged;
            m_Mana.Changed += RaiseManaChanged;
        }

        void OnDisable()
        {
            m_Health.Changed -= RaiseHealthChanged;
            m_Mana.Changed -= RaiseManaChanged;
        }

        void Start()
        {
            // Lets UI that subscribed in Awake/OnEnable draw the starting values.
            m_Health.NotifyChanged();
            m_Mana.NotifyChanged();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>Sets all values at once (tests, scene transitions, save data).</summary>
        public void Configure(float maxHealth, float maxMana, float health, float mana)
        {
            m_Health.Set(maxHealth, health);
            m_Mana.Set(maxMana, mana);
            IsDead = m_Health.IsEmpty;
        }

        public float TakeDamage(float amount)
        {
            if (IsDead)
                return 0f;

            var applied = m_Health.Remove(amount);
            if (applied > 0f)
                m_Damaged.Invoke(applied);

            if (applied > 0f && m_Health.IsEmpty)
                Die();

            return applied;
        }

        public float Heal(float amount) => IsDead ? 0f : m_Health.Add(amount);

        public float RestoreMana(float amount) => IsDead ? 0f : m_Mana.Add(amount);

        public bool TrySpendMana(float amount) => !IsDead && m_Mana.TrySpend(amount);

        /// <summary>Brings the player back with full health and mana (used by the restart flow).</summary>
        public void Revive()
        {
            IsDead = false;
            m_Health.Fill();
            m_Mana.Fill();
        }

        void Die()
        {
            IsDead = true;
            m_Died.Invoke();
        }

        void RaiseHealthChanged(float current, float max) => m_HealthChanged.Invoke(current, max);

        void RaiseManaChanged(float current, float max) => m_ManaChanged.Invoke(current, max);
    }
}
