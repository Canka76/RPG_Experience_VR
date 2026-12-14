using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.3 – Presentation of drinking a potion: a droplet burst in the liquid's colour, an optional sound
    /// and a haptic pulse on the hand that held the bottle. Pure feedback – listens to
    /// <see cref="PotionBottle.Consumed"/> and changes no game state.
    /// </summary>
    [RequireComponent(typeof(PotionBottle))]
    public class PotionConsumeFeedback : MonoBehaviour
    {
        [SerializeField, Tooltip("Where the burst and sound play (the bottle opening). Empty = this transform.")]
        Transform m_EffectOrigin;

        [Header("Particles")]
        [SerializeField, Tooltip("Optional non-looping burst prefab (tinted with the liquid colour). Empty = droplet burst built in code.")]
        ParticleSystem m_BurstPrefab;

        [SerializeField, Tooltip("Optional material for the code-built burst. Empty = URP 'Particles/Unlit' created at runtime (assign one for builds so the shader is included).")]
        Material m_BurstMaterial;

        [SerializeField, Tooltip("Droplet count, speed, size and lifetime of the code-built burst.")]
        PotionBurstSettings m_Burst = new PotionBurstSettings();

        [Header("Audio")]
        [SerializeField, Tooltip("Optional drinking sound, played where the bottle was.")]
        AudioClip m_ConsumeClip;

        [SerializeField, Range(0f, 1f), Tooltip("Volume of the drinking sound.")]
        float m_Volume = 0.8f;

        [Header("Haptics")]
        [SerializeField, Range(0f, 1f), Tooltip("Vibration strength on the hand that held the bottle. 0 = off.")]
        float m_HapticAmplitude = 0.6f;

        [SerializeField, Min(0f), Tooltip("Vibration length in seconds.")]
        float m_HapticDuration = 0.15f;

        PotionBottle m_Bottle;
        XRBaseInteractable m_Interactable;
        IXRSelectInteractor m_LastHolder;
        bool m_HapticPending;

        void Awake()
        {
            m_Bottle = GetComponent<PotionBottle>();
            TryGetComponent<XRBaseInteractable>(out m_Interactable); // optional: only needed for haptics
        }

        void OnEnable()
        {
            m_Bottle.Consumed.AddListener(OnConsumed);
            if (m_Interactable != null)
                m_Interactable.selectEntered.AddListener(OnGrabbed);
        }

        void OnDisable()
        {
            m_HapticPending = false;
            m_Bottle.Consumed.RemoveListener(OnConsumed);
            if (m_Interactable != null)
                m_Interactable.selectEntered.RemoveListener(OnGrabbed);
        }

        // The pulse is sent one frame later: the bottle is force-released in LateUpdate of the consume frame,
        // and the release haptics (GrabHaptics, XRI) would otherwise replace this stronger pulse.
        void Update()
        {
            if (!m_HapticPending)
                return;

            m_HapticPending = false;
            PulseHolder();
        }

        void OnGrabbed(SelectEnterEventArgs args) => m_LastHolder = args.interactorObject;

        void OnConsumed(PotionBottle bottle)
        {
            var position = m_EffectOrigin != null ? m_EffectOrigin.position : transform.position;
            var color = bottle.Definition != null ? bottle.Definition.LiquidColor : Color.white;

            PlayParticles(position, color);
            PlaySound(position);
            m_HapticPending = true;
        }

        void PlayParticles(Vector3 position, Color color)
        {
            if (m_BurstPrefab != null)
                PotionBurstFactory.SpawnFromPrefab(m_BurstPrefab, position, color);
            else
                PotionBurstFactory.Spawn(position, color, m_Burst, m_BurstMaterial);
        }

        void PlaySound(Vector3 position)
        {
            // PlayClipAtPoint uses its own temporary AudioSource, so the sound survives the bottle being destroyed.
            if (m_ConsumeClip != null)
                AudioSource.PlayClipAtPoint(m_ConsumeClip, position, m_Volume);
        }

        void PulseHolder()
        {
            if (m_HapticAmplitude > 0f && m_HapticDuration > 0f && m_LastHolder is XRBaseInputInteractor inputInteractor)
                inputInteractor.SendHapticImpulse(m_HapticAmplitude, m_HapticDuration);
        }
    }
}
