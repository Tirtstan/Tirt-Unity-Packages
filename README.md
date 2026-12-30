# Tirt Unity Packages

Private Unity 6.7+ UPM monorepo for battle-tested reusable game-dev packages, verified against **Get Rammed** and **UnityStarterTemplate**.

Install any package by pinning its subpath and tag in `Packages/manifest.json`:

```json
"com.tirt.<name>": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.<name>#<name>-v1.0.0"
```

## Wave 1 — Core & Everyday Utilities

| Package | Tag | Scope | Summary |
| --- | --- | --- | --- |
| `com.tirt.core` | `core-v1.0.0` | Runtime | `StaticInstance`/`Singleton`/`PersistentSingleton` (virtual `OnDestroy`, Domain-Reload-Disabled safe), `DontDestroyOnLoad`, `SceneSO`, `SeededRandomRegistry<TStream>`, `Spawner`, `BuildVersionUtility`, `LaunchArguments`, `ColorExtensions`, `Vector3Extensions`, `UiTextFormatter`, `FileBrowser`. |
| `com.tirt.graph-trackpad` | `graph-trackpad-v1.0.0` | Editor | Native macOS two-finger pan & pinch zoom in Shader Graph / VFX Graph (`NSEventTypeMagnify` consumption preventing tab-maximize + mouse/trackpad auto-detect). |
| `com.tirt.hierarchy-tools` | `hierarchy-tools-v1.0.0` | Editor | Hierarchy prefab-type icons, Scene Switcher toolbar popup, Move Component to Top, and Prefab missing-script validator. |
| `com.tirt.debug-panel` | `debug-panel-v1.0.0` | Runtime | Modular Dear ImGui (`com.psydack.uimgui`) debug host with DPI-safe ImGui 1.92 scaling, category tabs, search, thread-safe `DebugLogBuffer`, `LogViewerDrawer`, `PerformanceStatsDrawer`, and `BuiltInSceneSwitcherDrawer`. |
| `com.tirt.screenshake` | `screenshake-v1.0.0` | Runtime | Channel-based screen shake mixer with priority ducking, crowd scaling, accessibility scaling, plus optional Cinemachine 3 (`tirt.screenshake.Cinemachine`) and Debug Panel (`tirt.screenshake.DebugPanel`) bridges. |
| `com.tirt.audio` | `audio-v1.0.0` | Runtime | Unity 6.7 `AudioResource`-native `SoundCueSO`, single-loop `AudioPoolService`, DSP-scheduled `MusicSequencePlayer`, unscaled-time `MusicDirector`, `AudioMixerSettings` (linear↔dB & snapshots), `AudioServiceHost`, and optional Debug Panel drawer. |

## Wave 2 — Systems, Diagnostics & Release Pipelines

| Package | Tag | Scope | Summary |
| --- | --- | --- | --- |
| `com.tirt.render-scaling` | `render-scaling-v1.0.0` | Runtime | Unity 6.7 URP upscaler orchestration (`Off`, `Bilinear`, `MetalFxSpatial`, `Fsr3`, `Fsr4`, `Dlss`) with single-probe NGX safety, authored-state capture/restore, and `VideoDisplayUtility`. |
| `com.tirt.scene-flow` | `scene-flow-v1.0.0` | Runtime | Unity 6.7 `Awaitable`-based `SceneFlowService` with double-load rejection, presentation versioning, `ISceneTransitionHook`, and unscaled-time UI Toolkit `UIToolkitFadeOverlay` (`PanelRenderer`). |
| `com.tirt.haptics` | `haptics-v1.0.0` | Runtime | Priority-ducked dual-motor `HapticMixer`, `IHapticProfile`/`HapticProfileAsset`, `DualMotorHapticOutput`, and multi-route `HapticRouter`. |
| `com.tirt.user-reporting` | `user-reporting-v1.0.0` | Runtime + Editor | Discord Forum bug/feedback sender (unscaled-time simulation, strict 6,000-char embed cap), disk retry `ReportOutbox`, unclean-exit/crash detection (`SessionExitTracker`), thread-safe `ConsoleLogCollector`, HiDPI `ScreenshotCollector`, `IReportContextProvider`, and git-ignored Editor Dev Forum settings. |
| `com.tirt.unity-agent-kit` | `unity-agent-kit-v1.0.0` | Runtime + Editor | Reusable `PerformanceCaptureSession`/`PerformanceCaptureReports` (Unity 6.7 `Awaitable`, directory-safe `.raw` profiler logs), `ProjectContractValidator`, `AgentPrefabAuditUtility`, `AgentJsonUtility`, and scene/context extensibility interfaces. |
| `com.tirt.steampipe` | `steampipe-v1.0.0` | Editor | SteamCMD/SteamPipe uploader (`ISteamPipeTargetConfig`/`SteamPipeTargetConfigSO`), `SteamPipeVdfGenerator`, pre-upload `SteamPipeContentSanitizer`, `SteamPipeUploadStats`, Unity 6.7 `BuildProfileEditorUtility`, scoped `BuildVersionStamper` & `BuildCodeVariantStamper`, `RoslynPluginImportPostprocessor`, and `WebGLShaderStripper`. |

*(Public UI/Input packages live in their own repositories: [Sentinal](https://github.com/Tirtstan/Sentinal), [Input-Hints](https://github.com/Tirtstan/Input-Hints), and [UIToolkit-MVVM](https://github.com/Tirtstan/UIToolkit-MVVM).)*
