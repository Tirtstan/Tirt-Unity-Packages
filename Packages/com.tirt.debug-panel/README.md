# Tirt Debug Panel (`com.tirt.debug-panel`)

A toggleable in-game developer debug overlay powered by Dear ImGui (`uimgui`), with searchable categorized tabs, HiDPI scaling, hotkeys, and built-in diagnostics.

## Why Use It

- **Add dev tools in minutes:** Implement `IDebugDrawer` on any MonoBehaviour or plain C# class and it shows up as a searchable tab, with no temporary Unity UI prefabs required.
- **Useful out of the box:** Ships with **Logs** (thread-safe console buffer with filtering), **Performance** (FPS & memory), and **Scenes** (quick scene switcher).
- **HiDPI-safe:** Scales cleanly across Retina/4K/1080p screens without triggering ImGui 1.92 font-atlas thrashing, and remembers your preferred scale and last tab.

**Skip it if:** You don't want Dear ImGui (`com.psydack.uimgui`) in your project, or you already have an in-game developer console.

## Install

Add `com.tirt.core`, `com.psydack.uimgui`, and `com.tirt.debug-panel` to `Packages/manifest.json`:

```json
"com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1",
"com.psydack.uimgui": "https://github.com/Tirtstan/uimgui.git#2d7693c3dff6279508918883d16c57b0b8d21e18",
"com.tirt.debug-panel": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.debug-panel#debug-panel-v1.0.1"
```

## Quick Start

1. Add a `UImGui` component and a `DebugPanelHost` component to a persistent bootstrap GameObject (default toggle key: **F8**).
2. Add a custom tab either as a scene component or via `DebugPanelRegistry.Register`:

```csharp
using ImGuiNET;
using Tirt.DebugPanel;

[DebugDrawer("Gameplay", Order = 10, Description = "Spawn items and tweak live match rules.")]
public sealed class GameplayCheatsDrawer : IDebugDrawer
{
    public string DebugTabName => "Cheats";

    public void DrawDebugImGui()
    {
        if (ImGui.Button("Heal Player"))
            Player.Local.RestoreFullHealth();
    }
}
```

## License

[MIT](LICENSE.md) © Tirt
