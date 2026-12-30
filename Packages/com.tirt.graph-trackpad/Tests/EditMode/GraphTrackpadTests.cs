using NUnit.Framework;

namespace Tirt.GraphTrackpad.Tests
{
    public sealed class GraphTrackpadTests
    {
        [Test]
        public void Settings_HasSaneDefaults()
        {
            GraphTrackpadSettings settings = GraphTrackpadSettings.instance;
            Assert.That(settings, Is.Not.Null);
            Assert.That(settings.PanSpeed, Is.GreaterThan(0f));
            Assert.That(settings.PinchZoomSensitivity, Is.GreaterThan(0f));
            Assert.That(settings.ModifierZoomSensitivity, Is.GreaterThan(0f));
        }

        [Test]
        public void NativeBridge_InstallsTogglesConsumeAndPollsCleanlyOnMacOS()
        {
#if UNITY_EDITOR_OSX
            Assert.That(MacGraphTrackpadNative.EnsureInstalled(), Is.True, MacGraphTrackpadNative.LoadError);
            Assert.DoesNotThrow(() => MacGraphTrackpadNative.SetConsumeMagnify(true));
            Assert.DoesNotThrow(() => MacGraphTrackpadNative.SetConsumeMagnify(false));
            Assert.That(MacGraphTrackpadNative.TryPoll(out MacGraphTrackpadState state), Is.True);
            Assert.That(state.PrimaryScreenHeight, Is.GreaterThanOrEqualTo(0f));
#else
            Assert.That(MacGraphTrackpadNative.IsSupportedOnPlatform, Is.False);
#endif
        }
    }
}
