# Tirt Unity Packages

**Focused, drop-in Unity 6.7+ packages for editor workflow, runtime game systems, debugging, and shipping.**

<p>
  <img alt="Unity 6.7+" src="https://img.shields.io/badge/Unity-6.7%2B-black?logo=unity">
  <a href="LICENSE.md"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-lightgrey"></a>
</p>

This repository is a pick-and-choose UPM monorepo — **you do not need to install everything.** Grab only the packages that solve a real pain point in your project, and leave the rest out.

---

## Packages at a Glance

### Editor Quality of Life

- **[Graph Trackpad](Packages/com.tirt.graph-trackpad/README.md)** (`com.tirt.graph-trackpad`)
  - **What it is:** Natural two-finger trackpad panning and smooth pinch-to-zoom for Shader Graph, VFX Graph, and other GraphView windows.
  - **Why use it:** Fixes Unity's awkward trackpad navigation on MacBooks and stops pinch-to-zoom from accidentally maximizing the Editor tab.
  - **Skip it if:** You only work with a desktop mouse, or don't use Shader Graph / VFX Graph.

- **[Hierarchy Tools](Packages/com.tirt.hierarchy-tools/README.md)** (`com.tirt.hierarchy-tools`)
  - **What it is:** Four small everyday Editor upgrades: filtered Hierarchy component icons, a toolbar Scene Switcher popup, *Move Component to Top*, and one-click missing-script validation across prefabs and scenes.
  - **Why use it:** Cuts down repetitive Hierarchy clutter and catches broken prefab script references before they break a build.
  - **Skip it if:** You already use another paid Hierarchy enhancer or prefer stock Unity.

### Runtime Game Systems

- **[Audio](Packages/com.tirt.audio/README.md)** (`com.tirt.audio`) · *needs `com.tirt.core`*
  - **What it is:** A lightweight audio layer with pooled sound effects, reusable sound cues (with voice limits & cooldowns), beat-synced music transitions, smooth unscaled-time crossfades, and linear-to-decibel mixer slider helpers.
  - **Why use it:** Stops overlapping hits from blowing out your speakers, keeps audio working cleanly while paused (`Time.timeScale == 0`), and removes per-sound boilerplate without needing FMOD/Wwise.
  - **Skip it if:** You're using FMOD or Wwise, or your game only plays a handful of simple one-shot clips.

- **[Screen Shake](Packages/com.tirt.screenshake/README.md)** (`com.tirt.screenshake`)
  - **What it is:** A camera-shake mixer that balances overlapping impacts by priority, scales down background noise in busy scenes, caps maximum intensity, and hooks into an accessibility slider. Works standalone or with Cinemachine 3.
  - **Why use it:** Raw additive shakes turn chaotic multiplayer or action scenes into motion sickness. Mixing lets big player moments stay punchy while quieter background shakes duck out of the way.
  - **Skip it if:** Your game only triggers rare, isolated camera shakes that never overlap.

- **[Haptics](Packages/com.tirt.haptics/README.md)** (`com.tirt.haptics`) · *needs Input System*
  - **What it is:** Priority-based controller rumble mixing with reusable ScriptableObject curves, per-player gamepad routing, and pause-time UI-only muting.
  - **Why use it:** Unity's raw `SetMotorSpeeds` overwrites whatever else was rumbling. This lets hits, continuous charges, and menu clicks coexist cleanly on one or multiple local controllers.
  - **Skip it if:** Your game doesn't support gamepads or controller rumble.

