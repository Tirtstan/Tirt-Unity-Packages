using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Pool;

namespace Tirt.Audio
{
    /// <summary>Diagnostic snapshot of one mixer-group pool inside <see cref="AudioPoolService"/>.</summary>
    public readonly struct AudioPoolStats
    {
        public readonly string GroupName;
        public readonly int Active;
        public readonly int Inactive;
        public readonly int MaxSize;

        public AudioPoolStats(string groupName, int active, int inactive, int maxSize)
        {
            GroupName = groupName;
            Active = active;
            Inactive = inactive;
            MaxSize = maxSize;
        }
    }

    /// <summary>
    /// Category-agnostic <see cref="AudioSource"/> pooling service keyed by <see cref="AudioMixerGroup"/>.
    /// Replaces per-source <c>Update</c>/<c>LateUpdate</c> callbacks with one centralized <see cref="Tick"/> /
    /// <see cref="LateTick"/> loop, while enforcing <see cref="SoundCueSO"/> voice caps and retrigger cooldowns.
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class AudioPoolService : IDisposable
    {
        private const int DefaultPoolCapacity = 8;
        private const int DefaultPoolMaxSize = 24;
        private const int DefaultSourcePriority = 128;

        private sealed class ActiveVoice
        {
            public AudioSource Source;
            public GroupPool Pool;
            public bool IsLeased;
            public Transform FollowTarget;
            public bool HasFollowTarget;
            public SoundCueSO Cue;
        }

        private sealed class GroupPool
        {
            public readonly AudioMixerGroup Group;
            public readonly string Name;
            public readonly int Priority;
            public readonly int MaxSize;
            public readonly ObjectPool<AudioSource> Pool;
            public readonly LinkedList<ActiveVoice> ActiveVoices = new();

            private readonly Transform parent;
            private readonly GameObject sourcePrefab;

            public GroupPool(
                Transform parent,
                GameObject sourcePrefab,
                AudioMixerGroup group,
                int priority,
                int defaultCapacity,
                int maxSize
            )
            {
                this.parent = parent;
                this.sourcePrefab = sourcePrefab;
                Group = group;
                Name = group != null ? group.name : "Default";
                Priority = priority;
                MaxSize = Mathf.Max(1, maxSize);

                Pool = new ObjectPool<AudioSource>(
                    createFunc: CreateSource,
                    actionOnGet: OnGet,
                    actionOnRelease: OnRelease,
                    actionOnDestroy: OnDestroySource,
                    collectionCheck: true,
                    defaultCapacity: Mathf.Clamp(defaultCapacity, 1, MaxSize),
                    maxSize: MaxSize
                );
            }

            private AudioSource CreateSource()
            {
                GameObject instance;
                if (sourcePrefab != null)
                {
                    instance = UnityEngine.Object.Instantiate(sourcePrefab, parent);
                }
                else
                {
                    instance = new GameObject($"PooledAudio_{Name}");
                    instance.transform.SetParent(parent, false);
                    instance.AddComponent<AudioSource>();
                }

                AudioSource source = instance.GetComponent<AudioSource>();
                if (source == null)
                    source = instance.AddComponent<AudioSource>();

                source.playOnAwake = false;
                source.loop = false;
                source.priority = Priority;
                source.outputAudioMixerGroup = Group;
                return source;
            }

            private static void OnGet(AudioSource source) => source.gameObject.SetActive(true);

            private void OnRelease(AudioSource source)
            {
                source.Stop();
                source.resource = null;
                source.volume = 1f;
                source.pitch = 1f;
                source.dopplerLevel = 1f;
                source.priority = Priority;
                source.spatialBlend = 0f;
                source.spread = 0f;
                source.spatialize = false;
                source.loop = false;
                source.outputAudioMixerGroup = Group;
                source.gameObject.SetActive(false);
            }

            private static void OnDestroySource(AudioSource source)
            {
                if (source == null)
                    return;
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    UnityEngine.Object.DestroyImmediate(source.gameObject);
                    return;
                }
#endif
                UnityEngine.Object.Destroy(source.gameObject);
            }
        }

