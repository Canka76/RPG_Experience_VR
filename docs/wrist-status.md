# Wrist status test scene

1. Open `Assets/LightSouls/Scenes/WristStatusTest.unity` in Unity `6000.0.71f1` and enter Play Mode.
2. Turn the left wrist toward you to see health and mana. The scene starts at 75 health and 50 mana out of 100. Regeneration is disabled in this scene so the bars remain stable between checks.
3. Select **XR Origin (XR Rig)**. In **Player Stats → Wrist Status Test Controls**, enter a value and select **Apply Health** or **Apply Mana**. These inspector controls are available only in this scene during Play Mode.
4. To check reactivation, deactivate **WristStatus**, change a value, then reactivate it. Both bars should immediately show the latest values.

The scene uses the same `PlayerStats` events as gameplay. The panel has no raycast targets or input bindings. It is not in the build scene list, and the gameplay scenes are unchanged.

Run `WristStatusSceneSmokeTests` in the Unity Test Runner (**PlayMode**) for a headsetless check. XR Interaction Toolkit disables untracked controller objects; the test reactivates the left controller in its isolated scene to exercise the real view. For a headsetless editor preview, reactivate **Left Controller** in Play Mode and select **WristStatus** in the Scene view. Use a connected headset to verify the wrist placement and readability in VR.

Verified in Unity `6000.0.71f1`: the targeted Play Mode smoke test passed (1/1), covering initial and clamped fills, an in-flight retarget with scaled time paused, reactivation, and left-controller motion. Headset readability was not tested.
