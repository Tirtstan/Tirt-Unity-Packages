# Tirt Screen Shake (`com.tirt.screenshake`)

A camera-shake mixer that keeps overlapping impacts readable and punchy instead of stacking into motion sickness.

## Why Use It

In fast action or multiplayer games, triggering raw additive camera shakes causes overlapping explosions and hits to turn the screen into unreadable jitter. `ScreenShakeMixer` solves that by mixing shakes across four priority channels:

- **Priority ducking:** Important player impacts (`LocalCombat`) automatically duck quieter background or environmental shakes.
- **Crowd scaling:** Scales down background activity (`OtherCombat`) by `1 / sqrt(n)` as scenes get busier.
- **Soft ceiling & floor:** Caps total shake energy while keeping a tiny floor so big events still register.
- **Accessibility ready:** Plug in your game's Screen Shake intensity slider via `ScreenShakeMixer.AccessibilityScaleProvider`.
- **Optional bridges:** Auto-enables a Cinemachine 3 impulse helper (`ScreenShakeCinemachine`) when Cinemachine is installed, and a live tuning tab when `com.tirt.debug-panel` is installed.

**Skip it if:** Your game only plays occasional, non-overlapping shakes where a single Cinemachine impulse is already enough.

## Install

Add to `Packages/manifest.json`:

```json
"com.tirt.screenshake": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.screenshake#screenshake-v1.0.1"
```

## Quick Start

Create a tuning asset via **Create › Tirt › Screen Shake › Mix Profile** (optional), apply it at startup, and route shakes through the mixer:

```csharp
using Tirt.ScreenShake;
using Unity.Cinemachine;
using UnityEngine;

// Startup: hook up your options slider (0 = off, 1 = full)
ScreenShakeMixer.AccessibilityScaleProvider = () => playerSettings.ScreenShakeIntensity;

// With Cinemachine 3:
ScreenShakeCinemachine.Play(ScreenShakeChannel.LocalCombat, impulseSource, Vector3.down * 0.6f);

// Or standalone (2D / custom camera):
float mixedAmplitude = ScreenShakeMixer.MixAmplitude(ScreenShakeChannel.World, amplitude: 0.4f, duration: 0.25f);
```

## License

[MIT](LICENSE.md) © Tirt
