using NUnit.Framework;
using UnityEngine;

namespace Tirt.Haptics.Tests
{
    public sealed class HapticsPackageTests
    {
        private sealed class FakeOutput : IHapticOutput
        {
            public bool IsValid => true;
            public float LastLow;
            public float LastHigh;
            public int ResetCount;

            public void SetMotorSpeeds(float lowFrequency, float highFrequency)
            {
                LastLow = lowFrequency;
                LastHigh = highFrequency;
            }

            public void Reset()
            {
                LastLow = 0f;
                LastHigh = 0f;
                ResetCount++;
            }
        }

        [Test]
        public void HapticMixer_PriorityDucksLowerLayersAndRespectsUiOnly()
        {
            HapticProfileAsset impact = ScriptableObject.CreateInstance<HapticProfileAsset>();
            HapticProfileAsset ui = ScriptableObject.CreateInstance<HapticProfileAsset>();
            try
            {
                impact.ConfigureRuntime(HapticChannel.Impact, 90, 0.5f, 0.8f, 0.4f);
                ui.ConfigureRuntime(HapticChannel.Ui, 30, 0.5f, 0.2f, 0.6f);

                var mixer = new HapticMixer();
                mixer.Add(impact, 1f, 0f);
                mixer.Add(ui, 1f, 0f);

                Vector2 combined = mixer.Evaluate(0.1f, uiOnly: false);
                Assert.That(combined.x, Is.GreaterThanOrEqualTo(0.8f));

                Vector2 paused = mixer.Evaluate(0.1f, uiOnly: true);
                Assert.That(paused.x, Is.EqualTo(0.2f).Within(0.01f));
                Assert.That(paused.y, Is.EqualTo(0.6f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(impact);
                Object.DestroyImmediate(ui);
            }
        }

        [Test]
        public void HapticRouter_DrivesAndResetsOutputsCleanly()
        {
            HapticProfileAsset profile = ScriptableObject.CreateInstance<HapticProfileAsset>();
            try
            {
                profile.ConfigureRuntime(HapticChannel.Impact, 80, 0.2f, 0.5f, 0.5f);
                var output = new FakeOutput();
                var router = new HapticRouter { GlobalIntensity = 1f, MotorActivationFloor = 0.1f };
                router.BindOutputs(1, new IHapticOutput[] { output });

                HapticHandle handle = router.Play(1, profile, 1f, now: 10f);
                Assert.That(handle.IsValid, Is.True);

                router.Tick(10.05f);
                Assert.That(output.LastLow, Is.GreaterThan(0.5f));

                router.Tick(10.5f);
                Assert.That(output.LastLow, Is.EqualTo(0f));
                Assert.That(output.ResetCount, Is.GreaterThanOrEqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(profile);
            }
        }
    }
}