- **[Render Scaling](Packages/com.tirt.render-scaling/README.md)** (`com.tirt.render-scaling`) · *needs URP*
  - **What it is:** A graphics-options backend for Unity 6.7 URP upscalers (MetalFX Spatial, DLSS, FSR 3, FSR 4, Bilinear) plus display/resolution helpers.
  - **Why use it:** Handles hardware capability detection safely (only probing once so NVIDIA NGX/DLSS doesn't invalidate live frames) and automatically restores your URP asset when exiting Play Mode so Git stays clean.
  - **Skip it if:** You aren't exposing upscaling or resolution-scale controls in your graphics menu.

- **[Scene Flow](Packages/com.tirt.scene-flow/README.md)** (`com.tirt.scene-flow`) · *needs `com.tirt.core`*
  - **What it is:** Async scene loading built on Unity 6.7 `Awaitable`, with double-load protection, pre/post transition hooks, and a built-in UI Toolkit fade screen that works while paused.
  - **Why use it:** Prevents double-click scene reloads, stale fade-outs, and stuck loading screens without pulling in a heavyweight scene framework.
  - **Skip it if:** You're only using `SceneManager.LoadScene` directly or letting Netcode manage all scene transitions.

- **[Input Layouts](Packages/com.tirt.input-layouts/README.md)** (`com.tirt.input-layouts`) · *needs Input System*
  - **What it is:** Zero-code Input System controller definitions for third-party gamepads Unity doesn't recognize as `<Gamepad>` on macOS (such as 8BitDo Ultimate 2C Wireless over Bluetooth and virtual Xbox 360 HID bridges).
  - **Why use it:** Makes affected controllers work immediately with standard `<Gamepad>` bindings and Xbox prompts, with zero references in your game code.
  - **Skip it if:** You aren't supporting macOS gamepad play or haven't run into unrecognized HID controllers.

### Debugging, Feedback & Shipping

- **[Debug Panel](Packages/com.tirt.debug-panel/README.md)** (`com.tirt.debug-panel`) · *needs `com.tirt.core` + `com.psydack.uimgui`*
  - **What it is:** A toggleable in-game developer menu (Dear ImGui) with searchable tabs, HiDPI scaling, custom hotkeys, and built-in Logs, Performance, and Scene Switcher tabs.
  - **Why use it:** Lets you add cheat buttons, state inspectors, and diagnostics in a few lines of code without building temporary Unity UI prefabs.
  - **Skip it if:** You don't want Dear ImGui (`uimgui`) in your project or already have an in-game dev console.

- **[User Reporting](Packages/com.tirt.user-reporting/README.md)** (`com.tirt.user-reporting`) · *needs `com.tirt.core` + Newtonsoft JSON*
  - **What it is:** An in-game bug & feedback backend that captures screenshots, console logs, system info, and crash/unclean-exit summaries and posts them straight to a Discord Forum channel.
  - **Why use it:** Gives playtesters a reliable in-game bug button — complete with offline disk retry if a post fails, anti-spam cooldowns, and a separate git-ignored Editor dev webhook so test reports never spam your live server.
  - **Skip it if:** You already use Unity Cloud Diagnostics, Backtrace, Sentry, or another crash/feedback portal.

- **[SteamPipe & Build Utilities](Packages/com.tirt.steampipe/README.md)** (`com.tirt.steampipe`) · *Editor only, needs `com.tirt.core`*
  - **What it is:** Editor utilities for uploading builds to Steam via SteamCMD, cleaning out `DoNotShip` folders before upload, stamping build versions safely, and working with Unity 6.7 Build Profiles.
  - **Why use it:** Replaces brittle hand-edited `.vdf` scripts and manual SteamCMD terminal commands with repeatable, logged Editor uploads — without ever storing your Steam credentials inside the project.
  - **Skip it if:** You aren't shipping on Steam or already automate uploads purely in CI.

- **[Unity Agent Kit](Packages/com.tirt.unity-agent-kit/README.md)** (`com.tirt.unity-agent-kit`) · *needs `com.tirt.core` + Newtonsoft JSON*
  - **What it is:** Structured JSON performance capture sessions, mechanical code/scene contract checks (missing scripts, unrouted AudioSources, debug objects left in release scenes), and prefab auditing helpers.
  - **Why use it:** Built for repeatable regression checks and AI-assisted Unity workflows where scripts or agents need clean machine-readable frame timings and project audits.
  - **Skip it if:** You only profile interactively with the Unity Profiler window.

### Shared Foundation

- **[Core](Packages/com.tirt.core/README.md)** (`com.tirt.core`)
  - **What it is:** A small dependency-free set of everyday runtime helpers shared by several packages above — domain-reload-safe singletons, deterministic seeded random streams, launch-argument parsing, Smart Strings plural formatting, and cross-platform file pickers.
  - **Why use it:** Install it whenever another package lists `com.tirt.core` as a dependency, or on its own if you want lightweight runtime utilities without a giant kitchen-sink framework.

---

## How to Install

Add only the packages you want to `Packages/manifest.json` using Unity's Git subpath syntax, pinned to a release tag:

```json
{
  "dependencies": {
    "com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1",
    "com.tirt.audio": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.audio#audio-v1.0.1",
    "com.tirt.screenshake": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.screenshake#screenshake-v1.0.1"
  }
}
```

Or via **Window › Package Manager › + › Install package from git URL…** using the URL from any package's README.

> **Note on Git dependencies:** Unity Package Manager does not automatically download other Git URLs listed in a package's `dependencies`. If a package notes *needs `com.tirt.core`* (or `com.psydack.uimgui` for `com.tirt.debug-panel`), add that Git URL to `manifest.json` too. Official Unity packages (`com.unity.inputsystem`, URP, Newtonsoft JSON, etc.) resolve automatically.

---

## Companion Packages

Larger standalone frameworks live in their own repositories:

- **[Sentinal](https://github.com/Tirtstan/Sentinal)** — Layered menus, Back routing, focus memory, action-map switching, and local-multiplayer UI for UI Toolkit and uGUI.
- **[Input-Hints](https://github.com/Tirtstan/Input-Hints)** — Dynamic device-aware button and key prompts for UI Toolkit and uGUI.
- **[UIToolkit-MVVM](https://github.com/Tirtstan/UIToolkit-MVVM)** — Minimal Unity 6.7+ `Unity.Properties` ViewModel & presenter helpers for UI Toolkit.
- **[Compass](https://github.com/Tirtstan/Compass)** — Directional stick and D-pad focus navigation for uGUI.
- **[Alchemy-NGO](https://github.com/Tirtstan/Alchemy-NGO)** — Alchemy Inspector support for Netcode for GameObjects.
- **[LitMotion-Flexalon](https://github.com/Tirtstan/LitMotion-Flexalon)** — LitMotion animation adapters for Flexalon layouts.

## License

[MIT](LICENSE.md) © Tirt
