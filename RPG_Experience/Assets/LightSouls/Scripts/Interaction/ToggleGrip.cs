using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Interaction
{
    /// <summary>
    /// Press grip to take the sword or the staff, press it again to let go: holding a weapon must not need the grip held
    /// down. Only the quest weapons work this way, so potions, levers and the rest still follow the hand's normal
    /// hold-to-grab. While a hand holds a weapon its select input is switched to <see cref="XRBaseInputInteractor.InputTriggerType.Toggle"/>;
    /// once the hand is empty and the grip is up again (so the press that let go cannot grab again) its own mode returns.
    /// Added to the hand on demand by <see cref="QuestGearPickup"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ToggleGrip : MonoBehaviour
    {
        XRBaseInputInteractor m_Hand;
        XRBaseInputInteractor.InputTriggerType m_Own;
        bool m_Engaged;

        /// <summary>From now on <paramref name="hand"/> keeps what it holds until its grip is pressed again.</summary>
        public static void Engage(XRBaseInputInteractor hand)
        {
            if (hand == null)
                return;
            if (!hand.TryGetComponent<ToggleGrip>(out var grip))
                grip = hand.gameObject.AddComponent<ToggleGrip>();
            grip.m_Hand = hand;
            if (grip.m_Engaged || hand.selectActionTrigger == XRBaseInputInteractor.InputTriggerType.Toggle)
                return;
            grip.m_Own = hand.selectActionTrigger;
            grip.m_Engaged = true;
            // The selection has already begun, so the toggle starts "on": letting go of the button keeps the weapon.
            hand.selectActionTrigger = XRBaseInputInteractor.InputTriggerType.Toggle;
        }

        void Update()
        {
            if (!m_Engaged || m_Hand == null || m_Hand.hasSelection)
                return;
            if (m_Hand.selectInput != null && m_Hand.selectInput.ReadIsPerformed())
                return;   // still pressing the grip that let go: wait, or the normal mode would grab again at once
            Restore();
        }

        void OnDisable() => Restore();

        void Restore()
        {
            if (!m_Engaged)
                return;
            m_Engaged = false;
            if (m_Hand != null)
                m_Hand.selectActionTrigger = m_Own;
        }
    }
}
