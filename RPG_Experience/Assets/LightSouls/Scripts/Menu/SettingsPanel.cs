using LightSouls.Locomotion;
using LightSouls.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LightSouls.Menu
{
    /// <summary>
    /// Menu – The Ayarlar panel: master volume (in steps of ten percent), standing or seated. The game always turns
    /// smoothly, so a menu built with the old snap / continuous turn buttons hides them (and their "Dönüş" label).
    /// Every change goes straight to <see cref="SettingsService"/>, which saves it and applies it to the rig at once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingsPanel : MonoBehaviour
    {
        const int k_VolumeSteps = 10;

        [Header("Volume")]
        [SerializeField, Tooltip("Whole numbers from 0 to 10.")] Slider m_Volume;
        [SerializeField] TMP_Text m_VolumeValue;

        [Header("Turn")]
        [SerializeField] Button m_SnapTurn;
        [SerializeField] Button m_ContinuousTurn;

        [Header("Stance")]
        [SerializeField] Button m_Standing;
        [SerializeField] Button m_Seated;

        [Header("Look")]
        [SerializeField] Color m_SelectedColor = new Color(0.78f, 0.58f, 0.26f, 1f);
        [SerializeField] Color m_UnselectedColor = new Color(0.16f, 0.14f, 0.13f, 0.92f);

        /// <summary>Wires the controls (used by <see cref="MainMenuLayout"/> when the builder lays out the menu).</summary>
        internal void Configure(Slider volume, TMP_Text volumeValue, Button snapTurn, Button continuousTurn, Button standing, Button seated,
            Color selected, Color unselected)
        {
            m_Volume = volume;
            m_VolumeValue = volumeValue;
            m_SnapTurn = snapTurn;
            m_ContinuousTurn = continuousTurn;
            m_Standing = standing;
            m_Seated = seated;
            m_SelectedColor = selected;
            m_UnselectedColor = unselected;
        }

        void OnEnable()
        {
            if (m_Volume != null)
            {
                m_Volume.minValue = 0f;
                m_Volume.maxValue = k_VolumeSteps;
                m_Volume.wholeNumbers = true;
                m_Volume.onValueChanged.AddListener(OnVolumeChanged);
            }
            HideTurnChoice();
            Listen(m_Standing, ChooseStanding, true);
            Listen(m_Seated, ChooseSeated, true);
            Refresh(SettingsService.Current);
        }

        void OnDisable()
        {
            if (m_Volume != null)
                m_Volume.onValueChanged.RemoveListener(OnVolumeChanged);
            Listen(m_Standing, ChooseStanding, false);
            Listen(m_Seated, ChooseSeated, false);
        }

        void OnVolumeChanged(float steps) => Change(SettingsService.Current.WithMasterVolume(steps / k_VolumeSteps));

        /// <summary>The turn buttons of an older menu: gone, with the row's label.</summary>
        void HideTurnChoice()
        {
            foreach (var button in new[] { m_SnapTurn, m_ContinuousTurn })
                if (button != null)
                    button.gameObject.SetActive(false);
            var label = transform.Find("Dönüş");
            if (label != null)
                label.gameObject.SetActive(false);
            var note = transform.Find("Not");
            if (note != null && note.TryGetComponent<TMP_Text>(out var text) && text.text.Contains("Adım adım"))
                text.text = "Oturarak oynarken görüş ayakta boyuna yükseltilir.";
        }

        void ChooseStanding() => Change(SettingsService.Current.WithStance(PlayStance.Standing));

        void ChooseSeated() => Change(SettingsService.Current.WithStance(PlayStance.Seated));

        void Change(GameSettings settings)
        {
            SettingsService.Apply(settings);
            Refresh(settings);
        }

        void Refresh(GameSettings settings)
        {
            var steps = Mathf.RoundToInt(settings.MasterVolume * k_VolumeSteps);
            if (m_Volume != null)
                m_Volume.SetValueWithoutNotify(steps);
            if (m_VolumeValue != null)
                m_VolumeValue.text = $"%{steps * 100 / k_VolumeSteps}";
            Highlight(m_Standing, settings.Stance == PlayStance.Standing);
            Highlight(m_Seated, settings.Stance == PlayStance.Seated);
        }

        static void Listen(Button button, UnityEngine.Events.UnityAction action, bool add)
        {
            if (button == null)
                return;
            if (add)
                button.onClick.AddListener(action);
            else
                button.onClick.RemoveListener(action);
        }

        void Highlight(Button button, bool selected)
        {
            if (button != null && button.targetGraphic != null)
                button.targetGraphic.color = selected ? m_SelectedColor : m_UnselectedColor;
        }
    }
}
