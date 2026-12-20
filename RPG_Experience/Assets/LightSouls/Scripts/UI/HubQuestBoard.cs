using LightSouls.Quest;
using LightSouls.World;
using TMPro;
using UnityEngine;

namespace LightSouls.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class HubQuestBoard : MonoBehaviour
    {
        [SerializeField] HubQuestGiver m_QuestGiver;
        [SerializeField] SceneTransitionDoor m_ArenaDoor;

        TMP_Text m_Text;

        void Awake() => m_Text = GetComponent<TextMeshPro>();

        void OnEnable()
        {
            m_QuestGiver.Accepted.AddListener(Refresh);
            m_QuestGiver.TurnedIn.AddListener(Refresh);
            m_ArenaDoor.Opened.AddListener(Refresh);
            Refresh();
        }

        void OnDisable()
        {
            m_QuestGiver.Accepted.RemoveListener(Refresh);
            m_QuestGiver.TurnedIn.RemoveListener(Refresh);
            m_ArenaDoor.Opened.RemoveListener(Refresh);
        }

        void Refresh()
        {
            m_Text.text = WolfQuestRun.Stage switch
            {
                WolfQuestStage.Intro => "Işıkköy\nBilge Usta'yı işaret et ve kavrama tuşuyla konuş.\nKöylülerle de konuşabilirsin.",
                WolfQuestStage.Active when m_ArenaDoor.IsOpen => "Orman kapısı açık\nÖnce asayla kuklada ateş topunu dene.",
                WolfQuestStage.Active => "Görev alındı\nRaftan kılıcı veya asayı al.",
                WolfQuestStage.Cleared => "Alfa Kurt yenildi\nBilge Usta'yla konuş.",
                WolfQuestStage.TurnedIn => "Işık geri döndü\nOyun tamamlandı · Teşekkürler!",
                _ => string.Empty
            };
        }
    }
}