        private static AudioPoolService activeInstance;
        public static AudioPoolService Active => activeInstance;

        private readonly Transform poolRoot;
        private readonly GameObject sourcePrefab;
        private readonly Func<float> clockProvider;
        private readonly Dictionary<EntityId, GroupPool> poolsByKey = new();
        private readonly List<GroupPool> orderedPools = new();
        private readonly Dictionary<AudioSource, LinkedListNode<ActiveVoice>> voiceBySource = new();
        private readonly List<ActiveVoice> activeVoices = new();
        private readonly Dictionary<SoundCueSO, float> lastPlayedByCue = new();
        private readonly Dictionary<SoundCueSO, int> activeCountByCue = new();
        private readonly Stack<ActiveVoice> freeVoices = new();

        private bool disposed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => activeInstance = null;

        public AudioPoolService(
            Transform poolRoot,
            GameObject optionalSourcePrefab = null,
            bool setAsActive = true,
            Func<float> clockProvider = null
        )
        {
            if (poolRoot == null)
                throw new ArgumentNullException(nameof(poolRoot));

            this.poolRoot = poolRoot;
            sourcePrefab = optionalSourcePrefab;
            this.clockProvider = clockProvider;

            if (setAsActive)
                activeInstance = this;
        }

        public int TotalActiveCount => activeVoices.Count;

        public void RegisterPool(
            AudioMixerGroup group,
            int defaultCapacity = DefaultPoolCapacity,
            int maxSize = DefaultPoolMaxSize,
            int priority = DefaultSourcePriority
        )
        {
            EntityId key = GetGroupKey(group);
            if (poolsByKey.ContainsKey(key))
                return;

            var pool = new GroupPool(poolRoot, sourcePrefab, group, priority, defaultCapacity, maxSize);
            poolsByKey.Add(key, pool);
            orderedPools.Add(pool);
        }

        public bool TryGetPoolCounts(AudioMixerGroup group, out int active, out int inactive, out int maxSize)
        {
            if (poolsByKey.TryGetValue(GetGroupKey(group), out GroupPool pool))
            {
                active = pool.Pool.CountActive;
                inactive = pool.Pool.CountInactive;
                maxSize = pool.MaxSize;
                return true;
            }

            active = 0;
            inactive = 0;
            maxSize = 0;
            return false;
        }

        public void GetPoolStats(List<AudioPoolStats> results)
        {
            if (results == null)
                return;

            results.Clear();
            for (int i = 0; i < orderedPools.Count; i++)
            {
                GroupPool pool = orderedPools[i];
                results.Add(
                    new AudioPoolStats(pool.Name, pool.Pool.CountActive, pool.Pool.CountInactive, pool.MaxSize)
                );
            }
        }

        public bool IsClipInUse(AudioClip clip, AudioMixerGroup group = null)
        {
            if (clip == null)
                return false;

            if (group != null)
            {
                if (!poolsByKey.TryGetValue(GetGroupKey(group), out GroupPool pool))
                    return false;

                foreach (ActiveVoice voice in pool.ActiveVoices)
                {
                    if (voice.Source != null && voice.Source.clip == clip)
                        return true;
                }

                return false;
            }

            for (int i = 0; i < activeVoices.Count; i++)
            {
                AudioSource source = activeVoices[i].Source;
                if (source != null && source.clip == clip)
                    return true;
            }

            return false;
        }

        /// <summary>Plays a <see cref="SoundCueSO"/> respecting its voice cap and retrigger cooldown.</summary>
        public AudioSource PlayCue(
            SoundCueSO cue,
            Vector3 position,
            Transform followTarget = null,
            float volumeScale = 1f,
            float pitchScale = 1f
        )
        {
            if (disposed || cue == null || cue.Resource == null)
                return null;

            float now = Now();
            if (
                cue.MinRetriggerInterval > 0f
                && lastPlayedByCue.TryGetValue(cue, out float lastPlayed)
                && now - lastPlayed < cue.MinRetriggerInterval
            )
                return null;

            if (
                cue.MaxConcurrentVoices > 0
                && activeCountByCue.TryGetValue(cue, out int currentCount)
                && currentCount >= cue.MaxConcurrentVoices
            )
                return null;

            AudioSource source = AcquireInternal(cue.MixerGroup, leased: cue.Loop, followTarget, cue);
            if (source == null)
                return null;

            source.resource = cue.Resource;
            source.volume = Mathf.Max(0f, cue.Volume * volumeScale);
            source.pitch = Mathf.Clamp(cue.SamplePitch() * pitchScale, -3f, 3f);
            source.loop = cue.Loop;
            source.transform.position = followTarget != null ? followTarget.position : position;
            cue.Spatial.ApplyTo(source);
            source.Play();

            lastPlayedByCue[cue] = now;
            return source;
        }

