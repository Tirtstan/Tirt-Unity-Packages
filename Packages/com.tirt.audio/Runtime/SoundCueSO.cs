using UnityEngine;
using UnityEngine.Audio;

namespace Tirt.Audio
{
    /// <summary>
    /// Unity 6+ <see cref="AudioResource"/>-native sound cue. Accepts either a single <see cref="AudioClip"/> or an
    /// <see cref="AudioRandomContainer"/>, paired with mixer routing, spatial profile, pitch randomization, voice
    /// limiting, and minimum retrigger cooldown to prevent spam and phasing.
    /// </summary>
    [CreateAssetMenu(fileName = "SoundCue", menuName = "Tirt/Audio/Sound Cue")]
    public sealed class SoundCueSO : ScriptableObject
    {
        [Header("Audio")]
        [SerializeField]
        [Tooltip("AudioClip or Unity 6 AudioRandomContainer to play.")]
        private AudioResource resource;

        [SerializeField]
        [Tooltip("Target AudioMixerGroup for pool routing and volume mixing.")]
        private AudioMixerGroup mixerGroup;

        [Header("Playback")]
        [SerializeField]
        [Range(0f, 2f)]
        private float volume = 1f;

        [SerializeField]
        [Tooltip("Min (X) and Max (Y) pitch multiplier applied on each play.")]
        private Vector2 pitchRange = Vector2.one;

        [SerializeField]
        private bool loop;

        [Header("Spatial")]
        [SerializeField]
        private AudioSpatialProfile spatial = AudioSpatialProfile.TwoD;

        [Header("Polyphony Guards")]
        [SerializeField]
        [Min(0)]
        [Tooltip("Maximum concurrent voices for this cue. 0 = unlimited.")]
        private int maxConcurrentVoices;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Minimum unscaled seconds between plays of this cue to prevent phasing/spam. 0 = no cooldown.")]
        private float minRetriggerInterval;

        public AudioResource Resource => resource;
        public AudioMixerGroup MixerGroup => mixerGroup;
        public float Volume => volume;
        public Vector2 PitchRange => pitchRange;
        public bool Loop => loop;
        public AudioSpatialProfile Spatial => spatial;
        public int MaxConcurrentVoices => maxConcurrentVoices;
        public float MinRetriggerInterval => minRetriggerInterval;

        public float SamplePitch()
        {
            float min = Mathf.Min(pitchRange.x, pitchRange.y);
            float max = Mathf.Max(pitchRange.x, pitchRange.y);
            return Mathf.Approximately(min, max) ? min : Random.Range(min, max);
        }

        /// <summary>Plays a 2D/UI one-shot through the active <see cref="AudioPoolService"/>.</summary>
        public AudioSource PlayUI(float volumeScale = 1f, float pitchScale = 1f) =>
            AudioPoolService.Active != null
                ? AudioPoolService.Active.PlayCue(this, Vector3.zero, null, volumeScale, pitchScale)
                : null;

        /// <summary>Plays a positional one-shot at <paramref name="position"/> through the active <see cref="AudioPoolService"/>.</summary>
        public AudioSource PlayAtPosition(Vector3 position, float volumeScale = 1f, float pitchScale = 1f) =>
            AudioPoolService.Active != null
                ? AudioPoolService.Active.PlayCue(this, position, null, volumeScale, pitchScale)
                : null;

        /// <summary>Plays a positional sound following <paramref name="target"/> through the active <see cref="AudioPoolService"/>.</summary>
        public AudioSource PlayAttached(Transform target, float volumeScale = 1f, float pitchScale = 1f) =>
            AudioPoolService.Active != null && target != null
                ? AudioPoolService.Active.PlayCue(this, target.position, target, volumeScale, pitchScale)
                : null;

        /// <summary>Configures a cue programmatically (useful in tests or procedural tools).</summary>
        public void ConfigureRuntime(
            AudioResource audioResource,
            AudioMixerGroup group,
            float baseVolume = 1f,
            Vector2? pitch = null,
            AudioSpatialProfile? spatialProfile = null,
            int maxVoices = 0,
            float cooldownSeconds = 0f,
            bool isLoop = false
        )
        {
            resource = audioResource;
            mixerGroup = group;
            volume = Mathf.Max(0f, baseVolume);
            pitchRange = pitch ?? Vector2.one;
            spatial = spatialProfile ?? AudioSpatialProfile.TwoD;
            maxConcurrentVoices = Mathf.Max(0, maxVoices);
            minRetriggerInterval = Mathf.Max(0f, cooldownSeconds);
            loop = isLoop;
        }
    }
}
