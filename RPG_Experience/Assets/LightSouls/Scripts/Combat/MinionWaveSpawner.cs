using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace LightSouls.Combat
{
    /// <summary>
    /// Minions – Spawns LoL-style minion waves: a front row of melee minions and a back row of
    /// ranged ones, facing the spawner's forward, snapped onto the NavMesh. Dead minions are
    /// removed after their death animation.
    /// </summary>
    public sealed class MinionWaveSpawner : MonoBehaviour
    {
        [SerializeField] GameObject m_MeleePrefab;
        [SerializeField] GameObject m_RangedPrefab;
        [SerializeField, Min(0)] int m_MeleeCount = 3;
        [SerializeField, Min(0)] int m_RangedCount = 3;
        [Tooltip("Side distance between minions in a row (m).")]
        [SerializeField, Min(0.1f)] float m_Spacing = 1.2f;
        [Tooltip("Distance of the ranged row behind the melee row (m).")]
        [SerializeField, Min(0f)] float m_RowDepth = 1.5f;
        [Tooltip("Seconds between waves. 0 spawns a single wave.")]
        [SerializeField, Min(0f)] float m_WaveInterval = 30f;
        [SerializeField] bool m_SpawnOnEnable = true;
        [Tooltip("Seconds a dead minion stays for its death animation.")]
        [SerializeField, Min(0f)] float m_CorpseLifetime = 3f;
        [Tooltip("How far a spawn point may move to reach the NavMesh (m).")]
        [SerializeField, Min(0f)] float m_NavMeshSnapDistance = 2f;

        Coroutine m_WaveRoutine;

        /// <summary>Raised for every minion spawned.</summary>
        public event Action<GameObject> MinionSpawned;

        void OnEnable()
        {
            if (m_SpawnOnEnable)
                m_WaveRoutine = StartCoroutine(WaveLoop());
        }

        void OnDisable()
        {
            if (m_WaveRoutine != null)
                StopCoroutine(m_WaveRoutine);
            m_WaveRoutine = null;
        }

        IEnumerator WaveLoop()
        {
            while (true)
            {
                SpawnWave();
                if (m_WaveInterval <= 0f)
                    yield break;
                yield return new WaitForSeconds(m_WaveInterval);
            }
        }

        public void SpawnWave()
        {
            SpawnRow(m_MeleePrefab, m_MeleeCount, 0f);
            SpawnRow(m_RangedPrefab, m_RangedCount, -m_RowDepth);
        }

        void SpawnRow(GameObject prefab, int count, float depth)
        {
            if (prefab == null)
                return;

            foreach (float offset in MinionFormation.RowOffsets(count, m_Spacing))
            {
                Vector3 position = transform.TransformPoint(new Vector3(offset, 0f, depth));
                if (NavMesh.SamplePosition(position, out NavMeshHit hit, m_NavMeshSnapDistance, NavMesh.AllAreas))
                    position = hit.position;

                GameObject minion = Instantiate(prefab, position, transform.rotation);
                if (m_CorpseLifetime > 0f && minion.TryGetComponent(out EnemyAI enemy))
                    enemy.Died.AddListener(() => Destroy(minion, m_CorpseLifetime));
                MinionSpawned?.Invoke(minion);
            }
        }
    }
}
