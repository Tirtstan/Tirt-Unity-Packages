# Tirt Audio (`com.tirt.audio`)

A composable Unity 6.7+ audio toolkit built around native `AudioResource` cues, pooled `AudioSource` playback, beat-synced music transitions, and clean mixer slider helpers — without needing FMOD or Wwise.

## Why Use It

- **No clipping from overlapping SFX:** Author reusable cues (**Create › Tirt › Audio › Sound Cue**) with voice caps, minimum retrigger cooldowns, pitch randomization, and 3D spatial presets.
- **One centralized audio pool:** `AudioPoolService` pools `AudioSource`s per `AudioMixerGroup`, updates moving targets in a single loop, and automatically reclaims finished one-shots.
- **Beat-synced & pause-safe music:** `MusicDirector` supports both DSP-scheduled intro/loop tracks (`MusicTrackSO`) with beat callbacks and smooth unscaled-time clip crossfades that keep working when `Time.timeScale == 0`.
- **Options-menu ready:** `AudioMixerSettings` converts `0..1` volume sliders directly to `-80..0 dB` exposed mixer parameters and handles snapshot transitions.
- **Optional Debug Panel tab:** Automatically exposes live pool counts when `com.tirt.debug-panel` is installed.

**Skip it if:** You're using FMOD or Wwise, or your game only plays a few isolated clips.

## Install

Add `com.tirt.core` and `com.tirt.audio` to `Packages/manifest.json`:

```json
"com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1",
"com.tirt.audio": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.audio#audio-v1.0.1"
```

## Quick Start

1. Drop `AudioServiceHost` onto a persistent bootstrap GameObject and assign your `AudioMixer`, pool groups, and two music `AudioSource`s.
2. Create a cue via **Create › Tirt › Audio › Sound Cue** and assign an `AudioClip` or `AudioRandomContainer`.
3. Play sounds, crossfade music, and wire options sliders:

```csharp
using Tirt.Audio;
using UnityEngine;

// Play a pooled sound cue (respects voice limit and retrigger cooldown)
AudioServiceHost.Instance.Pools.PlayCue(hitCue, hitPoint);

// Crossfade looping background music (runs in unscaled time)
AudioServiceHost.Instance.Music.CrossfadeToClip(bossTheme, targetVolume: 0.8f);

// Bind a 0..1 UI slider to an exposed AudioMixer volume parameter
AudioMixerSettings.SetGroupVolume(AudioServiceHost.Instance.MasterMixer, "SFXVolume", sliderValue01);
```

## License

[MIT](LICENSE.md) © Tirt
