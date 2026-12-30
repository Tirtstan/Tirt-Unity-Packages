# Tirt Haptics (`com.tirt.haptics`)

A priority-based dual-motor controller rumble mixer with reusable curve assets, per-player gamepad routing, and pause-time UI-only muting.

## Why Use It

Calling Unity's `Gamepad.SetMotorSpeeds()` directly from multiple scripts causes every new rumble to clobber the last one — or get stuck vibrating forever if a script stops early. `Tirt.Haptics` handles the mixing for you:

- **Reusable rumble assets:** Author low- and high-frequency curves in **Create › Tirt › Haptics › Haptic Profile** (or implement `IHapticProfile` in code).
- **Priority ducking & continuous effects:** Heavy impacts duck subtle background rumbles, and continuous holds (like charging an attack) can update intensity live via a `HapticHandle`.
- **Multi-player ready:** `HapticRouter` keeps a separate mixer and gamepad output per player route, lifts faint outputs above your controller's motor activation floor, and supports `uiOnly: true` while paused so menu clicks still feel crisp while gameplay rumble stops.

**Skip it if:** Your game doesn't support gamepads or controller vibration.

## Install

Add to `Packages/manifest.json` (requires `com.unity.inputsystem`):

```json
"com.tirt.haptics": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.haptics#haptics-v1.0.1"
```

## Quick Start

```csharp
using Tirt.Haptics;
using UnityEngine;
using UnityEngine.InputSystem;

var router = new HapticRouter();
router.BindGamepad(routeId: 0, Gamepad.current);

// Trigger a one-shot authored HapticProfileAsset
router.Play(routeId: 0, impactProfile, strength: 0.9f);

// Start and modulate a continuous rumble
HapticHandle charge = router.StartContinuous(routeId: 0, chargeProfile, strength: 0.3f);
router.UpdateContinuous(charge, strength: 0.8f);
router.Stop(charge);

// Call once per frame from your manager's Update()
router.Tick(Time.unscaledTime, uiOnly: isGamePaused);
```

## License

[MIT](LICENSE.md) © Tirt
