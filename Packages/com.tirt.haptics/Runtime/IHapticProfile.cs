using UnityEngine;

namespace Tirt.Haptics
{
    /// <summary>Contract for an authored dual-motor haptic profile evaluated by <see cref="HapticMixer"/>.</summary>
    public interface IHapticProfile
    {
        HapticChannel Channel { get; }
        int Priority { get; }
        float Duration { get; }
        bool Loop { get; }
        float MaximumContribution { get; }
        float Cooldown { get; }
        float RandomVariation { get; }

        float ResolveStrength(float requestStrength);
        float ResolveDuration(float resolvedStrength);
        Vector2 Evaluate(float elapsed, float resolvedStrength, float scaledDuration);
    }

    /// <summary>Standalone ScriptableObject haptic profile for new games and prototypes.</summary>
    [CreateAssetMenu(fileName = "HapticProfile", menuName = "Tirt/Haptics/Haptic Profile")]
    public sealed class HapticProfileAsset : ScriptableObject, IHapticProfile
    {
        [Header("Identity")]
        [SerializeField]
        private HapticChannel channel;

        [SerializeField, Range(0, 100)]
        private int priority = 50;

        [Header("Envelope")]
        [SerializeField, Min(0.01f)]
        private float duration = 0.12f;

        [SerializeField]
        private bool loop;

        [SerializeField, Range(0f, 1f)]
        private float maximumContribution = 1f;

        [SerializeField, Min(0f)]
        private float cooldown;

        [SerializeField]
        private AnimationCurve lowFrequencyCurve = AnimationCurve.Linear(0f, 0.5f, 1f, 0f);

        [SerializeField]
        private AnimationCurve highFrequencyCurve = AnimationCurve.Linear(0f, 0.5f, 1f, 0f);

        [Header("Strength Response")]
        [SerializeField]
        private AnimationCurve strengthResponse = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [SerializeField, Range(0f, 1f)]
        private float minimumStrength;

        [SerializeField, Range(0f, 1f)]
        private float lowFrequencyStrengthBias = 1f;

        [SerializeField, Range(0f, 1f)]
        private float highFrequencyStrengthBias = 1f;

        [SerializeField, Range(0f, 0.9f)]
        private float durationStrengthScale;

        [Header("Texture")]
        [SerializeField, Range(0f, 30f)]
        private float textureFrequency;

        [SerializeField, Range(0f, 1f)]
        private float textureDepth;

        [SerializeField, Range(0f, 1f)]
        private float textureMotorBalance = 0.5f;

        [Header("Variation")]
        [SerializeField, Range(0f, 0.3f)]
        private float randomVariation = 0.08f;

        public HapticChannel Channel => channel;
        public int Priority => priority;
        public float Duration => Mathf.Max(0.01f, duration);
        public bool Loop => loop;
        public float MaximumContribution => Mathf.Clamp01(maximumContribution);
        public float Cooldown => Mathf.Max(0f, cooldown);
        public float RandomVariation => Mathf.Clamp(randomVariation, 0f, 0.3f);

        public float ResolveStrength(float requestStrength)
        {
            float shaped = strengthResponse.Evaluate(Mathf.Clamp01(requestStrength));
            return Mathf.Clamp01(Mathf.Max(minimumStrength, shaped));
        }

        public float ResolveDuration(float resolvedStrength) =>
            Duration * Mathf.Lerp(1f - durationStrengthScale, 1f, Mathf.Clamp01(resolvedStrength));

        public Vector2 Evaluate(float elapsed, float resolvedStrength, float scaledDuration)
        {
            float length = Mathf.Max(0.01f, scaledDuration);
            float normalizedTime = loop ? Mathf.Repeat(elapsed, length) / length : Mathf.Clamp01(elapsed / length);

            float strength = Mathf.Clamp01(resolvedStrength);
            float contribution = MaximumContribution;
            float lowScale = Mathf.Lerp(1f, strength, lowFrequencyStrengthBias) * contribution;
            float highScale = Mathf.Lerp(1f, strength, highFrequencyStrengthBias) * contribution;

            float low = Mathf.Clamp01(lowFrequencyCurve.Evaluate(normalizedTime)) * lowScale;
            float high = Mathf.Clamp01(highFrequencyCurve.Evaluate(normalizedTime)) * highScale;

            if (textureDepth > 0f && textureFrequency > 0f)
            {
                float wave = 0.5f + 0.5f * Mathf.Cos(elapsed * textureFrequency * 2f * Mathf.PI);
                low *= Mathf.Lerp(1f, wave, textureDepth * (1f - textureMotorBalance));
                high *= Mathf.Lerp(1f, wave, textureDepth * textureMotorBalance);
            }

            return new Vector2(low, high);
        }

        public void ConfigureRuntime(
            HapticChannel targetChannel,
            int targetPriority,
            float targetDuration,
            float constantLow,
            float constantHigh,
            bool isLoop = false,
            float variation = 0f
        )
        {
            channel = targetChannel;
            priority = Mathf.Clamp(targetPriority, 0, 100);
            duration = Mathf.Max(0.01f, targetDuration);
            loop = isLoop;
            randomVariation = Mathf.Clamp(variation, 0f, 0.3f);
            lowFrequencyCurve = AnimationCurve.Constant(0f, 1f, Mathf.Clamp01(constantLow));
            highFrequencyCurve = AnimationCurve.Constant(0f, 1f, Mathf.Clamp01(constantHigh));
        }
    }
}
