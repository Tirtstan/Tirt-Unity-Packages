# Tirt Core (`com.tirt.core`)

A small set of everyday Unity 6.7+ runtime utilities shared across several `Tirt-Unity-Packages` modules — with no third-party dependencies.

## Why Use It

- **Domain-Reload-safe singletons** (`StaticInstance<T>`, `Singleton<T>`, `PersistentSingleton<T>`) with `virtual OnDestroy` and Unity 6.7 `[AutoStaticsCleanup]` so Enter Play Mode Options work reliably.
- **Deterministic random streams** (`SeededRandomRegistry<TStream>`) keyed by your own enum so gameplay, loot, and visual randomness never steal sequence steps from each other.
- **Smart Strings formatting** (`UiTextFormatter`) with English pluralization (`{0:plural:{} player|{} players}`) and clear error logging on broken patterns.
- **Everyday glue:** `SceneSO` scene reference assets, `LaunchArguments` command-line parsing, `BuildVersionUtility`, `DontDestroyOnLoad`, `Spawner<T>`, `ColorExtensions`, `Vector3Extensions`, and a cross-platform native `FileBrowser`.

**Skip it if:** None of your other installed Tirt packages depend on it and you already have your own core utility library.

## Install

Add to `Packages/manifest.json`:

```json
"com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1"
```

## Quick Start

```csharp
using Tirt.Core;

// Persistent singleton that survives scene loads cleanly
public sealed class GameClock : PersistentSingleton<GameClock> { }

// Isolated deterministic RNG streams
public enum RngStream { Loot, AI, Cosmetics }

var rng = new SeededRandomRegistry<RngStream>();
rng.Begin(SeededRandomRegistry<RngStream>.CreateCryptoSeed());
int roll = rng.Get(RngStream.Loot).Range(0, 100);

// Plural-safe UI formatting
string label = UiTextFormatter.Format("{0:plural:{} item|{} items}", count);
```

## License

[MIT](LICENSE.md) © Tirt
