using System.Collections;
using LightSouls.Audio;
using TMPro;
using UnityEngine;

namespace LightSouls.Spells
{
    /// <summary>Tells the player how a rune cast went: a short line in front of the eyes, and a chime when it worked.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(FireballSpellCaster))]
    public sealed class RuneCastFeedback : MonoBehaviour
    {
        [SerializeField] TMP_FontAsset m_Font;
        [SerializeField, Min(0.1f)] float m_MessageDuration = 1.5f;
        [SerializeField] SfxCue m_SuccessCue = SfxCue.RuneSuccess;

        FireballSpellCaster m_Caster;
        TextMeshPro m_Label;
        Coroutine m_Message;

        void Awake() => m_Caster = GetComponent<FireballSpellCaster>();

        void OnEnable() => m_Caster.CastResolved += ShowResult;

        void OnDisable()
        {
            m_Caster.CastResolved -= ShowResult;
            HideMessage();
        }

        void OnDestroy()
        {
            if (m_Label != null)
                Destroy(m_Label.gameObject);
        }

        void ShowResult(FireballSpellCaster.CastResult result)
        {
            if (result == FireballSpellCaster.CastResult.Launched)
                SfxPlayer.Play(m_SuccessCue, transform.position);

            var camera = Camera.main;
            if (camera == null || m_Font == null)
                return;

            if (m_Label == null)
            {
                var labelObject = new GameObject("Rune Cast Feedback");
                labelObject.layer = camera.gameObject.layer;
                m_Label = labelObject.AddComponent<TextMeshPro>();
                m_Label.font = m_Font;
                m_Label.fontSize = 3.4f;
                m_Label.alignment = TextAlignmentOptions.Center;
                m_Label.textWrappingMode = TextWrappingModes.NoWrap;
                m_Label.outlineWidth = 0.16f;
                m_Label.outlineColor = Color.black;
            }

            m_Label.transform.SetParent(camera.transform, false);
            m_Label.transform.SetLocalPositionAndRotation(new Vector3(0f, -0.27f, 1.15f), Quaternion.identity);
            m_Label.text = result switch
            {
                FireballSpellCaster.CastResult.Launched => "Ateş topu fırlatıldı",
                FireballSpellCaster.CastResult.RejectedRune => "Rün geçersiz. Ters üçgen çiz.",
                _ => "Mana yetersiz"
            };

            HideMessage();
            m_Label.gameObject.SetActive(true);
            m_Message = StartCoroutine(HideAfterDelay());
        }

        void HideMessage()
        {
            if (m_Message != null)
            {
                StopCoroutine(m_Message);
                m_Message = null;
            }

            if (m_Label != null)
                m_Label.gameObject.SetActive(false);
        }

        IEnumerator HideAfterDelay()
        {
            yield return new WaitForSecondsRealtime(m_MessageDuration);
            if (m_Label != null)
                m_Label.gameObject.SetActive(false);
            m_Message = null;
        }
    }
}
