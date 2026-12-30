using System;
using Tirt.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace Tirt.Audio
{
    /// <summary>Inspector configuration for one mixer-group pool hosted by <see cref="AudioServiceHost"/>.</summary>
    [Serializable]
    public struct AudioPoolGroupConfig
    {
        public AudioMixerGroup MixerGroup;

        [Min(1)]
        public int DefaultCapacity;

        [Min(1)]
        public int MaxSize;

        [Range(0, 256)]
        public int Priority;
    }

    /// <summary>
    /// Ready-to-use persistent scene host for <see cref="AudioPoolService"/> and <see cref="MusicDirector"/>.
    /// Drop into a starter scene to wire mixer groups, UI/SFX pooling, and music playback with zero boilerplate.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class AudioServiceHost : PersistentSingleton<AudioServiceHost>
    {
        [Header("Mixer & Pools")]
        [SerializeField]
        private AudioMixer masterMixer;

        [SerializeField]
        private AudioMixerGroup musicMixerGroup;

        [SerializeField]
        private AudioPoolGroupConfig[] poolConfigs;

        [Header("Music Sources")]
        [SerializeField]
        private AudioSource musicSourceA;

        [SerializeField]
        private AudioSource musicSourceB;

        public AudioMixer MasterMixer => masterMixer;
        public AudioPoolService Pools { get; private set; }
        public MusicDirector Music { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            if (Instance != this)
                return;

            Pools = new AudioPoolService(transform, setAsActive: true);
            if (poolConfigs != null)
            {
                for (int i = 0; i < poolConfigs.Length; i++)
                {
                    AudioPoolGroupConfig cfg = poolConfigs[i];
                    Pools.RegisterPool(
                        cfg.MixerGroup,
                        Mathf.Max(1, cfg.DefaultCapacity),
                        Mathf.Max(1, cfg.MaxSize),
                        cfg.Priority > 0 ? cfg.Priority : 128
                    );
                }
            }

            if (musicSourceA != null && musicSourceB != null)
                Music = new MusicDirector(musicSourceA, musicSourceB, musicMixerGroup);
        }

        private void Update()
        {
            Pools?.Tick();
            Music?.Tick(Time.unscaledDeltaTime);
        }

        private void LateUpdate() => Pools?.LateTick();

        protected override void OnDestroy()
        {
            if (Instance == this)
            {
                Music?.Stop();
                Pools?.Dispose();
                Pools = null;
                Music = null;
            }

            base.OnDestroy();
        }
    }
}