        /// <summary>Acquires an unleased one-shot <see cref="AudioSource"/> automatically reclaimed when playback stops.</summary>
        public AudioSource AcquireOneShot(AudioMixerGroup group, Transform followTarget = null) =>
            AcquireInternal(group, leased: false, followTarget, cue: null);

        /// <summary>Borrows a leased <see cref="AudioSource"/> owned by the caller until <see cref="Release"/>.</summary>
        public AudioSource Borrow(AudioMixerGroup group, Transform followTarget = null) =>
            AcquireInternal(group, leased: true, followTarget, cue: null);

        /// <summary>Attaches a live voice to track <paramref name="target"/> until released or target becomes inactive.</summary>
        public void Follow(AudioSource source, Transform target)
        {
            if (source == null || target == null)
                return;

            if (!voiceBySource.TryGetValue(source, out LinkedListNode<ActiveVoice> node))
                return;

            ActiveVoice voice = node.Value;
            voice.FollowTarget = target;
            voice.HasFollowTarget = true;
            source.transform.position = target.position;
        }

        /// <summary>Stops and returns <paramref name="source"/> to its pool.</summary>
        public void Release(AudioSource source)
        {
            if (source == null || !voiceBySource.TryGetValue(source, out LinkedListNode<ActiveVoice> node))
                return;

            ReleaseNode(node);
        }

        /// <summary>Stops and returns all active voices belonging to <paramref name="group"/>.</summary>
        public void ReleaseGroup(AudioMixerGroup group)
        {
            if (!poolsByKey.TryGetValue(GetGroupKey(group), out GroupPool pool))
                return;

            while (pool.ActiveVoices.First != null)
                ReleaseNode(pool.ActiveVoices.First);
        }

        /// <summary>Stops and returns every active voice across all pools.</summary>
        public void ReleaseAll()
        {
            for (int i = activeVoices.Count - 1; i >= 0; i--)
            {
                AudioSource source = activeVoices[i].Source;
                if (source != null)
                    Release(source);
            }
        }

        /// <summary>Single centralized update loop reclaiming completed unleased sources.</summary>
        public void Tick()
        {
            if (disposed)
                return;

            for (int i = activeVoices.Count - 1; i >= 0; i--)
            {
                ActiveVoice voice = activeVoices[i];
                if (voice.Source == null)
                {
                    RemoveDeadVoiceAt(i);
                    continue;
                }

                if (voice.IsLeased)
                    continue;

                if (!voice.Source.isPlaying && voice.Source.resource != null)
                    Release(voice.Source);
            }
        }

