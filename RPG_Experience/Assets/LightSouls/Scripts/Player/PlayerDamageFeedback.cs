using UnityEngine;

namespace LightSouls.Player
{
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class PlayerDamageFeedback : MonoBehaviour
    {
        PlayerStats m_Player;
        AudioSource m_Sound;

        void Awake() => m_Sound = GetComponent<AudioSource>();

        void OnEnable()
        {
            m_Player = GetComponentInParent<PlayerStats>();
            if (m_Player != null)
                m_Player.Damaged.AddListener(PlayDamageCue);
        }

        void OnDisable()
        {
            if (m_Player != null)
                m_Player.Damaged.RemoveListener(PlayDamageCue);
        }

        void PlayDamageCue(float amount) => m_Sound.Play();
    }
}
