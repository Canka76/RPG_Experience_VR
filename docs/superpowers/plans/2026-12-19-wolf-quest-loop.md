# Wolf Quest Loop Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship a playable Hub → Wolf Arena → Hub loop with dialogue-based acceptance and turn-in, physical gear gates, and arena retry.

**Architecture:** Scene-local components own XR interactions and project a small session-only quest and gear state onto each scene. Reuse the existing dialogue, wolf encounter, scroll, spawn/door pipeline, and actual weapon damage paths.

**Tech Stack:** Unity `6000.0.71f1`, C#, URP, XR Interaction Toolkit `3.4.1`, Unity Test Framework.

**Spec:** [Wolf quest loop design](../specs/2026-12-19-wolf-quest-loop-design.md).

## Global Constraints

- Keep the workshop dialogue and wolf test scenes standalone; put Hub first in Build Settings while preserving the existing scenes there.
- Dialogue, objectives, linked items, and reward content remain authored in the Inspector. Keep unlocked and acquired gear distinct.
- No tutorial-book implementation, boss route, finale, save file, inventory UI, quest framework, or second encounter implementation.
- Normal door travel keeps its existing stats-carry behavior. Keep Unity-generated metadata with new assets.

## Review Focus

| Failure mode | Owning check |
|---|---|
| Range/disable closure or merely revealing a final line unlocks a weapon | `WolfQuestInteractionTests.AbortAndSkipDoNotUnlockRack` |
| Ungrabbed gear appears in the arena or Hub re-entry doubles the rack | `WolfQuestSceneTests.WolfLoopUsesOnlyAcquiredGearAndTurnsInOnce` |
| A wolf door or return door can be selected before its milestone | `WolfQuestSceneTests.WolfLoopUsesOnlyAcquiredGearAndTurnsInOnce` |
| Last death callback advances a failed arena attempt | `WolfQuestSceneTests.DeathRetriesWithoutAcceptingStaleClear` |
| Spellcasting input works before grabbing the staff or cannot damage a wolf when held | XR and combat checklist in Task 3 |

---

All paths below are relative to `RPG_Experience/`. Use the selective commit workflow. For Play Mode fixtures, run Unity with `-batchmode -nographics -projectPath <absolute-project-path> -runTests -testPlatform PlayMode -testFilter <fixture> -testResults <xml> -logFile <log>` without `-quit`; check that the intended tests actually executed, passed and were not skipped. Use the Editor Test Runner if the checkout is already open. Test assertions must exercise consumer behavior, not merely assert serialized wiring.

### Task 1: Dialogue completion, progression state, and rack gates

**Files:** Modify `Assets/LightSouls/Scripts/Dialogue/NpcDialogue.cs`; create `Assets/LightSouls/Scripts/Quest/WolfQuestRun.cs`, `HubQuestGiver.cs`, `Assets/LightSouls/Scripts/Interaction/QuestGearPickup.cs`; test `Assets/LightSouls/Tests/PlayMode/WolfQuestInteractionTests.cs`.

**Interfaces:** `NpcDialogue.Completed : UnityEvent`, `SetLines(string[] lines) : void` for stage-dependent copy on the same NPC. `WolfQuestRun.Stage : WolfQuestStage` with `Intro`, `Active`, `Cleared`, `TurnedIn`; `TryAccept()`, `TryClear()`, `TryTurnIn()` return `bool` and allow only their matching transition. `UnlockGear(string id) : void`, `IsGearUnlocked(string id) : bool`, `TryAcquireGear(string id) : bool`, `HasGear(string id) : bool` distinguish unlocking from acquiring. `QuestGearPickup.Unlock() : void`; `HubQuestGiver.OnConversationCompleted() : void` is connected through the NPC completion event.

- [ ] Write `AbortAndSkipDoNotUnlockRack`: a genuine XRI interaction-manager selection path rejects locked gear; closing out of range, disabling, and skipping reveal do not unlock; dismissing the revealed last line unlocks only the assigned item. Verify an unlocked but untouched item is not acquired, then acquire it via XR selection.
- [ ] Run `WolfQuestInteractionTests` for the missing unlock/completion behavior.
- [ ] Add a serialized completion event, fire it after closing only on explicit final dismissal, and leave the demo input/range/audio behavior intact. Store milestones and stable gear IDs (`sword`, `staff`) with session reset at subsystem registration. Use the assigned gate and XRI selection, keep locked items physically fixed to the rack, and select stage-appropriate authored lines. Wire acceptance/turn-in UnityEvents after successful transitions only.
- [ ] Run the interaction fixture and `NpcDialogueSceneSmokeTests` and commit the verified slice.

