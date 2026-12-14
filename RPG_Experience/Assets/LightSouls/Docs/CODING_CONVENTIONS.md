# LIGHTSOULS – Coding Conventions

Unity 6000.0.71f1 · URP · XR Interaction Toolkit 3.4.1 · Input System only · OpenXR.

## Principles
- **SOLID, readability first.** Small classes with one job. Prefer composition (several small components) over one big component.
- Depend on **interfaces** where systems meet (`IDamageable`, `IHealable`, `IManaUser` in `LightSouls.Player`).
- New behaviour = new class (e.g. a new `PotionEffect` asset), not a new `switch` case (open/closed).
- Logic that does not need a scene goes into **plain C# / static classes** so it can be unit-tested.
- No magic numbers in code: expose tunables as `[SerializeField]` with `[Tooltip]`, `[Min]`, `[Range]`.

## Style
- Namespace `LightSouls.<Area>` (`Player`, `Interaction`, `Locomotion`, `Quest`, `Potions`, `World`, `Performance`); editor code `LightSouls.EditorTools`.
- One public type per file, file name = type name.
- Private serialized fields: `[SerializeField] float m_MaxHealth = 100f;` (Unity/XRI `m_` style). Private non-serialized: `m_Name`. Static: `s_Name`. Constants: `k_Name`.
- Public API: PascalCase properties/methods. Events: `UnityEvent` when designers wire them in the Inspector, C# `event Action` for code-only.
- Subscribe in `OnEnable`, unsubscribe in `OnDisable`. Cache `GetComponent` in `Awake`.
- `<summary>` doc comment on every class, starting with the OpenProject task id it belongs to (e.g. `K5.1 – ...`).
- Unity 6 APIs: `Rigidbody.linearVelocity` (not `velocity`), `FindFirstObjectByType` / `FindAnyObjectByType` (not `FindObjectOfType`).

## XRI 3.4.1 namespaces
- `UnityEngine.XR.Interaction.Toolkit` (event args such as `SelectEnterEventArgs`)
- `UnityEngine.XR.Interaction.Toolkit.Interactables` (`XRGrabInteractable`, `XRBaseInteractable`)
- `UnityEngine.XR.Interaction.Toolkit.Interactors` (`XRBaseInputInteractor.SendHapticImpulse`)
- `UnityEngine.XR.Interaction.Toolkit.Locomotion.{Teleportation,Turning,Movement,Comfort}`
- Starter Assets sample: `UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets` (editor assembly only)

## Folders & assemblies
| Folder | Assembly |
|---|---|
| `Assets/LightSouls/Scripts/**` | `LightSouls.Runtime` |
| `Assets/LightSouls/Editor/**` | `LightSouls.Editor` (editor only, may reference Starter Assets) |
| `Assets/LightSouls/Tests/EditMode` | `LightSouls.Tests.EditMode` |
| `Assets/LightSouls/Tests/PlayMode` | `LightSouls.Tests.PlayMode` |
| `Assets/LightSouls/Data`, `Prefabs`, `Scenes`, `Docs` | assets |

Editor menu items live under `LightSouls/...`. Editor tools that change scenes must use `Undo` and mark the scene dirty.

## Git (team flow)
`main` (prod) → `development` → `feature/<TaskId>-<short-name>` → merged back into `development` with `--no-ff`.
Commit message: `K5.1: Detect drinking gesture for held potions (OP #76)`.
