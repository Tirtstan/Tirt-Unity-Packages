using UnityEngine;
using UnityEngine.Audio;

namespace Tirt.Audio
{
    /// <summary>
    /// AudioMixer linear (0..1) to decibel (-80..0 dB) conversion and snapshot helpers ready to bind directly to
    /// Options ViewModels.
    /// </summary>
    public static class AudioMixerSettings
    {
        public const float MinDecibels = -80f;
        public const float MaxDecibels = 0f;
        private const float MinAudibleLinear = 0.0001f;

        /// <summary>Converts a normalized linear slider value (0..1) to mixer decibels (-80..0 dB).</summary>
        public static float LinearToDecibels(float linear01)
        {
            if (linear01 <= MinAudibleLinear)
                return MinDecibels;

            return Mathf.Clamp(Mathf.Log10(Mathf.Clamp01(linear01)) * 20f, MinDecibels, MaxDecibels);
        }

        /// <summary>Converts a mixer decibel value (-80..0 dB) back to a normalized linear value (0..1).</summary>
        public static float DecibelsToLinear(float decibels)
        {
            if (decibels <= MinDecibels)
                return 0f;

            return Mathf.Clamp01(Mathf.Pow(10f, Mathf.Clamp(decibels, MinDecibels, MaxDecibels) / 20f));
        }

        /// <summary>Sets an exposed mixer volume parameter using a 0..1 linear value (0 = muted at -80 dB).</summary>
        public static bool SetGroupVolume(AudioMixer mixer, string exposedParameter, float linear01)
        {
            if (mixer == null || string.IsNullOrWhiteSpace(exposedParameter))
                return false;

            return mixer.SetFloat(exposedParameter, LinearToDecibels(linear01));
        }

        /// <summary>Reads an exposed mixer volume parameter as a 0..1 linear value.</summary>
        public static bool TryGetGroupVolume(AudioMixer mixer, string exposedParameter, out float linear01)
        {
            linear01 = 0f;
            if (mixer == null || string.IsNullOrWhiteSpace(exposedParameter))
                return false;

            if (!mixer.GetFloat(exposedParameter, out float decibels))
                return false;

            linear01 = DecibelsToLinear(decibels);
            return true;
        }

        /// <summary>Transitions cleanly to an <see cref="AudioMixerSnapshot"/> over <paramref name="transitionSeconds"/>.</summary>
        public static void TransitionToSnapshot(AudioMixerSnapshot snapshot, float transitionSeconds = 0.25f)
        {
            if (snapshot == null)
                return;

            snapshot.TransitionTo(Mathf.Max(0f, transitionSeconds));
        }
    }
}
