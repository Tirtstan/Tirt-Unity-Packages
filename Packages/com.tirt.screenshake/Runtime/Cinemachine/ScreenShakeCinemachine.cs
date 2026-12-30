using Unity.Cinemachine;
using UnityEngine;

namespace Tirt.ScreenShake
{
    /// <summary>Cinemachine impulse output adapter for <see cref="ScreenShakeMixer"/>.</summary>
    public static class ScreenShakeCinemachine
    {
        private const float HeldEnvelopeEstimate = 1f;

        /// <summary>Plays <paramref name="source"/>'s impulse with <paramref name="velocity"/>, mixed for its channel.</summary>
        public static void Play(ScreenShakeChannel channel, CinemachineImpulseSource source, Vector3 velocity)
        {
            if (!TryResolveDefinition(source, out CinemachineImpulseDefinition definition))
                return;

            float scale = ScreenShakeMixer.Mix(channel, velocity.magnitude, ResolveDuration(definition));
            if (scale > 0f)
                source.GenerateImpulseWithVelocity(velocity * scale);
        }

        /// <summary>
        /// Plays <paramref name="source"/>'s impulse shape for <paramref name="duration"/> seconds without mutating the
        /// source's authored definition.
        /// </summary>
        public static void Play(
            ScreenShakeChannel channel,
            CinemachineImpulseSource source,
            Vector3 velocity,
            float duration
        )
        {
            if (!TryResolveDefinition(source, out CinemachineImpulseDefinition template))
                return;

            float scale = ScreenShakeMixer.Mix(channel, velocity.magnitude, duration);
            if (scale <= 0f)
                return;

            CinemachineImpulseDefinition definition = new()
            {
                ImpulseChannel = template.ImpulseChannel,
                ImpulseShape = template.ImpulseShape,
                CustomImpulseShape = template.CustomImpulseShape,
                ImpulseDuration = duration,
                ImpulseType = template.ImpulseType,
                DissipationRate = template.DissipationRate,
                RawSignal = template.RawSignal,
                AmplitudeGain = template.AmplitudeGain,
                FrequencyGain = template.FrequencyGain,
                RepeatMode = template.RepeatMode,
                Randomize = template.Randomize,
                TimeEnvelope = template.TimeEnvelope,
                ImpactRadius = template.ImpactRadius,
                DirectionMode = template.DirectionMode,
                DissipationMode = template.DissipationMode,
                DissipationDistance = template.DissipationDistance,
                PropagationSpeed = template.PropagationSpeed,
            };
            definition.CreateEvent(source.transform.position, velocity * scale);
        }

        private static float ResolveDuration(CinemachineImpulseDefinition definition)
        {
            if (definition.ImpulseType != CinemachineImpulseDefinition.ImpulseTypes.Legacy)
                return definition.ImpulseDuration;

            float envelope = definition.TimeEnvelope.Duration;
            return envelope > 0f ? envelope : HeldEnvelopeEstimate;
        }

        private static bool TryResolveDefinition(
            CinemachineImpulseSource source,
            out CinemachineImpulseDefinition definition
        )
        {
            definition = source != null ? source.ImpulseDefinition : null;
            if (definition != null)
                return true;

            Debug.LogError(
                $"[{nameof(ScreenShakeCinemachine)}] Expected an impulse source with an impulse definition; "
                    + $"actual: source={(source != null ? source.name : "null")}, definition=null.",
                source
            );
            return false;
        }
    }
}
