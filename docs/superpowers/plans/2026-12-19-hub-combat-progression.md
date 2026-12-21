# Hub and Combat Progression Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship a playable Hub → Wolf Arena → Hub → Boss Arena → Hub loop with physical gear pickup, configurable encounters, and hooks for authored story progression.

**Architecture:** Scene-local components own interaction and combat. A small in-memory run state records durable milestones and acquired gear IDs across scene loads; a new scene projects that state onto its own doors, rewards, and pickup objects. Reuse existing XRI interaction, enemy death events, and the scene transition/fade pipeline.

**Tech Stack:** Unity 6000.0.71f1, C#, URP, XR Interaction Toolkit 3.4.1, Unity Test Framework.

**Spec:** [Gameplay contract](#gameplay-contract) below captures the decisions from the design discussion and labels the defaults still open for review.

## Global Constraints

- Use Inspector references and UnityEvents for content wiring. Keep final story dialogue, reward content, and goal text authorable and out of combat scripts.
- Keep the current demo/test scenes intact. New gameplay scenes own their own XR rig, spawn points, and local objects.
- No inventory UI, durable save file, mid-wave resume, or new boss AI system. No per-frame polling for wave progression or goal transitions.
- Use the existing Unity project conventions and capture Unity-generated `.meta` files for new assets.

## Review Focus

| Risk | Check |
|---|---|
| Walking away from dialogue counts as finishing it, or another NPC unlocks the wrong item | `DialogueUnlockTests.FinishUnlocksOnlyAssignedGear` |
| Scene unload duplicates gear or substitutes a weapon the player didn't pick up | `SceneLoadoutTests.OnlyAcquiredGearAppearsOncePerScene` |
| Despawning a wolf or loading a cleared arena counts as a new victory | `WaveEncounterTests.DespawnDoesNotClearWave` and `ProgressionLoopTests.ClearedArenaDoesNotReplayCompletion` |
| Player reaches the boss before turning in the wolf quest or claims the same reward twice | `ProgressionLoopTests.BossRequiresWolfTurnIn` |
| Death reload restores zero health, or losing a fight removes completed milestones | `ProgressionLoopTests.DeathRestartsAttemptAlive` |

## Gameplay contract

1. **Hub:** Finish the quest-giver conversation to accept the wolf quest, open the wolf route, and make the sword and staff on the rack grabbable. Author this by assigning the pickup gate components to that conversation in the Inspector. An aborted conversation does not unlock anything. Selecting a weapon with XR grab records that item as acquired; seeing it unlocked does not.
2. **Wolf arena:** The encounter exposes the ordered wave counts (default `[1, 3, 5]`) and a timeout (default `45` seconds) in the Inspector. A new wave spawns when the current wave is defeated or its timer expires, whichever comes first. Survivors stay in the arena. Defeating every wolf completes the objective once and enables an interactable exit to the hub.
3. **Hub return:** Turn in the wolf objective with the NPC. The turn-in pays its configured reward once and opens the boss route; combat victory alone does not open that route.
4. **Boss arena:** Defeat all configured minions, then engage the boss. Boss death completes the objective once and enables the return door. Final turn-in in the hub emits the configured reward event once.
5. **Proposed defaults for playtest:** Acquire either weapon or both; which gear is available at the next scene's spawn is based on what was actually picked up, not what was unlocked. Restore one physical copy per acquired item on an arrival rack, not directly into tracked hands. Pickups persist for the run, not across quitting the game. Death retries the current arena from its entry checkpoint at full health/mana, resets unfinished combat, and preserves gear and completed milestones. A cleared arena offers its return route without replaying success events.

### Task 1: Hub dialogue and physical gear

**Files** (all Unity paths relative to `RPG_Experience/`):
- Modify `Assets/LightSouls/Scripts/Dialogue/NpcDialogue.cs`; reuse `Assets/LightSouls/Prefabs/Dialogue/WorkshopNpc.prefab` in the new hub, without changing the demo instance.
- Create `Assets/LightSouls/Scripts/Quest/RunProgress.cs`, `RunStage.cs`, and `HubQuestGiver.cs`; create `Assets/LightSouls/Scripts/Interaction/GearPickup.cs` and `SceneLoadout.cs`.
- Create `Assets/LightSouls/Scenes/Hub.unity` and weapon prefabs under `Assets/LightSouls/Prefabs/Gear/`.
- Tests: `Assets/LightSouls/Tests/PlayMode/DialogueUnlockTests.cs`, `SceneLoadoutTests.cs`.

**Interfaces:** Add `NpcDialogue.Completed : UnityEvent` for dismissal of the last fully revealed line; skipping reveal or closing on range/disable never invokes it. `HubQuestGiver.OnConversationCompleted()` selects the next hub action from `RunProgress.Stage`. `GearPickup.Unlock()` enables the linked `XRGrabInteractable`; an enabled grab calls `RunProgress.AcquireGear(string id) : bool`. `RunProgress.UnlockGear(string id) : bool`, `IsGearUnlocked(string id) : bool`, and `HasGear(string id) : bool` serve rack gates and arrival racks. Use a stable serialized ID per gear prefab (`sword`, `staff`), not object names or instance IDs. `SceneLoadout` restores acquired prefabs to serialized rack anchors; the hub reuses its map pickups instead of also spawning arrival copies.

`RunStage` is ordered `HubIntro`, `WolfActive`, `WolfCleared`, `BossActive`, `BossCleared`, `Finished`. `RunProgress.Stage : RunStage` is read-only, and `RunProgress.TryAdvance(RunStage expected, RunStage next) : bool` accepts only the matching immediate transition. Implement `HubIntro → WolfActive` in this slice; the later hub actions and route wiring belong to Task 3.

- [ ] Add Play Mode checks that abort and complete the conversation, verify only the assigned subset becomes selectable, and verify that repeated conversation and scene re-entry do not duplicate a picked-up weapon. Include an unlocked-but-never-grabbed weapon in the scene reload test.
- [ ] Run the targeted tests and confirm they fail on the missing completion/gear behavior.
- [ ] Implement dialogue completion and gear assignment. Initialize run state on play-session start, including with Unity domain reload disabled. Wire one hub NPC to both weapon pickups; keep configuration per conversation. Reuse `SwordDamage` for the sword and the existing spell-casting path (`FireballSpellCaster`/`SpellGestureInput`) for the staff; verify the staff can actually cast against `IDamageable` targets.
- [ ] Author the hub and arrival rack. No sword, staff, wolf, or boss prefab was identified by the filename search. Inspect existing imported art/scene instances during asset authoring, and build gameplay prefabs around usable models and matching Unity components. Do not silently pass off another enemy as a wolf or a nonfunctional prop as the staff.
- [ ] Rerun `DialogueUnlockTests` and `SceneLoadoutTests`. In XR Simulator, finish the conversation, physically grab a weapon, and verify the other weapon remains available on the rack. Commit the slice after verification using the selective commit workflow.

### Task 2: Independently playable encounters

**Files:**
- Create `Assets/LightSouls/Scripts/Combat/WaveEncounter.cs` and `BossEncounter.cs`.
- Create `Assets/LightSouls/Scenes/WolfArena.unity` and `BossArena.unity`, with combat prefabs under `Assets/LightSouls/Prefabs/Combat/`.
- Tests: `Assets/LightSouls/Tests/PlayMode/WaveEncounterTests.cs`, `BossEncounterTests.cs`.

**Interfaces:** Both controllers expose `Begin() : void` and `Completed : UnityEvent`. `WaveEncounter` takes an `EnemyAI` prefab, ordered spawn anchors, serialized counts, and a per-wave timeout. `BossEncounter` takes an authored minion roster (`EnemyAI[]`) and a `BossAI` reference. Do not extend enemy or boss AI just to report kills: both expose `Died` already.

- [ ] Cover wave sizes of 1, 3, and 5, edited counts, advancement on early clear or timeout, and victory only after all surviving enemies die. A plain despawn must not count as a defeat. Add a boss test with two minions: defeating one does not enable the boss, defeating both does, and only boss death completes the encounter.
- [ ] Run the targeted tests and confirm failure before the controllers are implemented.
- [ ] Track deaths from all spawned waves until the encounter completes. Cancel the current timer when the wave is cleared early; retain survivors when a timer expires. Configure enough distinct spawn anchors for the largest wave; missing references or insufficient anchors must not produce a successful clear. Keep the boss inactive until all assigned minions die; leave the minion roster size configurable.
- [ ] Author both scenes with valid walkable NavMesh, spawn points, the XR rig, and enemies that can acquire and reach the player. Use the existing `EnemyAI` for wolf/minion combat and `BossAI` for the boss. Verify reachability and damage for both sword and staff, then rerun `WaveEncounterTests` and `BossEncounterTests`. Commit the verified slice.

### Task 3: Quest handoff, checkpoints, and scene wiring

**Files:**
- Extend `Assets/LightSouls/Scripts/Quest/HubQuestGiver.cs`.
- Create `Assets/LightSouls/Scripts/Quest/ArenaProgress.cs` and `Assets/LightSouls/Scripts/World/ArenaCheckpoint.cs`.
- Modify `Assets/LightSouls/Scripts/World/SceneTransitioner.cs`, the three gameplay scenes, and `ProjectSettings/EditorBuildSettings.asset`.
- Test: `Assets/LightSouls/Tests/PlayMode/ProgressionLoopTests.cs`.

**Interfaces:** Consume `RunProgress.Stage` and `TryAdvance` from Task 1. Extend `HubQuestGiver.OnConversationCompleted()` with `WolfCleared → BossActive` and `BossCleared → Finished`; emit separate serialized acceptance/turn-in events only after a successful stage change. `ArenaProgress.OnEncounterCompleted()` performs the matching `Active → Cleared` transition and emits `GoalCompleted : UnityEvent` once. `ArenaCheckpoint.OnPlayerDied()` reloads its configured entry spawn via `SceneTransitioner.TryRestart(string sceneName, string spawnPointId, FadeSettings fade, Object context = null) : bool`. Restart restores full health/mana in the destination; leave existing door transitions' stats-carry behavior unchanged.

- [ ] Add Play Mode coverage for no boss access before wolf turn-in, one reward per turn-in across reloads, both explicit return routes, no repeated completion or respawn of enemies in cleared arenas, and death retry from the entry marker with full health/mana and unchanged gear/milestones. Check that an in-flight victory callback cannot complete a failed attempt once a retry starts.
- [ ] Run `ProgressionLoopTests` before wiring the transitions; confirm the missing behavior fails.
- [ ] Wire the NPC's events, quest scroll data, physical route gates, encounter starts/completions, and scene spawn IDs. Add the three production scenes to Build Settings with Hub first and keep the existing SampleScene available. Arena entry starts an active objective; a cleared arena activates only its return route. Story and reward content remain assignable in the Inspector.
- [ ] Wire `PlayerStats.Died` to each arena's checkpoint. Disable the current attempt's completion handling as retry starts. Use a full-health/mana arrival snapshot rather than the normal snapshot of the dead player.
- [ ] Rerun `ProgressionLoopTests` and existing `SceneTransitionTests`. Walk the full loop in XR Simulator, including an actual death/retry, both hub returns, and the reward hooks. Use a headset where available to verify reach and readability. Update the existing gameplay checklist with setup and authoring instructions, then commit the verified slice.

## Verification command

For each red/green check, close any Editor using this checkout (or use the Editor Test Runner), and run the named fixture with Unity's Play Mode runner. From the repo root in PowerShell:

```powershell
$fixture = 'DialogueUnlockTests' # substitute the fixture named in the task
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.71f1\Editor\Unity.exe'
& $unity -batchmode -nographics -projectPath (Resolve-Path .\RPG_Experience) `
  -runTests -testPlatform PlayMode -testFilter $fixture `
  -testResults "$env:TEMP\lightsouls-$fixture.xml" -logFile "$env:TEMP\lightsouls-$fixture.log"
```

Inspect the XML for the intended fixture and assert it executed without skips on the green run. If the Unity Assistant relay or XR runtime blocks a headless run, diagnose it separately; do not count that as a red regression or a green playtest.
