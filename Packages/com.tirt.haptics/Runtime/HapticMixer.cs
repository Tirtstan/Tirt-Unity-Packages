using System.Collections.Generic;
using UnityEngine;

namespace Tirt.Haptics
{
    /// <summary>
    /// Blends every active haptic effect for one route into a single dual-motor output. Higher-priority layers stay
    /// crisp while quieter/lower-priority layers duck and partially sum instead of saturating the motors.
    /// </summary>
    public sealed class HapticMixer
    {
        private const float SecondaryLayerBlend = 0.45f;
        private const float DuckFloor = 0.3f;
        private const float ReleaseDuration = 0.08f;

        private sealed class ActiveEffect
        {
            public int Id;
            public IHapticProfile Profile;
            public HapticChannel Channel;
            public float Strength;
            public float ScaledDuration;
            public float StartTime;
            public float EndTime;
            public float ReleaseStartTime;
            public bool Continuous;
            public bool Releasing;
            public float LowLevelScale = 1f;
            public float HighLevelScale = 1f;
            public float TimeScale = 1f;
            public Vector2 Sample;
        }

        private readonly List<ActiveEffect> effects = new();
        private int nextEffectId;

        public int ActiveCount => effects.Count;

        public int Add(IHapticProfile profile, float strength, float now)
        {
            if (profile == null || strength <= 0f)
                return -1;

            float resolvedStrength = profile.ResolveStrength(strength);
            if (resolvedStrength <= 0f)
                return -1;

            float variation = profile.RandomVariation;
            float timeScale = 1f + Random.Range(-variation * 0.5f, variation * 0.5f);
            float scaledDuration = profile.ResolveDuration(resolvedStrength);

            int id = nextEffectId++;
            effects.Add(
                new ActiveEffect
                {
                    Id = id,
                    Profile = profile,
                    Channel = profile.Channel,
                    Strength = resolvedStrength,
                    ScaledDuration = scaledDuration,
                    StartTime = now,
                    EndTime = now + scaledDuration / timeScale,
                    LowLevelScale = 1f + Random.Range(-variation, variation),
                    HighLevelScale = 1f + Random.Range(-variation, variation),
                    TimeScale = timeScale,
                }
            );
            return id;
        }

        public int StartContinuous(IHapticProfile profile, float strength, float now)
        {
            if (profile == null || strength <= 0f)
                return -1;

            float resolvedStrength = profile.ResolveStrength(strength);
            if (resolvedStrength <= 0f)
                return -1;

            int id = nextEffectId++;
            effects.Add(
                new ActiveEffect
                {
                    Id = id,
                    Profile = profile,
                    Channel = profile.Channel,
                    Strength = resolvedStrength,
                    ScaledDuration = profile.ResolveDuration(resolvedStrength),
                    StartTime = now,
                    EndTime = float.PositiveInfinity,
                    Continuous = true,
                }
            );
            return id;
        }

        public bool UpdateContinuous(int id, float strength)
        {
            ActiveEffect effect = Find(id);
            if (effect == null || !effect.Continuous || effect.Releasing)
                return false;

            ApplyStrength(effect, strength);
            return true;
        }

        public bool UpdateStrength(int id, float strength)
        {
            ActiveEffect effect = Find(id);
            if (effect == null)
                return false;

            ApplyStrength(effect, strength);
            return true;
        }

        public bool Stop(int id, float now)
        {
            ActiveEffect effect = Find(id);
            if (effect == null)
                return false;

            if (!effect.Continuous)
            {
                effects.Remove(effect);
                return true;
            }

            BeginRelease(effect, now);
            return true;
        }

        public void StopAll() => effects.Clear();

        public void StopChannel(HapticChannel channel, float now)
        {
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                ActiveEffect effect = effects[i];
                if (effect.Channel != channel)
                    continue;

                if (!effect.Continuous)
                {
                    effects.RemoveAt(i);
                    continue;
                }

                BeginRelease(effect, now);
            }
        }

        public Vector2 Evaluate(float now) => Evaluate(now, uiOnly: false);

        public Vector2 Evaluate(float now, bool uiOnly)
        {
            RemoveExpired(now);
            if (effects.Count == 0)
                return Vector2.zero;

            int topPriority = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                ActiveEffect effect = effects[i];
                if (uiOnly && effect.Channel != HapticChannel.Ui)
                {
                    effect.Sample = Vector2.zero;
                    continue;
                }

                float elapsed = (now - effect.StartTime) * effect.TimeScale;
                Vector2 sample = effect.Profile.Evaluate(elapsed, effect.Strength, effect.ScaledDuration);
                sample.x *= effect.LowLevelScale;
                sample.y *= effect.HighLevelScale;

                if (effect.Releasing)
                    sample *= ReleaseFade(effect, now);

                effect.Sample = sample;
                if (sample.x > 0.001f || sample.y > 0.001f)
                    topPriority = Mathf.Max(topPriority, effect.Profile.Priority);
            }

            float dominantLow = 0f;
            float dominantHigh = 0f;
            float sumLow = 0f;
            float sumHigh = 0f;
            for (int i = 0; i < effects.Count; i++)
            {
                ActiveEffect effect = effects[i];
                Vector2 sample = effect.Sample * DuckAmount(effect.Profile.Priority, topPriority);
                dominantLow = Mathf.Max(dominantLow, sample.x);
                dominantHigh = Mathf.Max(dominantHigh, sample.y);
                sumLow += sample.x;
                sumHigh += sample.y;
            }

            return new Vector2(
                Mathf.Clamp01(dominantLow + (sumLow - dominantLow) * SecondaryLayerBlend),
                Mathf.Clamp01(dominantHigh + (sumHigh - dominantHigh) * SecondaryLayerBlend)
            );
        }

        private static float DuckAmount(int priority, int topPriority)
        {
            if (topPriority <= 0 || priority >= topPriority)
                return 1f;

            return Mathf.Lerp(DuckFloor, 1f, (float)priority / topPriority);
        }

        private static float ReleaseFade(ActiveEffect effect, float now)
        {
            float span = effect.EndTime - effect.ReleaseStartTime;
            if (span <= 0f)
                return 0f;

            return Mathf.Clamp01(1f - (now - effect.ReleaseStartTime) / span);
        }

        private static void BeginRelease(ActiveEffect effect, float now)
        {
            effect.Continuous = false;
            effect.Releasing = true;
            effect.ReleaseStartTime = now;
            effect.EndTime = now + Mathf.Min(ReleaseDuration, effect.ScaledDuration);
        }

        private static void ApplyStrength(ActiveEffect effect, float strength)
        {
            effect.Strength = effect.Profile.ResolveStrength(strength);
            effect.ScaledDuration = effect.Profile.ResolveDuration(effect.Strength);
        }

        private ActiveEffect Find(int id)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Id == id)
                    return effects[i];
            }

            return null;
        }

        private void RemoveExpired(float now)
        {
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                ActiveEffect effect = effects[i];
                if (!effect.Continuous && now >= effect.EndTime)
                    effects.RemoveAt(i);
            }
        }
    }
}
