using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Tirt.Audio
{
    /// <summary>
    /// High-level music playback controller supporting both DSP-scheduled <see cref="MusicSequencePlayer"/> tracks and
    /// unscaled-time crossfaded looping clips, plus <see cref="AudioMixerSnapshot"/> transitions. Zero external tween
    /// dependency.
    /// </summary>
    public sealed class MusicDirector
    {
        private struct SourceFade
        {
            public bool Active;
            public float StartVolume;
            public float TargetVolume;
            public float Duration;
            public float Elapsed;
            public bool StopOnComplete;
            public float ResetVolumeOnStop;
        }

        private readonly AudioSource sourceA;
        private readonly AudioSource sourceB;
        private readonly MusicSequencePlayer sequencePlayer;
        private SourceFade fadeA;
        private SourceFade fadeB;
        private bool usePrimary = true;

        public event Action<MusicBeat> Beat;

        public bool IsArrangedActive => sequencePlayer.IsActive;
        public MusicSequencePlayer Sequence => sequencePlayer;

        public MusicDirector(AudioSource primarySource, AudioSource secondarySource, AudioMixerGroup musicGroup = null)
        {
            if (primarySource == null)
                throw new ArgumentNullException(nameof(primarySource));
            if (secondarySource == null)
                throw new ArgumentNullException(nameof(secondarySource));

            sourceA = primarySource;
            sourceB = secondarySource;

            if (musicGroup != null)
            {
                sourceA.outputAudioMixerGroup = musicGroup;
                sourceB.outputAudioMixerGroup = musicGroup;
            }

            sequencePlayer = new MusicSequencePlayer(sourceA, sourceB);
            sequencePlayer.Beat += beat => Beat?.Invoke(beat);
        }

        public AudioSource ActiveSource
        {
            get
            {
                if (sequencePlayer.IsActive && sequencePlayer.ActiveSource != null)
                    return sequencePlayer.ActiveSource;
                if (sourceA.isPlaying)
                    return sourceA;
                if (sourceB.isPlaying)
                    return sourceB;
                return usePrimary ? sourceA : sourceB;
            }
        }

        public void Tick(float unscaledDeltaTime)
        {
            sequencePlayer.Update();
            StepFade(sourceA, ref fadeA, unscaledDeltaTime);
            StepFade(sourceB, ref fadeB, unscaledDeltaTime);
        }

        public void PlayClip(AudioClip clip, bool fadeIn = false, float fadeDuration = 1f, float targetVolume = 1f)
        {
            if (clip == null)
                return;

            if (sequencePlayer.IsActive)
                sequencePlayer.Stop();

            CancelFades();
            AudioSource target = usePrimary ? sourceA : sourceB;
            AudioSource other = usePrimary ? sourceB : sourceA;

            targetVolume = Mathf.Max(0f, targetVolume);
            target.clip = clip;
            target.loop = true;
            target.volume = fadeIn && fadeDuration > 0f ? 0f : targetVolume;
            target.Play();

            if (other.isPlaying)
            {
                other.Stop();
                other.volume = 1f;
            }

            if (fadeIn && fadeDuration > 0f)
                StartFade(target, 0f, targetVolume, fadeDuration, stopOnComplete: false, resetVolume: 1f);
        }

        public void CrossfadeToClip(
            AudioClip newClip,
            float targetVolume = 1f,
            float fadeOutDuration = 1f,
            float fadeInDuration = 1f,
            bool force = false
        )
        {
            if (newClip == null)
                return;

            if (sequencePlayer.IsActive)
                sequencePlayer.Stop();

            AudioSource from = usePrimary ? sourceA : sourceB;
            AudioSource to = usePrimary ? sourceB : sourceA;

            if (!force && from.clip == newClip && from.isPlaying)
                return;

            CancelFades();
            targetVolume = Mathf.Max(0f, targetVolume);
            to.clip = newClip;
            to.loop = true;
            to.volume = fadeInDuration > 0f ? 0f : targetVolume;
            to.Play();

            usePrimary = !usePrimary;

            if (fadeInDuration > 0f)
                StartFade(to, 0f, targetVolume, fadeInDuration, stopOnComplete: false, resetVolume: 1f);

            if (from.isPlaying)
            {
                if (fadeOutDuration > 0f)
                    StartFade(from, from.volume, 0f, fadeOutDuration, stopOnComplete: true, resetVolume: 1f);
                else
                {
                    from.Stop();
                    from.volume = 1f;
                }
            }
        }

        public void Stop(bool fadeOut = false, float fadeDuration = 1f)
        {
            if (sequencePlayer.IsActive)
                sequencePlayer.Stop();

            CancelFades();
            if (fadeOut && fadeDuration > 0f)
            {
                if (sourceA.isPlaying)
                    StartFade(
                        sourceA,
                        sourceA.volume,
                        0f,
                        fadeDuration,
                        stopOnComplete: true,
                        resetVolume: sourceA.volume
                    );
                if (sourceB.isPlaying)
                    StartFade(
                        sourceB,
                        sourceB.volume,
                        0f,
                        fadeDuration,
                        stopOnComplete: true,
                        resetVolume: sourceB.volume
                    );
            }
            else
            {
                sourceA.Stop();
                sourceB.Stop();
            }
        }

        public void PlayTrack(MusicTrackSO track, float fadeInSeconds = 0f, float targetVolume = 1f)
        {
            if (track == null)
                return;

            CancelFades();
            sequencePlayer.Play(track, targetVolume, fadeInSeconds);
        }

        public void PlayCue(
            MusicCue cue,
            float bpm,
            int beatsPerBar,
            float crossfadeSeconds,
            float targetVolume = 1f,
            float fadeInSeconds = 0f,
            UnityEngine.Object logContext = null
        )
        {
            CancelFades();
            sequencePlayer.Play(cue, bpm, beatsPerBar, crossfadeSeconds, targetVolume, fadeInSeconds, logContext);
        }

        public void Pause()
        {
            if (sourceA.isPlaying)
                sourceA.Pause();
            if (sourceB.isPlaying)
                sourceB.Pause();
        }

        public void Resume()
        {
            sourceA.UnPause();
            sourceB.UnPause();
        }

        public void TransitionSnapshot(AudioMixerSnapshot snapshot, float transitionSeconds = 0.25f) =>
            AudioMixerSettings.TransitionToSnapshot(snapshot, transitionSeconds);

        public void CancelFades()
        {
            fadeA.Active = false;
            fadeB.Active = false;
        }

        private void StartFade(
            AudioSource source,
            float start,
            float target,
            float duration,
            bool stopOnComplete,
            float resetVolume
        )
        {
            var fade = new SourceFade
            {
                Active = true,
                StartVolume = start,
                TargetVolume = target,
                Duration = Mathf.Max(0.0001f, duration),
                Elapsed = 0f,
                StopOnComplete = stopOnComplete,
                ResetVolumeOnStop = resetVolume,
            };

            if (source == sourceA)
                fadeA = fade;
            else
                fadeB = fade;
        }

        private static void StepFade(AudioSource source, ref SourceFade fade, float deltaTime)
        {
            if (!fade.Active || source == null)
                return;

            fade.Elapsed += Mathf.Max(0f, deltaTime);
            float t = Mathf.Clamp01(fade.Elapsed / fade.Duration);
            source.volume = Mathf.Lerp(fade.StartVolume, fade.TargetVolume, t);

            if (t < 1f)
                return;

            fade.Active = false;
            if (fade.StopOnComplete)
            {
                source.Stop();
                source.volume = fade.ResetVolumeOnStop;
            }
        }
    }
}
