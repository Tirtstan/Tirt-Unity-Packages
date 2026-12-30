using System;
using UnityEngine;

namespace Tirt.Audio
{
    public enum MusicLoopPlayback
    {
        Repeat,
        PlayOnce,
    }

    /// <summary>Beat count since the current section began, including its bar and beat within the bar.</summary>
    public readonly struct MusicBeat
    {
        public readonly int Index;
        public readonly int Bar;
        public readonly int BeatInBar;

        public MusicBeat(int index, int bar, int beatInBar)
        {
            Index = index;
            Bar = bar;
            BeatInBar = beatInBar;
        }
    }

    /// <summary>Authored opening/loop/ending clips and intro-handoff timing for one music cue.</summary>
    [Serializable]
    public sealed class MusicCue
    {
        [Header("Clips")]
        [SerializeField]
        [Tooltip("Optional opening clip. If Loop is unset, this plays once as a stinger.")]
        private AudioClip intro;

        [SerializeField]
        [Tooltip("Main clip after the intro. Loop Playback chooses whether it repeats or plays once.")]
        private AudioClip loop;

        [SerializeField]
        [Tooltip("Optional closing clip played when the cue ends.")]
        private AudioClip ending;

        [Header("Playback")]
        [SerializeField]
        [Tooltip("Whether the main clip repeats or plays once before leaving silence.")]
        private MusicLoopPlayback loopPlayback = MusicLoopPlayback.Repeat;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds to fade out at the end of a clip that plays once. Repeating loops ignore this.")]
        private float playOnceFadeOutSeconds;

        [Header("Timing")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("Tempo in BPM for this cue. Set to 0 to inherit the track tempo.")]
        private float beatsPerMinuteOverride;

        [SerializeField]
        [Min(1)]
        [Tooltip("Bar boundary where the loop starts, counted from the beginning of the intro.")]
        private int introTransitionBar = 1;

        [SerializeField]
        [Min(0)]
        [Tooltip("Beats before Intro Transition Bar when the loop starts (for quiet intro tails).")]
        private int introTransitionLeadBeats;

        public AudioClip Intro => intro;
        public AudioClip Loop => loop;
        public AudioClip Ending => ending;
        public MusicLoopPlayback LoopPlayback => loopPlayback;
        public float PlayOnceFadeOutSeconds => playOnceFadeOutSeconds;
        public int IntroTransitionBar => introTransitionBar;
        public int IntroTransitionLeadBeats => introTransitionLeadBeats;
        public bool HasOpening => intro != null || loop != null;

        public float ResolveBeatsPerMinute(float trackBpm) =>
            beatsPerMinuteOverride > 0f ? beatsPerMinuteOverride : trackBpm;
    }

    /// <summary>Reusable beat-timed music track with an optional alternate loop (intensity layer) and stingers.</summary>
    [CreateAssetMenu(fileName = "MusicTrack", menuName = "Tirt/Audio/Music Track")]
    public sealed class MusicTrackSO : ScriptableObject
    {
        [Header("Timing")]
        [SerializeField]
        [Min(0f)]
        private float beatsPerMinute;

        [SerializeField]
        [Min(1)]
        private int beatsPerBar = 4;

        [SerializeField]
        [Min(0f)]
        private float crossfadeSeconds = 0.5f;

        [Header("Main")]
        [SerializeField]
        private MusicCue main = new();

        [SerializeField]
        [Tooltip("Optional alternate intensity loop entered on bar boundary or immediately.")]
        private AudioClip alternateLoop;

        public float BeatsPerMinute => beatsPerMinute;
        public int BeatsPerBar => beatsPerBar;
        public float CrossfadeSeconds => crossfadeSeconds;
        public MusicCue Main => main;
        public AudioClip AlternateLoop => alternateLoop;
    }
}
