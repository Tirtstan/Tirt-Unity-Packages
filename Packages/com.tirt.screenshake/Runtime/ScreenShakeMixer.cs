using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.ScreenShake
{
    /// <summary>
    /// Engine-agnostic camera-shake channel mixer. Enforces channel gains, crowd attenuation, local-hit ducking,
    /// World/Presentation overlap merging, ceiling/floor limiting, and accessibility scaling so overlapping impacts
    /// never pile up into motion sickness.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ScreenShakeMixer
    {
        /// <summary>Snapshot of one channel for diagnostics and debug UI.</summary>
        public readonly struct ChannelStats
        {
            public readonly float Level;
            public readonly float LastRequested;
            public readonly float LastPlayed;

            public ChannelStats(float level, float lastRequested, float lastPlayed)
            {
                Level = level;
                LastRequested = lastRequested;
                LastPlayed = lastPlayed;
            }
        }

        private const int ChannelCount = 4;
        private const float HeldEnvelopeEstimate = 1f;

        private readonly struct ActiveShake
        {
            public readonly ScreenShakeChannel Channel;
            public readonly float Amplitude;
            public readonly float StartTime;
            public readonly float Duration;

            public ActiveShake(ScreenShakeChannel channel, float amplitude, float startTime, float duration)
            {
                Channel = channel;
                Amplitude = amplitude;
                StartTime = startTime;
                Duration = duration;
            }

            public float LevelAt(float now)
            {
                float progress = (now - StartTime) / Duration;
                return progress >= 1f ? 0f : Amplitude * (1f - Mathf.Max(0f, progress));
            }
        }

        private static ScreenShakeMixTuning tuning = new();
        private static readonly List<ActiveShake> activeShakes = new();
        private static float[] lastRequested = new float[ChannelCount];
        private static float[] lastPlayed = new float[ChannelCount];

        /// <summary>Optional accessibility multiplier provider (0 = disabled, 1 = full). Defaults to 1 when unset.</summary>
        public static Func<float> AccessibilityScaleProvider { get; set; }

        /// <summary>Optional provider returning how many non-local combat actors exist for 1/sqrt(n) attenuation.</summary>
        public static Func<int> OtherCombatSourceCountProvider { get; set; }

        /// <summary>Optional clock override for deterministic tests; defaults to <see cref="Time.unscaledTime"/>.</summary>
        public static Func<float> ClockProvider { get; set; }

        /// <summary>Live session tuning. Resets between Play Mode sessions.</summary>
        public static ScreenShakeMixTuning Tuning => tuning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            tuning = new ScreenShakeMixTuning();
            activeShakes.Clear();
            lastRequested = new float[ChannelCount];
            lastPlayed = new float[ChannelCount];
            AccessibilityScaleProvider = null;
            OtherCombatSourceCountProvider = null;
            ClockProvider = null;
        }

        /// <summary>Applies an authored profile's values into the live session tuning.</summary>
        public static void ApplyProfile(ScreenShakeMixProfileSO profile)
        {
            if (profile == null || profile.Tuning == null)
            {
                Debug.LogError(
                    $"[{nameof(ScreenShakeMixer)}] Expected a valid {nameof(ScreenShakeMixProfileSO)}; actual: null."
                );
                return;
            }

            tuning.CopyFrom(profile.Tuning);
        }

        /// <summary>Resets tuning to defaults and clears active shake history.</summary>
        public static void ResetAll()
        {
            tuning = new ScreenShakeMixTuning();
            ClearActiveShakes();
        }

        /// <summary>Clears all currently tracked shake levels and stats.</summary>
        public static void ClearActiveShakes()
        {
            activeShakes.Clear();
            Array.Clear(lastRequested, 0, lastRequested.Length);
            Array.Clear(lastPlayed, 0, lastPlayed.Length);
        }

        /// <summary>
        /// Evaluates the mixing rules for a request of <paramref name="amplitude"/> lasting <paramref name="duration"/>
        /// seconds, records what plays, and returns the scale multiplier to apply to the caller's velocity/force.
        /// Returns 0 when suppressed.
        /// </summary>
        public static float Mix(ScreenShakeChannel channel, float amplitude, float duration)
        {
            float accessibilityScale =
                AccessibilityScaleProvider != null ? Mathf.Max(0f, AccessibilityScaleProvider()) : 1f;
            if (accessibilityScale <= 0f || amplitude <= 0f)
                return 0f;

            float now = Now();
            Prune(now);

            float wanted = amplitude * ResolveGain(channel, now);
            if (channel is ScreenShakeChannel.World or ScreenShakeChannel.Presentation)
                wanted = Mathf.Max(0f, wanted - ChannelLevel(channel, now));

            bool isLocal = channel == ScreenShakeChannel.LocalCombat;
            float load = isLocal ? ChannelLevel(channel, now) : TotalLevel(now);
            float ceiling = isLocal ? tuning.LocalCeiling : tuning.Ceiling;
            float headroom = Mathf.Max(0f, ceiling - load);
            float played = Mathf.Min(wanted, Mathf.Max(headroom, wanted * tuning.LimitedFloor));

            int index = (int)channel;
            lastRequested[index] = amplitude;
            lastPlayed[index] = played;
            if (played <= 0f)
                return 0f;

            float levelDuration = duration > 0f ? duration : HeldEnvelopeEstimate;
            activeShakes.Add(new ActiveShake(channel, played, now, levelDuration));
            return played / amplitude * accessibilityScale;
        }

        /// <summary>Convenience overload returning the final mixed amplitude directly for 2D/UI/transform shakers.</summary>
        public static float MixAmplitude(ScreenShakeChannel channel, float amplitude, float duration) =>
            amplitude * Mix(channel, amplitude, duration);

        /// <summary>Current mixed level and latest request of a channel.</summary>
        public static ChannelStats GetStats(ScreenShakeChannel channel)
        {
            float now = Now();
            Prune(now);
            int index = (int)channel;
            return new ChannelStats(ChannelLevel(channel, now), lastRequested[index], lastPlayed[index]);
        }

        /// <summary>Total mixed level across all channels.</summary>
        public static float TotalLevel()
        {
            float now = Now();
            Prune(now);
            return TotalLevel(now);
        }

        private static float Now() => ClockProvider != null ? ClockProvider() : Time.unscaledTime;

        private static float ResolveGain(ScreenShakeChannel channel, float now)
        {
            int otherCount =
                OtherCombatSourceCountProvider != null ? Mathf.Max(1, OtherCombatSourceCountProvider()) : 1;

            float gain = channel switch
            {
                ScreenShakeChannel.LocalCombat => 1f,
                ScreenShakeChannel.OtherCombat => tuning.OtherCombatGain / Mathf.Sqrt(otherCount),
                ScreenShakeChannel.World => tuning.WorldGain,
                ScreenShakeChannel.Presentation => tuning.PresentationGain,
                _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
            };

            bool localCombatPlaying = ChannelLevel(ScreenShakeChannel.LocalCombat, now) >= tuning.DuckThreshold;
            if (channel != ScreenShakeChannel.LocalCombat && localCombatPlaying)
                gain *= tuning.DuckedGain;

            return gain;
        }

        private static float ChannelLevel(ScreenShakeChannel channel, float now)
        {
            float level = 0f;
            for (int i = 0; i < activeShakes.Count; i++)
            {
                if (activeShakes[i].Channel == channel)
                    level += activeShakes[i].LevelAt(now);
            }

            return level;
        }

        private static float TotalLevel(float now)
        {
            float level = 0f;
            for (int i = 0; i < activeShakes.Count; i++)
                level += activeShakes[i].LevelAt(now);

            return level;
        }

        private static void Prune(float now)
        {
            for (int i = activeShakes.Count - 1; i >= 0; i--)
            {
                if (activeShakes[i].LevelAt(now) <= 0f)
                    activeShakes.RemoveAt(i);
            }
        }
    }
}
