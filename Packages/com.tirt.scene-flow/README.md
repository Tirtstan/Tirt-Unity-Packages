# Tirt Scene Flow (`com.tirt.scene-flow`)

A clean, lightweight async scene transition service built on Unity 6.7 `Awaitable`, with double-load guards, transition hooks, and a built-in unscaled-time UI Toolkit fade overlay.

## Why Use It

- **Prevents double-load bugs:** Ignores duplicate clicks while a transition is already running and validates that the target scene is actually in Build Settings.
- **No stuck loading screens:** Tracks presentation versions so an old fade-out can never hide a newer transition, and supports holding the screen covered until your next scene finishes initializing (`autoHideOverlay: false`).
- **Works while paused:** The included `UIToolkitFadeOverlay` (built for Unity 6.7 `PanelRenderer`) fades in unscaled time, so returning to the Main Menu from a paused game (`Time.timeScale == 0`) stays silky smooth.
- **Extensible:** Plug in custom fade UIs via `ILoadingOverlay` or run pre/post async cleanup via `ISceneTransitionHook`.

**Skip it if:** Direct `SceneManager.LoadScene` calls already cover your needs, or your networking framework owns every scene load.

## Install

Add `com.tirt.core` and `com.tirt.scene-flow` to `Packages/manifest.json`:

```json
"com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1",
"com.tirt.scene-flow": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.scene-flow#scene-flow-v1.0.1"
```

## Quick Start

1. Add `SceneFlowService` to a persistent bootstrap GameObject.
2. Optionally add `UIToolkitFadeOverlay` alongside a Unity 6.7 `PanelRenderer` and wire it into `SceneFlowService`'s `overlayBehaviour` field.
3. Load scenes from anywhere:

```csharp
using Tirt.SceneFlow;

// Simple fire-and-forget transition with fade out/in
SceneFlowService.Instance.LoadScene("Gameplay");

// Or await completion in an async method
bool loaded = await SceneFlowService.Instance.TryLoadSceneAsync("MainMenu");
```

## License

[MIT](LICENSE.md) © Tirt
