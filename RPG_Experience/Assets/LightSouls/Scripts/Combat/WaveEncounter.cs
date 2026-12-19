using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Combat
{
    /// <summary>Starts waves on a clear or a timeout and completes only after every enemy death.</summary>
    [DisallowMultipleComponent]
    public sealed class WaveEncounter : MonoBehaviour
    {
        [SerializeField] EnemyAI m_EnemyPrefab;
        [SerializeField, Tooltip("Assign one distinct spawn point per enemy in the largest wave.")]
        Transform[] m_SpawnPoints;
        [SerializeField, Tooltip("Number of enemies in each wave, in order.")]
        int[] m_WaveCounts = { 1, 3, 5 };
        [SerializeField, Min(0.01f), Tooltip("Seconds before the next wave spawns, even if enemies remain.")]
        float m_WaveTimeoutSeconds = 45f;
        [SerializeField] bool m_BeginOnStart = true;
        [SerializeField] UnityEvent m_Completed = new UnityEvent();

        List<(EnemyAI Enemy, UnityAction OnDied)> m_Wolves;
        int m_WaveIndex = -1;
        int m_CurrentWaveAlive;
        int m_TotalAlive;
        bool HasNextWave => m_WaveIndex + 1 < m_WaveCounts.Length;

        public UnityEvent Completed => m_Completed;

        void Start()
        {
            if (m_BeginOnStart)
                Begin();
        }

        public void Begin()
        {
            if (m_Wolves != null || !isActiveAndEnabled)
                return;

            int largestWave = 0;
            int totalEnemies = 0;
            if (m_EnemyPrefab == null || !m_EnemyPrefab.gameObject.activeSelf ||
                m_WaveCounts == null || m_WaveCounts.Length == 0)
            {
                Debug.LogError("Wave encounter requires an active enemy prefab and at least one wave.", this);
                return;
            }

            foreach (int count in m_WaveCounts)
            {
                if (count < 1)
                {
                    Debug.LogError("Every wave must contain at least one enemy.", this);
                    return;
                }
                largestWave = Mathf.Max(largestWave, count);
                totalEnemies += count;
            }

            if (m_SpawnPoints == null || m_SpawnPoints.Length < largestWave)
            {
                Debug.LogError($"Wave encounter needs at least {largestWave} spawn points.", this);
                return;
            }
            for (int i = 0; i < largestWave; i++)
            {
                if (m_SpawnPoints[i] == null)
                {
                    Debug.LogError($"Wave encounter is missing spawn point {i + 1}.", this);
                    return;
                }
            }

            m_Wolves = new List<(EnemyAI, UnityAction)>(totalEnemies);
            SpawnNextWave();
        }

        void SpawnNextWave()
        {
            int waveIndex = ++m_WaveIndex;
            int count = m_WaveCounts[waveIndex];
            m_CurrentWaveAlive = count;
            m_TotalAlive += count;
            UnityAction onDied = () => OnEnemyDied(waveIndex);
            for (int i = 0; i < count; i++)
            {
                Transform spawn = m_SpawnPoints[i];
                EnemyAI wolf = Instantiate(m_EnemyPrefab, spawn.position, spawn.rotation, transform);
                m_Wolves.Add((wolf, onDied));
                wolf.Died.AddListener(onDied);
            }

            if (HasNextWave)
                Invoke(nameof(Advance), Mathf.Max(0.01f, m_WaveTimeoutSeconds));
        }

        void OnEnemyDied(int waveIndex)
        {
            m_TotalAlive--;
            if (waveIndex == m_WaveIndex)
                m_CurrentWaveAlive--;

            if (HasNextWave ? waveIndex != m_WaveIndex || m_CurrentWaveAlive != 0 : m_TotalAlive != 0)
                return;

            // Replace the timeout and advance after the enemy's death callbacks have returned.
            CancelInvoke(nameof(Advance));
            Invoke(nameof(Advance), 0f);
        }

        void Advance()
        {
            if (HasNextWave)
                SpawnNextWave();
            else
                m_Completed.Invoke();
        }

        void OnDestroy()
        {
            if (m_Wolves == null)
                return;

            foreach (var (enemy, onDied) in m_Wolves)
                if (enemy != null)
                    enemy.Died.RemoveListener(onDied);
        }
    }
}
