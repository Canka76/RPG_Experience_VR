# LIGHTSOULS – End-to-End Gameplay Test Checklist (K12.6)

| Field | Value |
|---|---|
| **Date** | |
| **Tester** | |
| **Branch / Commit** | |
| **Unity Version** | `6000.0.71f1` (URP, XRI `3.4.1`, Input System, OpenXR) |
| **Target Device / Build** | Editor Simulator / Meta Quest (72 Hz) |

---

## How to Test Without a Headset (XRI 3.4.1 Simulator)

In **XR Interaction Toolkit 3.4.1**, the built-in mouse/keyboard simulator is named **XR Interaction Simulator** (the older **XR Device Simulator** sample is labeled `(Legacy)`). Use either option below to test in Unity Editor Play Mode without a headset:

### Option A — Auto-instantiate via Project Settings (Recommended)
1. Open **Edit → Project Settings → XR Plug-in Management → XR Interaction Toolkit**.
2. Under **Interaction Simulator Settings**, enable **`Use XR Interaction Simulator in scenes`**.
3. Keep **`Instantiate In Editor Only`** enabled so standalone Quest builds do not spawn the simulator.
4. When prompted to import the **`XR Interaction Simulator`** sample, click **Ok** (the **`XR Interaction Simulator prefab`** slot will be assigned automatically).
   - *Optional legacy fallback*: enable **`Use Classic XR Device Simulator`** if you explicitly want the legacy `XR Device Simulator.prefab`.
   - *Known XRI 3.4.1 issue*: the very first time **`Use XR Interaction Simulator in scenes`** is checked, Unity can log a race-condition error saying the simulator prefab could not be found. Toggling it off/on or verifying **`XR Interaction Simulator prefab`** is populated resolves it.

### Option B — Manual Import & Scene Placement
1. Open **Window → Package Manager → XR Interaction Toolkit (`3.4.1`) → Samples**.
2. Click **Import** next to **`XR Interaction Simulator`** (or **`XR Device Simulator`** for legacy).
3. Drag `Assets/Samples/XR Interaction Toolkit/3.4.1/XR Interaction Simulator/XR Interaction Simulator.prefab` into your test scene before entering Play Mode (remove or disable before building for Quest).

---

## Manual Play-Through Checklist

Mark each row `PASS` or `FAIL` (or `N/A` if blocked by a dependency) and record concrete observations or Console errors in **Notes**.

### 1. Rig Spawn & Tracking (K1.1)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 1 | Enter Play Mode (or launch Quest build) in the starting scene. | XR Origin spawns at floor height at the designated spawn point; `XRInteractionManager` is active; no red Console errors on startup. | | | |
| 2 | Move headset (HMD) and both Left / Right controllers. | Camera view and both hand/controller transforms track smoothly with expected orientation and Near-Far / Ray / Direct interactors active. | | | |

### 2. Grab, Release, Throw, Haptics & Respawn (K1.2)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 3 | Aim/reach with the **Left controller** and press **Left Grip** on a grabbable object, then release. | Object snaps/attaches to Left hand on Grip press, fires `GrabHaptics` grab pulse (on Quest), and detaches cleanly on Grip release with release pulse. | | | |
| 4 | Aim/reach with the **Right controller** and press **Right Grip** on a grabbable object, swing and release to throw. | Object attaches to Right hand with grab haptics and flies with controller release velocity (`XRGrabInteractable` throw) + release haptics. | | | |
| 5 | Drop or throw a `RespawnWhenLost` object off a ledge below its `m_KillHeight` (e.g. `< -10` m). | Object returns to its start position & rotation with zero linear/angular velocity (`RespawnWhenLost.Respawn()`), and never snaps away while still held (`isSelected`). | | | |

### 3. Comfort Locomotion — Teleport, Vignette & Snap Turn (K1.3 + K1.4)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 6 | Push **Left thumbstick** forward to aim at a valid teleport surface and release. | Teleport ray/reticle appears; `TunnelingVignetteController` eases in during `TeleportationProvider.delayTime` (`0.12 s`) and view jumps smoothly to target. | | | |
| 7 | Flick **Right thumbstick** left and right. | Rig rotates by **45°** per flick (`SnapTurnProvider`), `TunnelingVignetteController` fades in during `delayTime` (`0.08 s`) and eases out cleanly. | | | |
| 8 | Push **Left thumbstick** left/right (negative check). | **Left stick MUST NOT snap turn** (`leftHandTurnInput` is `Unused`) and continuous/smooth move or grab-move MUST remain disabled. | | | |
| 9 | Push **Right thumbstick** forward/back (negative check). | **Right stick MUST NOT trigger teleport**; continuous turn MUST remain disabled. | | | |

### 4. Quest Scroll (K1.5)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 10 | Grab the **Quest Scroll** (`QuestScroll`) with either controller Grip. | Scroll unrolls (`QuestScrollView`), quest title/objectives text is crisp and readable at arm's length in VR. | | | |
| 11 | Release Grip while holding the Quest Scroll. | Scroll rolls back up cleanly to its closed state without phantom release errors. | | | |

