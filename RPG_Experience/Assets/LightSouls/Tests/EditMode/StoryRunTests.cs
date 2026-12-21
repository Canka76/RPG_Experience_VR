using LightSouls.Quest;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>Menu – "Başla" forgets the previous run; Usta's rescue keeps the quest and the gear.</summary>
    public class StoryRunTests
    {
        [SetUp]
        public void SetUp() => StoryRun.StartFresh();

        [TearDown]
        public void TearDown() => StoryRun.StartFresh();

        static void PlayToTheEnd()
        {
            WolfQuestRun.TryAccept();
            WolfQuestRun.UnlockGear("sword");
            WolfQuestRun.TryAcquireGear("sword");
            WolfQuestRun.TryClear();
            WolfQuestRun.TryTurnIn();
            DungeonQuestRun.TryAccept();
            DungeonQuestRun.TryClear();
            DungeonQuestRun.TryTurnIn();
            PlayerRescue.Record(RescueSite.Mine);
        }

        [Test]
        public void StartFresh_AfterAFinishedRun_ResetsBothQuestsTheGearAndTheRescue()
        {
            PlayToTheEnd();
            Assert.AreEqual(StoryBeat.Finished, StoryProgress.Beat);

            StoryRun.StartFresh();

            Assert.AreEqual(WolfQuestStage.Intro, WolfQuestRun.Stage);
            Assert.AreEqual(DungeonQuestStage.Locked, DungeonQuestRun.Stage);
            Assert.AreEqual(StoryBeat.WolfIntro, StoryProgress.Beat);
            Assert.IsFalse(WolfQuestRun.HasAnyGear);
            Assert.IsFalse(WolfQuestRun.IsGearUnlocked("sword"));
            Assert.IsFalse(DungeonQuestRun.LightRestored);
            Assert.AreEqual(RescueSite.None, PlayerRescue.UnheardRescue);
        }

        [Test]
        public void StartFresh_TheStoryCanBePlayedAgain()
        {
            PlayToTheEnd();
            StoryRun.StartFresh();

            Assert.IsTrue(WolfQuestRun.TryAccept());
        }

        [Test]
        public void Rescue_KeepsTheActiveQuestAndTheGear()
        {
            WolfQuestRun.TryAccept();
            WolfQuestRun.UnlockGear("sword");
            WolfQuestRun.TryAcquireGear("sword");

            PlayerRescue.Record(RescueSite.Forest);

            Assert.AreEqual(WolfQuestStage.Active, WolfQuestRun.Stage);
            Assert.IsTrue(WolfQuestRun.HasGear("sword"));
            Assert.AreEqual(RescueSite.Forest, PlayerRescue.UnheardRescue);
        }

        [Test]
        public void Rescue_IsTalkedAboutOnce()
        {
            PlayerRescue.Record(RescueSite.Mine);

            Assert.IsTrue(PlayerRescue.TryTakeUnheardRescue(out var site));
            Assert.AreEqual(RescueSite.Mine, site);
            Assert.IsFalse(PlayerRescue.TryTakeUnheardRescue(out site));
            Assert.AreEqual(RescueSite.None, site);
        }

        [Test]
        public void Rescue_Forget_DropsIt()
        {
            PlayerRescue.Record(RescueSite.Forest);

            PlayerRescue.Forget();

            Assert.AreEqual(RescueSite.None, PlayerRescue.UnheardRescue);
        }

        [Test]
        public void WithRescueLines_PutsTheRescueWordsFirst()
        {
            var lines = PlayerRescue.WithRescueLines(new[] { "Seni kurtardım." }, new[] { "Orman kapısı açık.", "Git." });

            CollectionAssert.AreEqual(new[] { "Seni kurtardım.", "Orman kapısı açık.", "Git." }, lines);
        }

        [Test]
        public void WithRescueLines_NoRescue_KeepsTheLines()
        {
            var stage = new[] { "Orman kapısı açık." };

            Assert.AreSame(stage, PlayerRescue.WithRescueLines(null, stage));
            CollectionAssert.IsEmpty(PlayerRescue.WithRescueLines(new string[0], null));
        }

        [Test]
        public void CaptionFor_NamesWhereUstaFoundThePlayer()
        {
            StringAssert.Contains("madenin", PlayerRescue.CaptionFor(RescueSite.Mine));
            StringAssert.Contains("ormanın", PlayerRescue.CaptionFor(RescueSite.Forest));
        }
    }
}
