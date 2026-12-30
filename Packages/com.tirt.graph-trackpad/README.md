# Tirt Graph Trackpad (`com.tirt.graph-trackpad`)

Natural two-finger trackpad panning and native macOS pinch-to-zoom for Shader Graph, VFX Graph, and other Unity GraphView editor windows.

## Why Use It

- **Pan like a native Mac app:** Two-finger drag pans smoothly instead of jumping straight into zoom.
- **Pinch without breaking your layout:** Includes a tiny universal (`arm64` + `x86_64`) macOS native plugin that consumes `NSEventTypeMagnify` over GraphView windows, preventing Unity from accidentally maximizing the tab when you pinch.
- **Mouse-friendly:** Auto-detects mouse wheel vs. trackpad gestures, and supports `Cmd`/`Ctrl` + scroll wheel zooming.

**Skip it if:** You only develop with a traditional mouse, or you don't edit Shader Graph / VFX Graph windows.

## Install

Add to `Packages/manifest.json`:

```json
"com.tirt.graph-trackpad": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.graph-trackpad#graph-trackpad-v1.0.1"
```

## Usage

Works automatically as soon as it's installed. To tweak sensitivity, inversion, or enable/disable features, open:

- **Preferences › Tirt › Graph Trackpad Navigation** (or **Tools › Tirt › Graph Trackpad Navigation**)

> The macOS native source lives in `Native~/MacGraphTrackpad.m` with a build script in `Native~/build.sh` if you ever want to inspect or rebuild `libMacGraphTrackpad.dylib` yourself.

## License

[MIT](LICENSE.md) © Tirt
