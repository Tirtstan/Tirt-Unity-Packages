# Tirt SteamPipe & Build Utilities (`com.tirt.steampipe`)

Editor-only helpers for publishing Unity 6.7+ builds to Steam via SteamCMD and keeping release builds clean, version-stamped, and repeatable.

## Why Use It

- **One-click Steam uploads without hand-edited VDFs:** `SteamPipePublisher` generates depot/app `.vdf` scripts on the fly, runs `steamcmd`, streams progress and upload stats into Unity, and supports dry-run previews before pushing live.
- **No credentials in your project:** Authentication stays exclusively inside your own local SteamCMD installation; only your App ID and Depot IDs live in an asset (`SteamPipeTargetConfigSO`) or your own `ISteamPipeTargetConfig` implementation.
- **Automatic build hygiene:** `SteamPipeContentSanitizer` strips `*_BurstDebugInformation_DoNotShip`, `*_BackUpThisFolder_ButDontShipItWithYourGame`, and stray root `.ini` files before uploading.
- **Release pipeline helpers included:** Unity 6.7 `BuildProfileEditorUtility`, scoped `BuildVersionStamper` & `BuildCodeVariantStamper` (automatically restoring `ProjectSettings` after a build), `RoslynPluginImportPostprocessor`, and `WebGLShaderStripper`.

**Skip it if:** You aren't shipping on Steam or handle all Steam uploads exclusively in an external CI pipeline.

## Install

Add `com.tirt.core` and `com.tirt.steampipe` to `Packages/manifest.json`:

```json
"com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1",
"com.tirt.steampipe": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.steampipe#steampipe-v1.0.1"
```

## Quick Start

1. Install Valve's SteamCMD locally and sign in once with your Steam build account.
2. Create a target asset via **Create › Tirt › SteamPipe › Target Config** and enter your Steam App ID and platform Depot IDs (or implement `ISteamPipeTargetConfig` on your own build recipe asset).
3. Configure your local SteamCMD path and build account name via `SteamPipeUserSettings` (stored per-machine in `EditorPrefs`, never committed to Git).
4. Trigger verified uploads from your Editor build window:

```csharp
using Tirt.SteamPipe;

if (SteamPipePublisher.CanStartUploadWithDialogs(targetConfig))
    SteamPipePublisher.RequestUpload(targetConfig, buildOutputPath);
```

## License

[MIT](LICENSE.md) © Tirt
