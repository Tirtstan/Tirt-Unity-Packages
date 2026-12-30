using NUnit.Framework;

namespace Tirt.ScreenShake.Tests
{
    public sealed class ScreenShakeTests
    {
        private float fakeTime;

        [SetUp]
        public void SetUp()
        {
            fakeTime = 10f;
            ScreenShakeMixer.ResetAll();
            ScreenShakeMixer.AccessibilityScaleProvider = null;
            ScreenShakeMixer.OtherCombatSourceCountProvider = null;
            ScreenShakeMixer.ClockProvider = () => fakeTime;
        }

        [TearDown]
        public void TearDown()
        {
            ScreenShakeMixer.ResetAll();
            ScreenShakeMixer.AccessibilityScaleProvider = null;
            ScreenShakeMixer.OtherCombatSourceCountProvider = null;
            ScreenShakeMixer.ClockProvider = null;
        }

        [Test]
        public void AccessibilityZero_SuppressesAllShakes()
        {
            ScreenShakeMixer.AccessibilityScaleProvider = () => 0f;
            Assert.That(ScreenShakeMixer.Mix(ScreenShakeChannel.LocalCombat, 2f, 0.5f), Is.EqualTo(0f));
            Assert.That(ScreenShakeMixer.TotalLevel(), Is.EqualTo(0f));
        }

        [Test]
        public void LocalCombat_DucksNonLocalChannels()
        {
            float localScale = ScreenShakeMixer.Mix(ScreenShakeChannel.LocalCombat, 1f, 1f);
            Assert.That(localScale, Is.EqualTo(1f).Within(0.001f));

            float worldAmplitude = ScreenShakeMixer.MixAmplitude(ScreenShakeChannel.World, 1f, 1f);
            float expected = ScreenShakeMixer.Tuning.WorldGain * ScreenShakeMixer.Tuning.DuckedGain;
            Assert.That(worldAmplitude, Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void WorldChannel_MergesOverlappingImpulses()
        {
            float first = ScreenShakeMixer.MixAmplitude(ScreenShakeChannel.World, 2f, 1f);
            float secondSameSize = ScreenShakeMixer.MixAmplitude(ScreenShakeChannel.World, 2f, 1f);
            Assert.That(first, Is.EqualTo(2f * ScreenShakeMixer.Tuning.WorldGain).Within(0.001f));
            Assert.That(secondSameSize, Is.EqualTo(0f).Within(0.001f));

            float bigger = ScreenShakeMixer.MixAmplitude(ScreenShakeChannel.World, 3f, 1f);
            Assert.That(bigger, Is.EqualTo(1f * ScreenShakeMixer.Tuning.WorldGain).Within(0.001f));
        }

        [Test]
        public void OtherCombat_ScalesDownWithCrowdCountAndDecaysOverTime()
        {
            ScreenShakeMixer.OtherCombatSourceCountProvider = () => 4;
            float amp = ScreenShakeMixer.MixAmplitude(ScreenShakeChannel.OtherCombat, 2f, 1f);
            Assert.That(amp, Is.EqualTo(2f * ScreenShakeMixer.Tuning.OtherCombatGain / 2f).Within(0.001f));

            fakeTime += 1.1f;
            Assert.That(ScreenShakeMixer.TotalLevel(), Is.EqualTo(0f));
        }
    }
}