        /// <summary>Single centralized late-update loop syncing follow transforms and stopping orphaned voices.</summary>
        public void LateTick()
        {
            if (disposed)
                return;

            for (int i = activeVoices.Count - 1; i >= 0; i--)
            {
                ActiveVoice voice = activeVoices[i];
                if (!voice.HasFollowTarget)
                    continue;

                if (voice.Source == null)
                {
                    RemoveDeadVoiceAt(i);
                    continue;
                }

                if (voice.FollowTarget == null || !voice.FollowTarget.gameObject.activeInHierarchy)
                {
                    voice.FollowTarget = null;
                    voice.HasFollowTarget = false;
                    voice.Source.Stop();
                    if (!voice.IsLeased)
                        Release(voice.Source);
                    continue;
                }

                voice.Source.transform.position = voice.FollowTarget.position;
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            ReleaseAll();
            for (int i = 0; i < orderedPools.Count; i++)
                orderedPools[i].Pool.Clear();

            poolsByKey.Clear();
            orderedPools.Clear();
            voiceBySource.Clear();
            activeVoices.Clear();
            lastPlayedByCue.Clear();
            activeCountByCue.Clear();

            if (activeInstance == this)
                activeInstance = null;
        }

        private AudioSource AcquireInternal(AudioMixerGroup group, bool leased, Transform followTarget, SoundCueSO cue)
        {
            if (disposed)
                return null;

            GroupPool pool = GetOrCreatePool(group);
            EvictOldestUnleasedAtCapacity(pool);

            AudioSource source = pool.Pool.Get();
            ActiveVoice voice = freeVoices.Count > 0 ? freeVoices.Pop() : new ActiveVoice();
            voice.Source = source;
            voice.Pool = pool;
            voice.IsLeased = leased;
            voice.FollowTarget = followTarget;
            voice.HasFollowTarget = followTarget != null;
            voice.Cue = cue;

            if (followTarget != null)
                source.transform.position = followTarget.position;

            LinkedListNode<ActiveVoice> node = pool.ActiveVoices.AddLast(voice);
            voiceBySource[source] = node;
            activeVoices.Add(voice);

            if (cue != null)
            {
                activeCountByCue.TryGetValue(cue, out int count);
                activeCountByCue[cue] = count + 1;
            }

            return source;
        }

        private void EvictOldestUnleasedAtCapacity(GroupPool pool)
        {
            if (pool.Pool.CountActive < pool.MaxSize)
                return;

            LinkedListNode<ActiveVoice> node = pool.ActiveVoices.First;
            while (node != null)
            {
                LinkedListNode<ActiveVoice> next = node.Next;
                if (!node.Value.IsLeased)
                {
                    ReleaseNode(node);
                    return;
                }

                node = next;
            }
        }

        private void ReleaseNode(LinkedListNode<ActiveVoice> node)
        {
            ActiveVoice voice = node.Value;
            AudioSource source = voice.Source;
            GroupPool pool = voice.Pool;

            pool.ActiveVoices.Remove(node);
            if (source != null)
                voiceBySource.Remove(source);

            activeVoices.Remove(voice);
            DecrementCueCount(voice.Cue);

            voice.Source = null;
            voice.Pool = null;
            voice.IsLeased = false;
            voice.FollowTarget = null;
            voice.HasFollowTarget = false;
            voice.Cue = null;
            freeVoices.Push(voice);

            if (source != null)
                pool.Pool.Release(source);
        }

        private void RemoveDeadVoiceAt(int index)
        {
            ActiveVoice voice = activeVoices[index];
            activeVoices.RemoveAt(index);
            voice.Pool?.ActiveVoices.Remove(voice);
            DecrementCueCount(voice.Cue);
            voice.Source = null;
            voice.Pool = null;
            voice.FollowTarget = null;
            voice.HasFollowTarget = false;
            voice.Cue = null;
            freeVoices.Push(voice);
        }

        private void DecrementCueCount(SoundCueSO cue)
        {
            if (cue == null || !activeCountByCue.TryGetValue(cue, out int count))
                return;

            if (count <= 1)
                activeCountByCue.Remove(cue);
            else
                activeCountByCue[cue] = count - 1;
        }

        private GroupPool GetOrCreatePool(AudioMixerGroup group)
        {
            EntityId key = GetGroupKey(group);
            if (!poolsByKey.TryGetValue(key, out GroupPool pool))
            {
                pool = new GroupPool(
                    poolRoot,
                    sourcePrefab,
                    group,
                    DefaultSourcePriority,
                    DefaultPoolCapacity,
                    DefaultPoolMaxSize
                );
                poolsByKey.Add(key, pool);
                orderedPools.Add(pool);
            }

            return pool;
        }

        private float Now() => clockProvider != null ? clockProvider() : Time.unscaledTime;

        private static EntityId GetGroupKey(AudioMixerGroup group) =>
            group != null ? group.GetEntityId() : EntityId.None;
    }
}