### Task 2: Arena progression and retry

**Files:** Create `Assets/LightSouls/Scripts/Quest/WolfArenaProgress.cs`; modify `Assets/LightSouls/Scripts/World/SceneTransitioner.cs`; test retry branch in `Assets/LightSouls/Tests/PlayMode/WolfQuestSceneTests.cs` alongside Task 3's scene wiring.

**Interfaces:** `SceneTransitioner.TryRestart(string sceneName, string spawnPointId, FadeSettings fade, Object context = null) : bool` reuses the transition pipeline with a full-health/mana arrival rather than an outgoing snapshot. `WolfArenaProgress.OnEncounterCompleted() : void` consumes `WolfQuestRun.TryClear()`; `OnPlayerDied() : void` consumes `TryRestart`. On scene start, `Active` starts the configured encounter with auto-start disabled; `Cleared`/`TurnedIn` enable the exit without starting waves; `Intro` does neither.

- [ ] Write `DeathRetriesWithoutAcceptingStaleClear`: lethally damage an active arena player with acquired gear, then dispatch late completion on the old attempt before reload. Assert the quest remains active, the old exit stays closed, exactly one copy of the acquired gear arrives, health and mana are full, and the initial wave restarts.
- [ ] Exercise the failure with a temporary Unity scene setup using test utilities if production assets are not yet wired; land the lasting fixture with the production scene tests. Do not count a missing scene or failed import as observing the retry defect.
- [ ] Implement the progression and death handlers; reject completion before beginning to reload; restore full destination stats on restart only. Keep cancellation local to the discarded attempt.
- [ ] Run targeted transition checks and exercise the authored retry branch in Task 3. Land runtime and serialized fixture together if pre-integration test setup is temporary.

### Task 3: Production scenes, usable loadout, and playthrough

**Files:** Create `Assets/LightSouls/Scenes/Hub.unity`, `WolfArena.unity`, `Assets/LightSouls/Prefabs/Gear/QuestSword.prefab`, `QuestStaff.prefab`, and `Assets/LightSouls/Scripts/Interaction/SceneLoadout.cs`; update `ProjectSettings/EditorBuildSettings.asset` and `Assets/LightSouls/Docs/E2E_TestChecklist.md`; extend `Assets/LightSouls/Tests/PlayMode/WolfQuestSceneTests.cs`.

**Interfaces:** `SceneLoadout` consumes `WolfQuestRun.HasGear(string id) : bool` and instantiates at most one configured prefab per acquired ID at authored arena arrival anchors. In Hub the same rack items project unlock state; no extra loadout spawner. `SceneTransitionDoor` uses destination spawn IDs `wolf-entry` and `hub-entry`.

- [ ] Author Hub from existing compatible rig/assets; wire the workshop NPC, wolf quest scroll, stationary sword/staff rack, and door. Give meaningful editable Turkish acceptance, reminder, turn-in, and post-turn-in lines. Use `SwordDamage` with the existing sword setup and pair `SpellGestureInput`, `UnistrokeRuneRecognizer`, and `FireballSpellCaster` on the held staff with the player's mana and an existing projectile. Reuse or wrap existing art; no dependency on the book.
- [ ] Author WolfArena using the existing wolf/navmesh setup without editing `WolfWaveTest`. Include appropriate rigs, arrival rack, encounter, death/retry and return door. Route victory to `WolfArenaProgress.OnEncounterCompleted()` and player death to `OnPlayerDied()`; ensure doors cannot be interacted with while gated. Add both scenes to Build Settings with Hub first.
- [ ] Write and run `WolfLoopUsesOnlyAcquiredGearAndTurnsInOnce` against the actual scenes: accept, acquire just the sword, travel through the wolf door, see only one sword on arrival, prove return is gated until clear, return via the door, see the original Hub rack only, and finish follow-up twice with a single reward callback. Re-enter the cleared arena via the real door and prove it offers only the return route. Run the retry fixture and existing transition behavior fixture in the same targeted verification round as applicable.
- [ ] Walk the loop in XR Simulator if available. Check locked grabs, both melee and actual rune input and wolf damage, doors and spawn positions, clear, retry, and turn-in. Record what was exercised and distinguish actual simulator/controller input from test-dispatched events and headset checks.
- [ ] Update the existing checklist with Hub startup, authored event setup, retry and playtest steps. Commit the verified integration.
