using System;
using UnityEngine;

namespace Tirt.Audio
{
    /// <summary>
    /// Schedules a <see cref="MusicCue"/>'s intro, loop, bar-quantized loop switches, and ending on Unity's DSP clock
    /// across two alternating <see cref="AudioSource"/>s, emitting exact <see cref="Beat"/> events without loop drift.
    /// </summary>
    public sealed class MusicSequencePlayer
    {
        private const double ScheduleLeadSeconds = 0.08d;

        private readonly AudioSource firstSource;
        private readonly AudioSource secondSource;
        private AudioSource currentSource;
        private AudioSource outgoingSource;
        private AudioSource incomingSource;
        private double fadeStartDsp;
        private double fadeDuration;
        private double beatOriginDsp;
        private double beatDuration;
        private double openingFadeDuration;
        private double pendingBeatOriginDsp;
        private double playOnceEndDsp;
        private float playOnceFadeOutSeconds;
        private float volume;
        private float volumeScale = 1f;
        private float crossfadeSeconds;
        private int beatsPerBar = 4;
        private int lastBeatIndex = -1;
        private bool beatsActive;
        private bool openingFadeActive;
        private bool hasPendingBeatOrigin;
        private bool restoreVolumeOnTransition;

        public event Action<MusicBeat> Beat;
        public bool IsActive => currentSource != null;
        public float VolumeScale => volumeScale;
        public AudioSource ActiveSource => currentSource;

        public MusicSequencePlayer(AudioSource firstSource, AudioSource secondSource)
        {
            this.firstSource = firstSource;
            this.secondSource = secondSource;
        }

        /// <summary>Scales steady-state and fading volumes without interrupting scheduled crossfades.</summary>
        public void SetVolumeScale(float scale)
        {
            volumeScale = Mathf.Clamp01(scale);

            if (currentSource == null || outgoingSource != null || incomingSource != null || openingFadeActive)
                return;

            currentSource.volume = volume * volumeScale;
        }

        public void Play(MusicTrackSO track, float targetVolume = 1f, float fadeInSeconds = 0f)
        {
            if (track == null)
                return;

            Play(
                track.Main,
                track.BeatsPerMinute,
                track.BeatsPerBar,
                track.CrossfadeSeconds,
                targetVolume,
                fadeInSeconds,
                track
            );
        }

        public void Play(
            MusicCue cue,
            float trackBpm,
            int trackBeatsPerBar,
            float trackCrossfadeSeconds,
            float targetVolume,
            float fadeInSeconds,
            UnityEngine.Object logContext = null
        )
        {
            Stop();

            if (cue == null || !cue.HasOpening)
                return;

            volume = Mathf.Max(0f, targetVolume);
            crossfadeSeconds = Mathf.Max(0f, trackCrossfadeSeconds);
            beatsPerBar = Mathf.Max(1, trackBeatsPerBar);
            float cueBpm = cue.ResolveBeatsPerMinute(trackBpm);
            beatDuration = cueBpm > 0f ? 60d / cueBpm : 0d;
            beatOriginDsp = AudioSettings.dspTime + ScheduleLeadSeconds;
            beatsActive = beatDuration > 0d;
            openingFadeDuration = Mathf.Max(0f, fadeInSeconds);
            openingFadeActive = openingFadeDuration > 0d;

            AudioClip opening = cue.Intro != null ? cue.Intro : cue.Loop;
            bool repeatLoop = cue.LoopPlayback == MusicLoopPlayback.Repeat;
            bool repeatOpening = cue.Intro == null && repeatLoop;
            Schedule(firstSource, opening, repeatOpening, beatOriginDsp, openingFadeActive ? 0f : volume * volumeScale);
            currentSource = firstSource;

            if (cue.Intro == null || cue.Loop == null)
            {
                if (!repeatOpening)
                    SchedulePlayOnceEnd(opening, beatOriginDsp, cue.PlayOnceFadeOutSeconds);
                return;
            }

            if (!beatsActive)
            {
                Debug.LogError(
                    $"{(logContext != null ? logContext.name : nameof(MusicSequencePlayer))} requires positive BPM to schedule the intro-to-loop transition.",
                    logContext
                );
                return;
            }

            double transitionDsp =
                beatOriginDsp + (cue.IntroTransitionBar * beatsPerBar - cue.IntroTransitionLeadBeats) * beatDuration;
            float availableTailSeconds = Mathf.Max(0f, cue.Intro.length - (float)(transitionDsp - beatOriginDsp));
            float introCrossfadeSeconds = Mathf.Min(crossfadeSeconds, availableTailSeconds);
            ScheduleTransition(cue.Loop, repeatLoop, transitionDsp, introCrossfadeSeconds);
            if (!repeatLoop)
                SchedulePlayOnceEnd(cue.Loop, transitionDsp, cue.PlayOnceFadeOutSeconds);
            pendingBeatOriginDsp = transitionDsp;
            hasPendingBeatOrigin = true;
        }

