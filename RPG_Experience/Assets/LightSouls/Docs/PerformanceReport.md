# LIGHTSOULS – Performance Report (K12.5)

## 1. Target Metrics (Meta Quest)

| Mode | Target FPS | Frame Budget | Minimum 1%-Low Target | Max Acceptable Spike |
|---|---|---|---|---|
| **Quest 72 Hz (Default)** | 72 FPS | **13.89 ms** | >= 65 FPS | <= 20.0 ms (occasional scene load only) |
| **Quest 90 Hz (Optional)** | 90 FPS | **11.11 ms** | >= 82 FPS | <= 15.0 ms |

Runtime components:
- `LightSouls.Performance.FrameTimeStats` – plain C# rolling-window calculator (zero per-frame allocations).
- `LightSouls.Performance.FrameRateMonitor` – samples `Time.unscaledDeltaTime`, resolves `XRDevice.refreshRate` (falls back to `72` FPS), and emits periodic `[FrameRateMonitor]` `Debug.Log` summaries.
- `LightSouls.Performance.FrameRateHud` – optional world-space `TextMeshPro` display following the camera at `~1.0 m`, color-coded green (`>= 95%` target), yellow (`>= 75%` target), red (`< 75%` target).

---

## 2. How to Profile

### Unity Editor / PCVR
1. Open **Window → Analysis → Profiler** (`Ctrl+7`). Record **CPU Usage**, **Rendering**, and **Memory** modules during active gameplay (locomotion, grabbing, potion drinking, combat).
2. Open **Window → Analysis → Frame Debugger** to inspect per-pass draw calls, shadow passes, transparent overdraw, and SRP Batcher breaks.
3. Toggle the **Game View → Stats** overlay to check real-time `Batches`, `SetPass calls`, `Tris`, and `Verts`.
4. Attach `FrameRateMonitor` (and optionally `FrameRateHud`) to the XR Origin or a manager object; read `[FrameRateMonitor]` lines directly in **Console** / `%LOCALAPPDATA%\Unity\Editor\Editor.log`.

### Meta Quest Device (Android)
1. **OVR Metrics Tool**: enable on-headset overlay for `FPS`, `App CPU/GPU Time`, `Stale Frames`, `Tear`, and `Thermal/Clock` levels.
2. **adb logcat**: stream `[FrameRateMonitor]` periodic summaries from the headset:
   ```bash
   adb logcat -s Unity | findstr FrameRateMonitor
   ```
3. **RenderDoc / Snapdragon Profiler**: capture a single frame on-device via USB to audit Quest tile-memory loads/stores, MSAA resolve cost, and fragment shader complexity.

---

## 3. Quest VR Optimization Checklist

### Scene & Rendering Budgets (per eye / single-pass instanced)
- [ ] **Draw Calls / Batches**: <= 100–150 (keep SRP Batcher unbroken; share URP Lit/SimpleLit shaders & materials).
- [ ] **SetPass Calls**: <= 50–80.
- [ ] **Triangles**: <= 300k–500k visible triangles (use LODs + Occlusion Culling in Workshop & Dungeon).
- [ ] **Lights & Shadows**: 1 directional realtime shadow light max; bake static lighting where possible; disable realtime shadows on point/spot torches (use baked/mixed or emissive + light probes).
- [ ] **Transparency & Particles**: keep potion / spell particle overdraw compact; disable `Cast Shadows` and `Receive Shadows` on small VFX and UI.

### Project URP & OpenXR Configuration Audit
Audited from current project settings (`Assets/Settings/Project Configuration/` & `Assets/XR/Settings/`):

| Setting | Target (Quest) | `Performance URP Config` | `Quality URP Config` | Status |
|---|---|---|---|---|
| **MSAA** | `4x` | `4` | `4` | OK |
| **HDR** | `Off` (0) | `Off` (`0`) | `On` (`1`) | OK on Performance |
| **Render Scale** | `1.0` | `1.0` | `1.0` | OK |
| **SRP Batcher** | `On` (1) | `On` (`1`) | `On` (`1`) | OK |
| **Depth / Opaque Texture** | `Off` (0) | `Off` / `Off` | `Off` / `Off` | OK |
| **Additional Lights** | `Off` or limited Vertex | `Disabled` (`0`) | `Per Pixel` (`4` max) | OK on Performance |
| **Main Light Shadowmap** | `1024`–`2048` | **`4096`** | `4096` | **WARN – Lower to 1024/2048 for Quest** |
| **Shadow Distance / Cascades** | `<= 15 m`, `1` cascade | `2.5 m`, `1` cascade | `10 m`, `1` cascade | OK |
| **Stereo Render Mode** | `Single-Pass Instanced` | Android OpenXR: `1` (Single-Pass Instanced) | Standalone OpenXR: `0` (Multi-Pass) | Android OK; consider Single-Pass for PCVR |

---

## 4. Captured Results Table

> Static baseline for `SampleScene.unity` was audited directly from scene assets (`1` Light, `25` PrefabInstances, `1` MeshRenderer, `2` SkinnedMeshRenderers, `1` Canvas). Live PlayMode FPS/DrawCall numbers are marked `TBD` because `SampleScene.unity` was not modified directly; attach `FrameRateMonitor` during PlayMode / Profiling to populate the live numbers.

| Environment / Scene | Target FPS | Avg FPS | 1%-Low FPS | Max Frame Time (ms) | Draw Calls | SetPass Calls | Triangles | Notes |
|---|---|---|---|---|---|---|---|---|
| **Editor (`SampleScene`)** | 72 | *TBD (PlayMode)* | *TBD (PlayMode)* | *TBD (PlayMode)* | *TBD* | *TBD* | *TBD* | Static audit: 1 Light, 25 PrefabInstances, 1 MeshRenderer, 2 SkinnedMeshRenderers, 1 Canvas |
| **Quest (72 Hz) – Workshop** | 72 | | | | | | | |
| **Quest (72 Hz) – Dungeon** | 72 | | | | | | | |
| **Quest (90 Hz) – Workshop** | 90 | | | | | | | |
| **Quest (90 Hz) – Dungeon** | 90 | | | | | | | |
