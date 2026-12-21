using System;
using LightSouls.Audio;
using UnityEngine;

namespace LightSouls.Spells
{
    /// <summary>The staff's special move: a valid rune (inverted triangle) launches the big, exploding fireball after an optional mana check, with the cast sound at the spawn point.</summary>
    public sealed class FireballSpellCaster : MonoBehaviour
    {
        public enum CastResult { Launched, RejectedRune, InsufficientMana }

        public event Action<CastResult> CastResolved;

        [Tooltip("Recognizer whose RuneAccepted event starts the cast.")]
        [SerializeField] private UnistrokeRuneRecognizer recognizer;
        [Tooltip("Projectile prefab or simple cube/capsule carrying FireballProjectile.")]
        [SerializeField] private FireballProjectile projectilePrefab;
        [Tooltip("Spawn position and forward direction for the projectile, usually the wand tip.")]
        [SerializeField] private Transform spawnPoint;
        [Tooltip("Optional component implementing IManaUser. Leave empty for placeholder testing without a mana gate.")]
        [SerializeField] private MonoBehaviour manaUserComponent;
        [SerializeField] private bool usePlayerMana;
        [SerializeField, Min(0f)] private float manaCost = 10f;
        [SerializeField] private SfxCue castCue = SfxCue.FireballCast;

        private Collider[] ownColliders;

        private void Awake()
        {
            if (recognizer == null)
                recognizer = GetComponent<UnistrokeRuneRecognizer>();
            ownColliders = GetComponentsInChildren<Collider>(true);
        }

        private void OnEnable()
        {
            if (recognizer != null)
            {
                recognizer.RuneAccepted += HandleRuneAccepted;
                recognizer.RuneRejected += HandleRuneRejected;
            }
        }

        private void OnDisable()
        {
            if (recognizer != null)
            {
                recognizer.RuneAccepted -= HandleRuneAccepted;
                recognizer.RuneRejected -= HandleRuneRejected;
            }
        }

        private void HandleRuneRejected(float similarity) => CastResolved?.Invoke(CastResult.RejectedRune);

        private void HandleRuneAccepted(float similarity)
        {
            if (projectilePrefab == null || spawnPoint == null)
                return;

            Vector3 direction = spawnPoint.forward;
            if (direction.sqrMagnitude <= Mathf.Epsilon)
                return;

            if (!TrySpendMana())
            {
                CastResolved?.Invoke(CastResult.InsufficientMana);
                return;
            }

            FireballProjectile projectile = Instantiate(
                projectilePrefab,
                spawnPoint.position,
                Quaternion.LookRotation(direction.normalized));
            IgnoreOwnColliders(projectile);
            projectile.Launch(direction.normalized);
            SfxPlayer.Play(castCue, spawnPoint.position);
            CastResolved?.Invoke(CastResult.Launched);
        }

        /// <summary>The fireball starts at the tip, touching the staff's own collider: it must not burst on its own staff.</summary>
        private void IgnoreOwnColliders(FireballProjectile projectile)
        {
            if (ownColliders == null)
                return;
            foreach (Collider fireball in projectile.GetComponentsInChildren<Collider>())
            {
                foreach (Collider own in ownColliders)
                {
                    if (own != null)
                        Physics.IgnoreCollision(fireball, own, true);
                }
            }
        }

        private bool TrySpendMana()
        {
            if (manaCost <= 0f)
                return true;
            if (usePlayerMana)
                return LightSouls.Player.PlayerStats.Instance != null &&
                    LightSouls.Player.PlayerStats.Instance.TrySpendMana(manaCost);
            if (manaUserComponent == null)
                return true;

            LightSouls.Player.IManaUser manaUser = manaUserComponent as LightSouls.Player.IManaUser;
            if (manaUser == null)
                return false;

            return manaUser.TrySpendMana(manaCost);
        }
    }
}
