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

        const float k_Width = 0.6f;    // metres, at 1 m from the eyes: well inside the view
        const float k_Height = 0.14f;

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
                // A small two-line note low in the view (about 4 cm letters at 1 m): it was 34 cm tall, ran past the
                // edges of the view and could not be read.
                var labelObject = new GameObject("Rune Cast Feedback");
                labelObject.layer = camera.gameObject.layer;
                m_Label = labelObject.AddComponent<TextMeshPro>();
                m_Label.font = m_Font;
                m_Label.rectTransform.sizeDelta = new Vector2(k_Width, k_Height);
                m_Label.enableAutoSizing = true;
                m_Label.fontSizeMin = 0.2f;
                m_Label.fontSizeMax = 0.42f;
                m_Label.alignment = TextAlignmentOptions.Center;
                m_Label.textWrappingMode = TextWrappingModes.Normal;
                m_Label.outlineWidth = 0.25f;
                m_Label.outlineColor = new Color32(0, 0, 0, 220);
            }

            m_Label.transform.SetParent(camera.transform, false);
            m_Label.transform.SetLocalPositionAndRotation(new Vector3(0f, -0.2f, 1f), Quaternion.identity);
            m_Label.text = result switch
            {
                FireballSpellCaster.CastResult.Launched => "<color=#FFC266>Ateş topu!</color>",
                FireballSpellCaster.CastResult.RejectedRune => "<color=#FFE0A0>Rün tanınmadı</color>\n<size=70%><color=#E8E8E8>Tetiği basılı tut, ters üçgen çiz</color></size>",
                _ => "<color=#9CC8FF>Mana yetersiz</color>\n<size=70%><color=#E8E8E8>Mavi iksir iç ya da bekle</color></size>"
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
