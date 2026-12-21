using LightSouls.Audio;
using UnityEngine;

namespace LightSouls.Player
{
    /// <summary>
    /// Plays the hurt sound in the player's head whenever <see cref="PlayerStats"/> loses health. Lives on the player
    /// rig (on or under the PlayerStats object); the sound goes through <see cref="SfxPlayer"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDamageFeedback : MonoBehaviour
    {
        [SerializeField] SfxCue m_HurtCue = SfxCue.PlayerHurt;

        PlayerStats m_Player;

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

        void PlayDamageCue(float amount)
        {
            var head = Camera.main;
            SfxPlayer.Play(m_HurtCue, head != null ? head.transform.position : transform.position);
        }
    }
}