        public AudioSource SwitchLoopNow(AudioClip loop) => SwitchLoop(loop, onNextBar: false);

        /// <summary>Keeps the current section playing until the next schedulable bar boundary.</summary>
        public AudioSource SwitchLoopOnNextBar(AudioClip loop) => SwitchLoop(loop, onNextBar: true);

        /// <summary>Ends the cue and returns the DSP time when its closing clip or fade finishes.</summary>
        public double End(MusicCue cue, float fadeOutSeconds)
        {
            playOnceEndDsp = 0d;
            beatsActive = false;
            hasPendingBeatOrigin = false;
            CompleteOrCancelTransition();

            if (cue != null && cue.Ending != null)
            {
                double transitionDsp = AudioSettings.dspTime + ScheduleLeadSeconds;
                ScheduleTransition(cue.Ending, loop: false, transitionDsp, Mathf.Max(0f, fadeOutSeconds));
                return transitionDsp + (double)cue.Ending.samples / cue.Ending.frequency;
            }

            double now = AudioSettings.dspTime;
            if (currentSource == null)
                return now;

            float duration = Mathf.Max(0f, fadeOutSeconds);
            StartFade(currentSource, null, now, duration);
            return now + duration;
        }

        public void Stop()
        {
            if (firstSource != null)
            {
                firstSource.Stop();
                firstSource.clip = null;
                firstSource.volume = 1f;
            }

            if (secondSource != null)
            {
                secondSource.Stop();
                secondSource.clip = null;
                secondSource.volume = 1f;
            }

            currentSource = null;
            playOnceEndDsp = 0d;
            outgoingSource = null;
            incomingSource = null;
            beatsActive = false;
            openingFadeActive = false;
            hasPendingBeatOrigin = false;
            restoreVolumeOnTransition = false;
            volumeScale = 1f;
            lastBeatIndex = -1;
        }

        public void Update()
        {
            double now = AudioSettings.dspTime;
            ApplyPendingBeatOrigin(now);

            if (
                playOnceEndDsp > 0d
                && now >= playOnceEndDsp - playOnceFadeOutSeconds
                && outgoingSource == null
                && incomingSource == null
            )
            {
                beatsActive = false;
                openingFadeActive = false;
                StartFade(currentSource, null, playOnceEndDsp - playOnceFadeOutSeconds, playOnceFadeOutSeconds);
                playOnceEndDsp = 0d;
            }

            if (openingFadeActive && now >= beatOriginDsp)
            {
                float progress = Mathf.Clamp01((float)((now - beatOriginDsp) / openingFadeDuration));
                if ((outgoingSource == null && incomingSource == null || now < fadeStartDsp) && currentSource != null)
                    currentSource.volume = volume * volumeScale * progress;

                if (progress >= 1f)
                    openingFadeActive = false;
            }

            if (outgoingSource != null || incomingSource != null)
            {
                if (now >= fadeStartDsp)
                {
                    openingFadeActive = false;
                    float progress =
                        fadeDuration <= 0d ? 1f : Mathf.Clamp01((float)((now - fadeStartDsp) / fadeDuration));
                    float scaledVolume = volume * volumeScale;
                    if (outgoingSource != null)
                    {
                        outgoingSource.volume =
                            scaledVolume
                            * (incomingSource != null ? Mathf.Cos(progress * Mathf.PI * 0.5f) : 1f - progress);
                    }

                    if (incomingSource != null)
                    {
                        incomingSource.volume =
                            volume
                            * (restoreVolumeOnTransition ? 1f : volumeScale)
                            * (outgoingSource != null ? Mathf.Sin(progress * Mathf.PI * 0.5f) : progress);
                    }

                    if (progress >= 1f)
                        CompleteTransition();
                }
            }
            else if (!openingFadeActive && currentSource != null)
            {
                currentSource.volume = volume * volumeScale;
            }

            if (!beatsActive || now < beatOriginDsp)
                return;

            int beatIndex = (int)Math.Floor(ComputeBeatPosition(now));
            if (beatIndex == lastBeatIndex)
                return;

            lastBeatIndex = beatIndex;
            Beat?.Invoke(new MusicBeat(beatIndex, beatIndex / beatsPerBar, beatIndex % beatsPerBar));
        }

        public bool Seek(double seconds)
        {
            if (
                currentSource == null
                || currentSource.clip == null
                || hasPendingBeatOrigin
                || outgoingSource != null
                || incomingSource != null
            )
                return false;

            AudioClip clip = currentSource.clip;
            double length = (double)clip.samples / clip.frequency;
            double target = Math.Max(0d, seconds);
            target = currentSource.loop ? target % length : Math.Min(target, length - 0.01d);

            double now = AudioSettings.dspTime;
            currentSource.time = (float)target;
            beatOriginDsp = now - target;
            lastBeatIndex = -1;
            openingFadeActive = false;
            if (playOnceEndDsp > 0d)
                playOnceEndDsp = beatOriginDsp + length;

            return true;
        }

