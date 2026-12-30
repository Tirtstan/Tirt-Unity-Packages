# Tirt Render Scaling (`com.tirt.render-scaling`)

A graphics-settings backend for Unity 6.7+ URP upscalers (MetalFX Spatial, DLSS 4, FSR 3, FSR 4, and Bilinear) plus display/resolution helpers.

## Why Use It

- **One clean API across GPU vendors:** Pick a `RenderUpscaler` (`Off`, `Bilinear`, `MetalFxSpatial`, `Fsr3`, `Fsr4`, `Dlss`) and a player-friendly `RenderScalingPreset` (`Quality`, `Balanced`, `Performance`).
- **Safe hardware probing:** Queries supported upscalers once per process and caches the result — avoiding NVIDIA NGX re-initialization that can invalidate live DLSS frames.
- **No dirty URP assets in Git:** `CaptureAuthoredState` / `RestoreAuthoredState` snapshots your URP asset before entering runtime changes and restores it cleanly when exiting Play Mode.
- **Display utilities included:** `VideoDisplayUtility` helps enumerate filtered resolutions, refresh rates, and fullscreen modes for your Video Options menu.

**Skip it if:** You aren't exposing upscaling or render-scale controls in your graphics settings.

## Install

Add to `Packages/manifest.json` (requires URP 17.7+):

```json
"com.tirt.render-scaling": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.render-scaling#render-scaling-v1.0.1"
```

## Quick Start

```csharp
using System.Collections.Generic;
using Tirt.RenderScaling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Snapshot authored URP asset before modifying it in Play Mode
var urpAsset = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
RenderScaling.AuthoredPipelineState snapshot = RenderScaling.CaptureAuthoredState(urpAsset);

// Populate a graphics dropdown with upscalers supported on this machine
IReadOnlyList<RenderUpscaler> supported = RenderScaling.GetSupportedUpscalers();

// Apply the player's choice
if (RenderScaling.IsSupported(RenderUpscaler.MetalFxSpatial))
    RenderScaling.Apply(RenderScalingPreset.Balanced, RenderUpscaler.MetalFxSpatial);

// Restore when shutting down in the Editor
RenderScaling.RestoreAuthoredState(snapshot);
```

## License

[MIT](LICENSE.md) © Tirt
