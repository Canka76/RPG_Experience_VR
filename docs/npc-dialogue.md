# Workshop NPC dialogue

Open `RPG_Experience` in Unity `6000.0.71f1`, then open `Assets/LightSouls/Scenes/NpcDialogueTest.unity` and enter Play Mode. The scene is a standalone demo; it is not in Build Settings and does not change the First Trial quest.

Aim an XR controller at the workshop NPC marked **Konuş** and use the rig’s existing **Select** input. Within 3 metres, the panel opens beside the NPC and reveals one word at a time, with one soft spatial cue per word. Select during the reveal to finish the current line without extra cues. Select again to advance, or to close after the third line. Walking out of range closes the panel and stops the cue. The next conversation starts from the first line.

## Targeted Play Mode check

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.0.71f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath '<repo>\RPG_Experience' `
  -runTests -testPlatform PlayMode -testFilter NpcDialogueSceneSmokeTests `
  -testResults '<output>\npc-dialogue.xml' -logFile '<output>\npc-dialogue.log'
```

The headless test loads the demo scene itself and invokes the NPC’s serialized Select event. It checks the displayed Turkish text, unscaled reveal, skip, advance, range, and reset without simulating controller input or listening to audio.

The targeted run passed (**1 passed, 0 failed, 0 skipped**). An earlier run hit an unrelated Unity Assistant relay port collision. For the passing run, a temporary editor bootstrap used the package’s `RelayService.SuppressAutoStart()` hook; no scene errors were filtered out and the bootstrap was removed afterward.

A desktop Unity render was also inspected for the world-space layout, the speaker name, and the complete first line. It does not establish readability in a headset.

## Headset and audio checks

The verification workstation had no registered OpenXR runtime. Physical XR Select, in-headset readability, and audible playback were not verified. In a headset-enabled editor, check that the ray can select the NPC without hitting the panel. Listen for cues from the NPC’s position, one per naturally revealed word and no burst on skip.