        public bool TryGetBeatPosition(out double beats)
        {
            double now = AudioSettings.dspTime;
            ApplyPendingBeatOrigin(now);
            if (!beatsActive || now < beatOriginDsp)
            {
                beats = 0d;
                return false;
            }

            beats = ComputeBeatPosition(now);
            return true;
        }

        private AudioSource SwitchLoop(AudioClip loop, bool onNextBar)
        {
            if (loop == null || !beatsActive || currentSource == null)
                return null;

            double now = AudioSettings.dspTime;
            ApplyPendingBeatOrigin(now);
            CompleteOrCancelTransition();
            playOnceEndDsp = 0d;

            double transitionDsp = now + ScheduleLeadSeconds;
            if (onNextBar)
            {
                double barDuration = beatDuration * beatsPerBar;
                double referenceOriginDsp = beatOriginDsp;
                if (currentSource.loop && currentSource.clip != null && currentSource.clip.frequency > 0)
                {
                    double clipLength = (double)currentSource.clip.samples / currentSource.clip.frequency;
                    if (clipLength > 0d && transitionDsp > beatOriginDsp)
                        referenceOriginDsp += Math.Floor((transitionDsp - beatOriginDsp) / clipLength) * clipLength;
                }

                double nextBarIndex = Math.Ceiling((transitionDsp - referenceOriginDsp) / barDuration);
                transitionDsp = referenceOriginDsp + nextBarIndex * barDuration;
            }

            AudioSource incoming = ScheduleTransition(loop, loop: true, transitionDsp, crossfadeSeconds);
            if (crossfadeSeconds <= 0f)
                incoming.volume = volume;
            restoreVolumeOnTransition = true;
            pendingBeatOriginDsp = transitionDsp;
            hasPendingBeatOrigin = true;
            return incoming;
        }

        private double ComputeBeatPosition(double now)
        {
            double elapsed = now - beatOriginDsp;
            if (
                currentSource != null
                && currentSource.loop
                && currentSource.clip != null
                && currentSource.clip.frequency > 0
            )
            {
                double clipLength = (double)currentSource.clip.samples / currentSource.clip.frequency;
                if (clipLength > 0d)
                    elapsed %= clipLength;
            }

            return elapsed / beatDuration;
        }

        private void ApplyPendingBeatOrigin(double now)
        {
            if (!hasPendingBeatOrigin || now < pendingBeatOriginDsp)
                return;

            beatOriginDsp = pendingBeatOriginDsp;
            hasPendingBeatOrigin = false;
            lastBeatIndex = -1;
        }

        private void SchedulePlayOnceEnd(AudioClip clip, double startDsp, float fadeSeconds)
        {
            playOnceEndDsp = startDsp + (double)clip.samples / clip.frequency;
            playOnceFadeOutSeconds = Mathf.Clamp(fadeSeconds, 0f, clip.length);
        }

        private AudioSource ScheduleTransition(AudioClip clip, bool loop, double transitionDsp, float duration)
        {
            AudioSource nextSource = currentSource == firstSource ? secondSource : firstSource;
            nextSource.Stop();
            Schedule(nextSource, clip, loop, transitionDsp, duration <= 0f ? volume * volumeScale : 0f);
            StartFade(currentSource, nextSource, transitionDsp, duration);
            return nextSource;
        }

        private static void Schedule(AudioSource source, AudioClip clip, bool loop, double dspTime, float sourceVolume)
        {
            source.clip = clip;
            source.loop = loop;
            source.volume = sourceVolume;
            source.PlayScheduled(dspTime);
        }

        private void StartFade(AudioSource from, AudioSource to, double startDsp, float duration)
        {
            outgoingSource = from;
            incomingSource = to;
            fadeStartDsp = startDsp;
            fadeDuration = duration;
        }

        private void CompleteOrCancelTransition()
        {
            if (incomingSource == null && outgoingSource == null)
                return;

            if (AudioSettings.dspTime < fadeStartDsp)
            {
                if (incomingSource != null)
                {
                    incomingSource.Stop();
                    incomingSource.clip = null;
                }

                incomingSource = null;
                outgoingSource = null;
                hasPendingBeatOrigin = false;
                restoreVolumeOnTransition = false;
                return;
            }

            CompleteTransition();
        }

        private void CompleteTransition()
        {
            if (outgoingSource != null)
            {
                outgoingSource.Stop();
                outgoingSource.clip = null;
                outgoingSource.volume = 1f;
            }

            currentSource = incomingSource;
            if (restoreVolumeOnTransition)
                volumeScale = 1f;
            if (currentSource != null)
                currentSource.volume = volume * volumeScale;

            outgoingSource = null;
            incomingSource = null;
            restoreVolumeOnTransition = false;
        }
    }
}
