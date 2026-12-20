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
                WolfQuestStage.Intro => "Kurt Sınavı\nUstayı işaret et ve kavrama tuşuyla konuş.",
                WolfQuestStage.Active when m_ArenaDoor.IsOpen => "Arena açık\nİstersen önce asayı eğitim hedefinde dene.",
                WolfQuestStage.Active => "Görev alındı\nRaftan bir silah al.",
                WolfQuestStage.Cleared => "Kurtlar yenildi\nGörevi teslim etmek için ustayla konuş.",
                WolfQuestStage.TurnedIn => "Kurt Sınavı tamamlandı\nCan ve mana yenilendi.",
                _ => string.Empty
            };
        }
    }
}
