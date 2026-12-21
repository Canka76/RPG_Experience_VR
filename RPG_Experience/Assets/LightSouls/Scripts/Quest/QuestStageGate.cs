using LightSouls.World;
using TMPro;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// A village gate that opens with the story. Its <see cref="SceneTransitionDoor"/> (Require Open on) opens only when
    /// the quest behind it is running: the forest while the wolf quest is active and a weapon has been taken, the old
    /// mine once Bilge Usta has told the goblins' story. The sign beside it says why it is shut.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestStageGate : MonoBehaviour
    {
        public enum Route { Forest, Mine }

        [SerializeField] Route m_Route = Route.Forest;
        [SerializeField] SceneTransitionDoor m_Door;
        [SerializeField] TMP_Text m_Label;
        [SerializeField, TextArea] string m_LockedText = "Orman Yolu\n<size=60%>Kapalı · Önce Bilge Usta'nın avlusuna uğra</size>";
        [SerializeField, TextArea] string m_NoGearText = "Orman Yolu\n<size=60%>Kapalı · Önce Usta'nın rafından silahını al</size>";
        [SerializeField, TextArea] string m_OpenText = "Karanlık Orman\n<size=60%>Yol açık · İçeri yürü</size>";
        [SerializeField, TextArea] string m_DoneText = "Orman Yolu\n<size=60%>Alfa yenildi · Usta'nın avlusuna dön</size>";
        [SerializeField, TextArea, Tooltip("Mine only: open in the story, but the staff (the wolves' reward) is still on Usta's rack.")]
        string m_NoStaffText = "Eski Maden\n<size=60%>Kapalı · Önce Usta'nın asasını al</size>";
        [SerializeField, Tooltip("Mine only: the weapon the mine asks for.")] string m_MineWeapon = "staff";

        void Start()
        {
            var open = IsOpen(out var text);
            if (open && m_Door != null)
                m_Door.Open();
            Debug.Log($"[{m_Route}Gate] Story at {StoryProgress.Beat}, weapon carried: {WolfQuestRun.HasAnyGear} → gate {(open ? "open" : "shut")}.", this);
            if (m_Label != null)
                m_Label.text = text;
        }

        bool IsOpen(out string text)
        {
            var beat = StoryProgress.Beat;
            if (m_Route == Route.Forest)
            {
                switch (beat)
                {
                    case StoryBeat.WolfIntro: text = m_LockedText; return false;
                    case StoryBeat.WolfActive:
                        var open = WolfQuestRun.HasAnyGear;
                        text = open ? m_OpenText : m_NoGearText;
                        return open;
                    case StoryBeat.WolfCleared: text = m_DoneText; return false;
                    default: text = "Orman Yolu\n<size=60%>Orman artık sakin</size>"; return false;
                }
            }

            switch (beat)
            {
                case StoryBeat.DungeonActive:
                    // Kristali kılıç kırmaz, ancak ışık kırar: the mine opens once the staff is carried.
                    var armed = string.IsNullOrEmpty(m_MineWeapon) || WolfQuestRun.HasGear(m_MineWeapon);
                    text = armed ? m_OpenText : m_NoStaffText;
                    return armed;
                case StoryBeat.DungeonCleared:
                case StoryBeat.Finished: text = m_DoneText; return false;
                case StoryBeat.WolfCleared: text = m_NoGearText; return false;   // the wolves are dead: Usta has something to say first
                default: text = m_LockedText; return false;
            }
        }

        /// <summary>The sign texts of the old mine's gate, for the builder.</summary>
        public static readonly string[] MineTexts =
        {
            "Eski Maden\n<size=60%>Kapalı · Goblinler kapıyı içeriden sürmeledi</size>",
            "Eski Maden\n<size=60%>Kapalı · Önce Usta'nın avlusuna dön</size>",
            "Eski Maden\n<size=60%>Kapı açık · Gölge Kalbi'ni kır</size>",
            "Eski Maden\n<size=60%>Gölge Kalbi kırıldı · Goblinler uyandı</size>"
        };
    }
}
