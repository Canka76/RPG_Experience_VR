namespace LightSouls.Quest
{
    /// <summary>
    /// Menu – One run of "Işıkköy'ün Son Işığı". <see cref="StartFresh"/> forgets everything the last run left behind
    /// (both quests, the gear and potions carried, the cleared skies, a pending rescue), so "Başla" always begins in the gloomy village.
    /// Health and mana need no reset: they live on the rig of each scene.
    /// </summary>
    public static class StoryRun
    {
        public static void StartFresh()
        {
            WolfQuestRun.ResetRun();
            DungeonQuestRun.ResetRun();
            QuestWeather.ResetRun();
            PlayerRescue.ResetRun();
            LightSouls.Interaction.PotionBelt.ResetRun();
        }
    }
}
