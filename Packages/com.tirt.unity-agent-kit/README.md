# Tirt Unity Agent Kit (`com.tirt.unity-agent-kit`)

Repeatable performance capture reports, mechanical project-contract validation, and prefab/scene auditing helpers built for automated verification and AI-assisted Unity 6.7 workflows.

## Why Use It

- **Compare performance across commits:** `PerformanceCaptureSession` records frame timings, percentiles (P50/P95/P99/Max), hitch counts, worst frames, per-second timelines, and optional `.raw` profiler captures into a clean structured JSON report.
- **Catch regressions mechanically:** `ProjectContractValidator` checks your codebase and loaded scenes for broken contracts, including missing scripts, `AudioSource`s without an `AudioMixerGroup`, debug-only objects accidentally left in release scenes, legacy RPC attributes, or silent `AddComponent`/`CreateInstance` fallbacks.
- **Scene & prefab auditing:** `AgentPrefabAuditUtility` produces structured inventories of prefabs and scenes with an extensibility hook for custom scene categorization.

**Skip it if:** You only inspect performance manually in the Unity Profiler window and don't run automated project contract checks.

## Install

Add `com.tirt.core`, `com.unity.nuget.newtonsoft-json`, and `com.tirt.unity-agent-kit` to `Packages/manifest.json`:

```json
"com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1",
"com.unity.nuget.newtonsoft-json": "3.2.1",
"com.tirt.unity-agent-kit": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.unity-agent-kit#unity-agent-kit-v1.0.1"
```

## Quick Start

- Run a contract audit anytime from the Editor menu: **Tools › Tirt › Validate Project Contracts**.
- Or run a scripted performance capture session in Play Mode / Development builds:

```csharp
using System.IO;
using Tirt.AgentKit.Performance;
using UnityEngine;

var settings = new PerformanceCaptureSettings(
    warmupSeconds: 3f,
    durationSeconds: 15f,
    label: "town-square-baseline",
    outputDirectory: Path.Combine(Application.persistentDataPath, "PerfCaptures"),
    profilerLog: PerformanceProfilerLog.Off
);

var scenario = new PerformanceCaptureScenario { Name = "Town Square Walkthrough" };
var session = new PerformanceCaptureSession(PerformanceCaptureSource.Editor, settings, scenario);
PerformanceCaptureReport report = await session.RunAsync(destroyCancellationToken);
```

## License

[MIT](LICENSE.md) © Tirt
