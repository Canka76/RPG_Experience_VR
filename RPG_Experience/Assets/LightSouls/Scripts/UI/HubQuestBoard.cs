using LightSouls.Quest;
using TMPro;
using UnityEngine;

namespace LightSouls.UI
{
    /// <summary>The courtyard's notice board: one short "what now" line for the wolf quest's current stage.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TextMeshPro))]
    public sealed class HubQuestBoard : MonoBehaviour
    {
        [SerializeField] HubQuestGiver m_QuestGiver;

        TMP_Text m_Text;

        void Awake() => m_Text = GetComponent<TextMeshPro>();

        void OnEnable()
        {
            if (m_QuestGiver != null)
                m_QuestGiver.StateChanged += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            if (m_QuestGiver != null)
                m_QuestGiver.StateChanged -= Refresh;
        }

        void Refresh()
        {
            var hasGear = m_QuestGiver != null && m_QuestGiver.HasGear;
            if (PlayerRescue.UnheardRescue != RescueSite.None)
            {
                m_Text.text = "Bilge Usta seni kurtardı\nOnunla konuş, sonra yeniden dene.";
                return;
            }
            m_Text.text = WolfQuestRun.Stage switch
            {
                WolfQuestStage.Intro => "Bilge Usta'nın Avlusu\nUsta'yı işaret et ve kavrama tuşuyla konuş.",
                WolfQuestStage.Active when hasGear => "Orman yolu açık\nAvludan çık ve köyün orman kapısına git.",
                WolfQuestStage.Active => "Görev alındı\nSoldaki raftan kılıcı al.",
                WolfQuestStage.Cleared => "Alfa Kurt yenildi\nBilge Usta'yla konuş.",
                WolfQuestStage.TurnedIn when DungeonQuestRun.Stage == DungeonQuestStage.Active => "Ödül: Işık Asası\nRaftan asayı al, kuklada ateş topunu dene, sonra madene git.",
                WolfQuestStage.TurnedIn when DungeonQuestRun.Stage == DungeonQuestStage.Cleared => "Gölge Kalbi kırıldı\nBilge Usta'yla konuş.",
                WolfQuestStage.TurnedIn => "Işık geri döndü\nOyun tamamlandı · Teşekkürler!",
                _ => string.Empty
            };
        }
    }
}
