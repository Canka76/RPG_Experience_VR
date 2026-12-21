using System.Collections;
using UnityEngine;

namespace LightSouls.Spells
{
    [DisallowMultipleComponent, RequireComponent(typeof(DamageableTarget))]
    public sealed class TrainingTarget : MonoBehaviour
    {
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] Renderer m_TargetFace;
        [SerializeField, Min(0.1f)] float m_FlashDuration = 0.45f;

        DamageableTarget m_Target;
        MaterialPropertyBlock m_HitProperties;
        Coroutine m_Flash;

        void Awake()
        {
            m_Target = GetComponent<DamageableTarget>();
            m_HitProperties = new MaterialPropertyBlock();
            m_HitProperties.SetColor(s_BaseColor, new Color(0.15f, 0.95f, 0.48f));
        }

        void OnEnable() => m_Target.Damaged += ShowHit;

        void OnDisable()
        {
            m_Target.Damaged -= ShowHit;
            if (m_Flash != null)
                StopCoroutine(m_Flash);
            RestoreTarget();
        }

        void ShowHit()
        {
            if (m_Flash != null)
                StopCoroutine(m_Flash);
            if (m_TargetFace != null)
                m_TargetFace.SetPropertyBlock(m_HitProperties);
            m_Flash = StartCoroutine(RecoverAfterHit());
        }

        IEnumerator RecoverAfterHit()
        {
            yield return new WaitForSecondsRealtime(m_FlashDuration);
            RestoreTarget();
        }

        void RestoreTarget()
        {
            if (m_TargetFace != null)
                m_TargetFace.SetPropertyBlock(null);
            if (m_Target.IsDead)
                m_Target.ResetHealth();
            m_Flash = null;
        }
    }
}
