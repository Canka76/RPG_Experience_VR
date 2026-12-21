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
Audited after G1 tiered configuration (`Assets/Settings/Project Configuration/`, `Assets/LightSouls/Rendering/`, `ProjectSettings/QualitySettings.asset`, & `Assets/XR/Settings/`):

| Setting | Target (Quest) | `Performance URP Config` (`Low` / Android) | `Quality URP Config` (`Ultra` / Standalone) | Status |
|---|---|---|---|---|
| **MSAA** | `4x` | `4` | `4` | OK |
| **HDR** | `Off` (0) | `Off` (`0`) | `On` (`1`) | OK |
| **Render Scale** | `1.0` | `1.0` | `1.0` | OK |
| **SRP Batcher** | `On` (1) | `On` (`1`) | `On` (`1`) | OK |
| **Depth / Opaque Texture** | `Off` (0) | `Off` / `Off` | `Off` / `Off` | OK |
| **Additional Lights** | Limited Vertex | `Per Vertex` (`2`), limit `2`, shadows `Off` | `Per Pixel` (`1`), limit `4`, shadows `On` (`2048` atlas) | OK |
| **Main Light Shadowmap** | `1024`–`2048` | `2048` (soft `Low`) | `4096` (soft `High`) | OK |
| **Shadow Distance / Cascades / Bias** | `<= 20 m`, `1` cascade | `20 m`, `1` cascade, depth `1` / normal `1` | `40 m`, `4` cascades (`0.067, 0.2, 0.467`), depth `1` / normal `1` | OK |
| **Reflection Probes** | Off on Quest | Blending `Off`, Box Projection `Off` | Blending `On`, Box Projection `On` | OK |
| **Renderer Post-Processing / SSAO** | Off on Quest | `Android Preset`: post-processing `Off` | `Standalone Preset`: post-processing `On`, `SSAO` (`DepthNormals`, intensity `0.6`, radius `0.3`, downsample `Off`, after-opaque `Off`) | OK |
| **Global Volume Profile** | N/A | None | `PC_GlobalVolume.asset` (`ACES`, Bloom `0.3/1.1/0.6`, ColorAdjustments `0/+8/+6`, WhiteBalance `0/0`; not yet placed in scenes) | Ready (Phase 4) |
| **QualitySettings (LOD / Aniso / Mip Streaming)** | Low default | Default `Low`: `lodBias 1`, `aniso Enable (1)`, `mipLimit 0`, streaming `On` (`256 MB`) | Default `Ultra`: `lodBias 2`, `aniso ForcedOn (2)`, `mipLimit 0`, streaming `On` (`512 MB`) | OK |
| **Stereo Render Mode** | `Single-Pass Instanced` | Android OpenXR: `1` (Single Pass Instanced) | Standalone OpenXR: `1` (Single Pass Instanced) | OK |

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
