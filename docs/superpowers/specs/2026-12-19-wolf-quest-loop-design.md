# Wolf quest loop

## Intent and scope

Start the game in the Hub. The player talks to NPCs to gear up, travels to a separate wolf encounter, defeats the wolves, and returns to the Hub for a conversation that turns in the quest. This is the first playable progression loop of a larger game: the spellcasting tutorial book, the post-wolf minion/boss encounter, and the final Hub ending are outside this milestone. The book is not an entry requirement and the Hub must not advertise an operable boss route or present wolf turn-in as the end of the game.

## Approaches

- **Wolf loop first (chosen):** Connect the existing dialogue and wolf encounter through production Hub and wolf scenes. This proves the actual XR interaction and return path without depending on unfinished content.
- **Wire the full route first:** Establish the boss and finale handoffs before their content exists. This settles more progression upfront, but leaves unplayable branches and cannot prove the full route. Rejected in favor of the playable wolf loop.

## Player contract

1. A new run begins in the Hub. The sword and staff are visible on their rack but cannot be XR-selected or removed before the assigned quest-giver conversation is complete. Keep these as reusable, Inspector-assigned gates; talking to an unrelated NPC cannot unlock them.
2. Dismissing the last fully revealed line accepts the quest, unlocks the assigned gear, and enables the wolf door. Skipping text, leaving range, and disabling dialogue are not completion. Repeating a conversation cannot accept the quest again. Keep the existing dialogue input, reveal and audio behavior. The quest scroll explains the objective; its first-read event is not an acceptance condition.
3. The player can grab either weapon or both. A confirmed XR grab, not unlocking the object, records the gear as acquired. The door is not gated on loadout. On scene entry, place one usable physical copy of each acquired item on the arrival rack, never straight into the player's hands. Hub re-entry reuses the Hub racks rather than introducing duplicates. The sword deals melee damage and the staff uses the existing spellcasting path, independently of the future tutorial book.
4. The wolf door leads to a separate playable scene. Reuse the existing timed `WaveEncounter` and authored wolf; defeating all spawned wolves, including survivors from earlier timed waves, enables the return route once. Revisiting a cleared encounter restores its exit without replaying combat or completion.
5. Back in the Hub, the NPC has follow-up dialogue. Finishing it records wolf turn-in and emits the Inspector-configured reward event once. A clear does not itself turn in the quest or pay the reward. Later Hub visits retain the turned-in state for the run. The new boss route and final ending have no scene, interaction or fake completion in this slice.
6. If the player dies in an unfinished wolf attempt, restart at that arena's entry at full health and mana, preserving acquired gear and milestones but resetting the encounter. No dead attempt may report victory once retry begins. Normal door travel keeps its existing stats-carry behavior.

## Implementation constraints and builder decisions

Use Unity 6000.0.71f1, C#, and the project's XR Interaction Toolkit. Keep the workshop dialogue and wolf test scenes standalone; put Hub first in Build Settings while preserving the existing scenes there. Reuse the dialogue prefab, quest scroll, wolf assets, XR rig patterns, and door/fade/spawn pipeline. Dialogue, objectives, linked items, and reward content remain authored in the Inspector. Use one small in-memory run state for wolf progress and gear identity across loads. Keep unlocked and acquired gear distinct. No save file, inventory UI, quest framework, or second encounter implementation.

The builder can choose the layout, serialized scene references, and component boundaries. Use the existing asset style and Turkish dialogue convention; leave story and reward content editable. Treat the broader [hub/combat plan](../plans/2026-12-19-hub-combat-progression.md) as the roadmap; its boss and finale tasks are not acceptance criteria for this slice.

## Verification

Exercise the Hub → wolf arena → Hub route in Unity. Prove the lock on a real XR selection path, abort and complete the acceptance conversation, distinguish acquired gear from unlocked gear across loads, clear the wolf encounter, and verify turn-in/reward happens only once. Exercise death/retry and confirm that the existing dialogue demo is unaffected. Use XR Simulator when available and distinguish simulator results from headset verification.
