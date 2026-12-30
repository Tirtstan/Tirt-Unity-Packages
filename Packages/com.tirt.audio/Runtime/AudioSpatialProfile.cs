using System;
using UnityEngine;

namespace Tirt.Audio
{
    /// <summary>Spatialization and distance-attenuation settings for pooled one-shots and loops.</summary>
    [Serializable]
    public struct AudioSpatialProfile
    {
        [Range(0f, 1f)]
        public float SpatialBlend;

        [Min(0.01f)]
        public float MinDistance;

        [Min(0.01f)]
        public float MaxDistance;

        [Range(0f, 360f)]
        public float Spread;

        public bool Spatialize;

        [Range(0f, 5f)]
        public float DopplerLevel;

        public AudioRolloffMode RolloffMode;

        public static AudioSpatialProfile TwoD =>
            new()
            {
                SpatialBlend = 0f,
                MinDistance = 1f,
                MaxDistance = 500f,
                Spread = 0f,
                Spatialize = false,
                DopplerLevel = 0f,
                RolloffMode = AudioRolloffMode.Logarithmic,
            };

        public static AudioSpatialProfile World =>
            new()
            {
                SpatialBlend = 1f,
                MinDistance = 12f,
                MaxDistance = 80f,
                Spread = 0f,
                Spatialize = true,
                DopplerLevel = 1f,
                RolloffMode = AudioRolloffMode.Logarithmic,
            };

        public static AudioSpatialProfile Wide =>
            new()
            {
                SpatialBlend = 1f,
                MinDistance = 60f,
                MaxDistance = 200f,
                Spread = 0f,
                Spatialize = true,
                DopplerLevel = 1f,
                RolloffMode = AudioRolloffMode.Logarithmic,
            };

        public static AudioSpatialProfile Custom3D(
            float minDistance,
            float maxDistance,
            float spatialBlend = 1f,
            float spread = 0f,
            bool spatialize = true,
            float dopplerLevel = 1f,
            AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic
        ) =>
            new()
            {
                SpatialBlend = Mathf.Clamp01(spatialBlend),
                MinDistance = Mathf.Max(0.01f, minDistance),
                MaxDistance = Mathf.Max(Mathf.Max(0.01f, minDistance), maxDistance),
                Spread = Mathf.Clamp(spread, 0f, 360f),
                Spatialize = spatialize,
                DopplerLevel = Mathf.Clamp(dopplerLevel, 0f, 5f),
                RolloffMode = rolloffMode,
            };

        public void ApplyTo(AudioSource source)
        {
            if (source == null)
                return;

            source.spatialBlend = Mathf.Clamp01(SpatialBlend);
            source.minDistance = Mathf.Max(0.01f, MinDistance);
            source.maxDistance = Mathf.Max(source.minDistance, MaxDistance);
            source.spread = Mathf.Clamp(Spread, 0f, 360f);
            source.spatialize = Spatialize;
            source.dopplerLevel = Mathf.Clamp(DopplerLevel, 0f, 5f);
            source.rolloffMode = RolloffMode;
        }
    }
}
