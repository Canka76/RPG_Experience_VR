using LightSouls.Player;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Potions
{
    /// <summary>
    /// K5.1 – While the bottle is held, checks every frame whether it is brought to the mouth (tilted)
    /// or pressed against the chest, and consumes the <see cref="PotionBottle"/> once the pose was held
    /// long enough. Only gathers transforms and time; the decision lives in <see cref="DrinkGesture"/>
    /// and <see cref="DrinkHoldTimer"/>.
    /// </summary>
    [RequireComponent(typeof(XRBaseInteractable), typeof(PotionBottle))]
    public class PotionDrinkDetector : MonoBehaviour
    {
        [SerializeField, Tooltip("Bottle opening used for the distance check. Keep it on the root (not under 'Visual') so it survives a model swap. Empty = this transform.")]
        Transform m_Spout;

        [SerializeField, Tooltip("The player's head. Empty = Camera.main.")]
        Transform m_Head;

        [SerializeField, Tooltip("Mouth/chest zones, tilt and hold time of the drinking gesture.")]
        DrinkGestureSettings m_Gesture = new DrinkGestureSettings();

        readonly DrinkHoldTimer m_HoldTimer = new DrinkHoldTimer();

        XRBaseInteractable m_Interactable;
        PotionBottle m_Bottle;
        Transform m_CachedMainCamera;

        public DrinkGestureSettings Gesture => m_Gesture;

        /// <summary>0..1 progress of the current drinking pose (e.g. for a fill-up UI or sound).</summary>
        public float HoldProgress =>
            m_Gesture.HoldDuration > 0f ? Mathf.Clamp01(m_HoldTimer.Elapsed / m_Gesture.HoldDuration) : 0f;

        void Awake()
        {
            m_Interactable = GetComponent<XRBaseInteractable>();
            m_Bottle = GetComponent<PotionBottle>();
        }

        void OnDisable() => m_HoldTimer.Reset();

        void Update()
        {
            if (m_Bottle.IsSpent || !IsHeldByHand || !TryGetHead(out var head))
            {
                m_HoldTimer.Reset();
                return;
            }

            var headPose = new Pose(head.position, head.rotation);
            var drinking = DrinkGesture.IsDrinking(SpoutPosition, transform.up, headPose, m_Gesture);

            if (m_HoldTimer.Tick(drinking, Time.deltaTime, m_Gesture.HoldDuration))
            {
                m_HoldTimer.Reset();
                m_Bottle.Consume(ResolveDrinker(head));
            }
        }

        // Hands are input interactors; sockets (belt, shelf) also select but must never drink.
        bool IsHeldByHand => m_Interactable.firstInteractorSelecting is XRBaseInputInteractor;

        Vector3 SpoutPosition => m_Spout != null ? m_Spout.position : transform.position;

        bool TryGetHead(out Transform head)
        {
            if (m_Head != null)
            {
                head = m_Head;
                return true;
            }

            if (m_CachedMainCamera == null && Camera.main != null)
                m_CachedMainCamera = Camera.main.transform;

            head = m_CachedMainCamera;
            return head != null;
        }

        // The player owns the stats; the head's root (XR Origin) is the fallback when no PlayerStats exists.
        static GameObject ResolveDrinker(Transform head) =>
            PlayerStats.Instance != null ? PlayerStats.Instance.gameObject : head.root.gameObject;

        void OnDrawGizmosSelected()
        {
            if (!TryGetHead(out var head))
                return;

            var headPose = new Pose(head.position, head.rotation);

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(DrinkGesture.MouthPoint(headPose, m_Gesture), m_Gesture.MouthRadius);

            if (m_Gesture.ChestZoneEnabled)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(DrinkGesture.ChestPoint(headPose, m_Gesture), m_Gesture.ChestRadius);
            }

            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(SpoutPosition, 0.01f);
        }
    }
}
