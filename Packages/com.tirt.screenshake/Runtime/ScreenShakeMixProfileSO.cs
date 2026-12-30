using System;
using UnityEngine;

namespace Tirt.ScreenShake
{
    /// <summary>Live-tunable camera-shake mix parameters.</summary>
    [Serializable]
    public sealed class ScreenShakeMixTuning
    {
        [Tooltip("Gain for non-local combat with one competing actor; divided by sqrt(n) beyond that.")]
        [Range(0f, 2f)]
        public float OtherCombatGain = 0.5f;

        [Range(0f, 2f)]
        public float WorldGain = 0.8f;

        [Range(0f, 2f)]
        public float PresentationGain = 1f;

        [Tooltip("Gain non-local channels play at while LocalCombat is shaking above DuckThreshold.")]
        [Range(0f, 1f)]
        public float DuckedGain = 0.35f;

        [Tooltip("LocalCombat level at which non-local channels begin ducking.")]
        [Min(0f)]
        public float DuckThreshold = 0.2f;

        [Tooltip("Maximum total mixed shake level non-local channels may push the camera to.")]
        [Min(0.1f)]
        public float Ceiling = 4f;

        [Tooltip("Maximum shake level LocalCombat impulses may stack to.")]
        [Min(0.1f)]
        public float LocalCeiling = 5f;

        [Tooltip("Minimum fraction of a request that still plays even when headroom is exhausted.")]
        [Range(0f, 1f)]
        public float LimitedFloor = 0.15f;

        public ScreenShakeMixTuning Clone() =>
            new()
            {
                OtherCombatGain = OtherCombatGain,
                WorldGain = WorldGain,
                PresentationGain = PresentationGain,
                DuckedGain = DuckedGain,
                DuckThreshold = DuckThreshold,
                Ceiling = Ceiling,
                LocalCeiling = LocalCeiling,
                LimitedFloor = LimitedFloor,
            };

        public void CopyFrom(ScreenShakeMixTuning other)
        {
            if (other == null)
                return;

            OtherCombatGain = other.OtherCombatGain;
            WorldGain = other.WorldGain;
            PresentationGain = other.PresentationGain;
            DuckedGain = other.DuckedGain;
            DuckThreshold = other.DuckThreshold;
            Ceiling = other.Ceiling;
            LocalCeiling = other.LocalCeiling;
            LimitedFloor = other.LimitedFloor;
        }
    }

    /// <summary>Authored mix profile asset that can be applied to <see cref="ScreenShakeMixer"/> at startup.</summary>
    [CreateAssetMenu(fileName = "ScreenShakeMixProfile", menuName = "Tirt/Screen Shake/Mix Profile")]
    public sealed class ScreenShakeMixProfileSO : ScriptableObject
    {
        [Header("Mix Tuning")]
        [SerializeField]
        private ScreenShakeMixTuning tuning = new();

        public ScreenShakeMixTuning Tuning => tuning;
    }
}