### 5. Potions — Health & Mana (K5.1–K5.4)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 12 | Reduce player health below max, grab a **Health Potion** (`PotionBottle`), and tilt it near **mouth height**. | `PotionDrinkDetector` / `DrinkGesture` triggers after hold timer (`DrinkHoldTimer`); health increases (`RestoreHealthEffect` → `IHealable`); `PotionConsumeFeedback` plays FX; bottle is consumed **once** (no double-restore). | | | |
| 13 | Reduce player mana below max, grab a **Mana Potion**, and tilt it at **chest / mouth drink zone**. | Drink gesture triggers cleanly at chest/mouth threshold; mana increases (`RestoreManaEffect` → `IManaUser`); consume FX plays; bottle is consumed **once**. | | | |
| 14 | Tilt an **unheld** potion on a table, or hold a potion upside-down far away from the head/chest. | Potion MUST NOT trigger drinking or consume while unheld or outside the drink gesture zone. | | | |

### 6. Player Stats & Damage / Death Hook (K9.1 – Can)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 15 | Apply non-lethal damage via `PlayerStats.TakeDamage(amount)`. | `PlayerStats.Health` decreases by exact applied amount; `HealthChanged` and `Damaged` UnityEvents fire; `IsDead` stays `false`. | | | |
| 16 | Apply lethal damage (`>= Health`) via `PlayerStats.TakeDamage(amount)`, then call `TakeDamage` again while dead. | `Health` clamps to `0`; `IsDead == true`; `PlayerStats.Died` fires **exactly once** (hooked by Can's death/restart flow); `Heal`/`RestoreMana`/`TrySpendMana` return `0`/`false` while dead; `Revive()` restores full health & mana. | | | |

### 7. Workshop → Dungeon Door Transition (K12.1)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 17 | Set non-full health/mana (e.g. `60 HP / 30 MP`), walk/teleport to the Workshop → Dungeon door, and activate it. | `ScreenFader` fades out smoothly; Dungeon scene loads without missing-reference errors; `PlayerStatsSnapshot` carries over `60 HP / 30 MP`; `XROriginPlacement` spawns the XR Origin at the Dungeon `SpawnPoint`; screen fades back in. | | | |

### 8. FPS Monitor & Performance Targets (K12.5)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 18 | Run gameplay with `FrameRateMonitor` (and optional `FrameRateHud`) active in Workshop & Dungeon. | `[FrameRateMonitor]` summaries appear periodically in `Editor.log` / `adb logcat`; `FrameRateHud` follows camera at `~1.0 m`, toggles cleanly, and colors green/yellow/red vs target. | | | |
| 19 | Measure steady-state Quest performance (OVR Metrics / `FrameRateMonitor`). | Meets Quest **72 Hz** target (`>= 72 FPS` avg, `<= 13.89 ms` frame budget, `>= 65 FPS` 1%-low) with no sustained red spikes during teleport, potion FX, or scene transition. | | | |

### 9. Combat & AI Integration (Placeholder – Elif)

| # | Step | Expected Result | Editor (Simulator) Pass/Fail | Quest Pass/Fail | Notes |
|---|---|---|---|---|---|
| 20 | *(Placeholder – Elif)* Trigger enemy aggro and receive an enemy attack. | Enemy AI detects player, plays attack animation/telegraph, and damages player via `IDamageable` (`PlayerStats.TakeDamage`). | | | |
| 21 | *(Placeholder – Elif)* Perform player weapon/spell attack against an enemy. | Spell/ability consumes mana via `IManaUser.TrySpendMana`, deals damage to enemy `IDamageable`, and updates encounter/quest state on enemy defeat. | | | |

### Hub → Wolf Arena → Hub

Open `Assets/LightSouls/Scenes/Hub.unity` for Editor Play Mode; Hub is first in the build scene list. Try grabbing the sword and staff before speaking to the NPC, then walk away mid-conversation and try again. Only dismissing the final line should unlock the rack and open **Kurt Arenası**. Read the optional scroll for the objective.

Take just one weapon and enter the arena. Verify that only that weapon is on the arrival rack. The sword damages wolves on a swing; with the staff held, hold the right trigger, draw a closed inverted triangle, point the staff, and release to cast. Casting spends mana. Let the wolves defeat you once to check that the arena restarts at the entry with the acquired gear and full health/mana.

Defeat all wolves, use **Atölyeye Dön**, and finish the NPC’s follow-up conversation. The reward refills health and mana once; repeat the conversation to confirm it does not reward again. Revisiting the cleared arena should offer the return door without spawning wolves.

For authoring, configure the linked pickup gates and the turn-in event on `HubQuestGiver`, the text on the quest scroll asset, and wave counts/timing on `WaveEncounter`. The tutorial book and boss route are not part of this loop.

### Standalone wolf wave test

Open `Assets/LightSouls/Scenes/WolfWaveTest.unity` and enter Play Mode with a headset or the XR Interaction Simulator. Grab the training sword and defeat the wolves. Select **Wolf Waves** in the Hierarchy to edit **Wave Counts** (default `1`, `3`, `5`) and **Wave Timeout Seconds** (default `45`). Assign at least as many distinct **Spawn Points** as the largest wave. The next wave starts when the current one is defeated or when its timer expires, whichever comes first. Surviving wolves stay in the arena; the victory message appears only after every wolf is defeated.

`WolfWaveSceneTests` is the targeted Play Mode check for the baked navigation, imported run/attack/death states, player and sword damage, wave gating, and victory. It does not simulate XR controller grip input. The scene is not in Build Settings and uses the imported `Assets/Hatogame_new/BossMonsterPack1` art.
