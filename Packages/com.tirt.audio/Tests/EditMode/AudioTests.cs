using NUnit.Framework;
using UnityEngine;

namespace Tirt.Audio.Tests
{
    public sealed class AudioTests
    {
        private GameObject rootGo;
        private AudioClip dummyClip;

        [SetUp]
        public void SetUp()
        {
            rootGo = new GameObject("AudioPoolTestRoot");
            dummyClip = AudioClip.Create("TestTone", 4410, 1, 44100, false);
        }

        [TearDown]
        public void TearDown()
        {
            if (rootGo != null)
                Object.DestroyImmediate(rootGo);
            if (dummyClip != null)
                Object.DestroyImmediate(dummyClip);
        }

        [Test]
        public void AudioMixerSettings_LinearDecibelConversionRoundTrips()
        {
            Assert.That(AudioMixerSettings.LinearToDecibels(0f), Is.EqualTo(AudioMixerSettings.MinDecibels));
            Assert.That(AudioMixerSettings.LinearToDecibels(1f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(AudioMixerSettings.LinearToDecibels(0.5f), Is.EqualTo(-6.0206f).Within(0.01f));

            float roundTrip = AudioMixerSettings.DecibelsToLinear(AudioMixerSettings.LinearToDecibels(0.35f));
            Assert.That(roundTrip, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(AudioMixerSettings.DecibelsToLinear(-80f), Is.EqualTo(0f));
        }

        [Test]
        public void AudioPoolService_EnforcesCapacityEvictionAndProtectsLeasedVoices()
        {
            using var service = new AudioPoolService(rootGo.transform, setAsActive: false);
            service.RegisterPool(null, defaultCapacity: 2, maxSize: 2);

            AudioSource leased = service.Borrow(null);
            AudioSource unleased = service.AcquireOneShot(null);
            Assert.That(service.TotalActiveCount, Is.EqualTo(2));

            // Requesting a 3rd voice should evict the unleased one and keep the leased one alive.
            AudioSource third = service.AcquireOneShot(null);
            Assert.That(service.TotalActiveCount, Is.EqualTo(2));
            Assert.That(third, Is.SameAs(unleased));
            Assert.That(leased.gameObject.activeSelf, Is.True);

            service.Release(leased);
            service.Release(third);
            Assert.That(service.TotalActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void SoundCueSO_EnforcesCooldownAndMaxConcurrentVoices()
        {
            float fakeTime = 1f;
            using var service = new AudioPoolService(rootGo.transform, setAsActive: false, clockProvider: () =>
                fakeTime
            );
            SoundCueSO cue = ScriptableObject.CreateInstance<SoundCueSO>();
            try
            {
                cue.ConfigureRuntime(
                    dummyClip,
                    null,
                    baseVolume: 0.8f,
                    maxVoices: 2,
                    cooldownSeconds: 0.1f,
                    isLoop: true
                );

                AudioSource first = service.PlayCue(cue, Vector3.zero);
                Assert.That(first, Is.Not.Null);

                // Blocked by retrigger cooldown
                Assert.That(service.PlayCue(cue, Vector3.zero), Is.Null);

                fakeTime += 0.2f;
                AudioSource second = service.PlayCue(cue, Vector3.zero);
                Assert.That(second, Is.Not.Null);

                // Blocked by maxConcurrentVoices == 2
                fakeTime += 0.2f;
                Assert.That(service.PlayCue(cue, Vector3.zero), Is.Null);

                // Releasing one frees a voice slot
                service.Release(first);
                AudioSource third = service.PlayCue(cue, Vector3.zero);
                Assert.That(third, Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(cue);
            }
        }

        [Test]
        public void AudioPoolService_LateTickFollowsTargetAndStopsWhenDisabled()
        {
            using var service = new AudioPoolService(rootGo.transform, setAsActive: false);
            var target = new GameObject("FollowTarget");
            try
            {
                target.transform.position = new Vector3(1f, 2f, 3f);
                AudioSource source = service.AcquireOneShot(null, target.transform);
                Assert.That(source.transform.position, Is.EqualTo(new Vector3(1f, 2f, 3f)));

                target.transform.position = new Vector3(7f, 8f, 9f);
                service.LateTick();
                Assert.That(source.transform.position, Is.EqualTo(new Vector3(7f, 8f, 9f)));

                target.SetActive(false);
                service.LateTick();
                Assert.That(service.TotalActiveCount, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
