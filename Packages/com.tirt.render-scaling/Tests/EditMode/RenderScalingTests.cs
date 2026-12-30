using System.Collections.Generic;
using NUnit.Framework;

namespace Tirt.RenderScaling.Tests
{
    public sealed class RenderScalingTests
    {
        [Test]
        public void NominalScalePercent_MatchesPresetsAndNativeWhenOff()
        {
            Assert.That(
                RenderScaling.GetNominalRenderScalePercent(RenderScalingPreset.Performance, RenderUpscaler.Off),
                Is.EqualTo(100)
            );
            Assert.That(
                RenderScaling.GetNominalRenderScalePercent(RenderScalingPreset.Balanced, RenderUpscaler.MetalFxSpatial),
                Is.EqualTo(67)
            );
            Assert.That(
                RenderScaling.GetNominalRenderScalePercent(RenderScalingPreset.Quality, RenderUpscaler.Dlss),
                Is.EqualTo(67)
            );
            Assert.That(RenderScaling.IsSupported(RenderUpscaler.Off), Is.True);
        }

        [Test]
        public void VideoDisplayUtility_PreservesCustomMaxFpsValues()
        {
            IReadOnlyList<int> options = VideoDisplayUtility.GetMaxFpsOptions(90);
            Assert.That(options[0], Is.EqualTo(-1));
            Assert.That(options, Does.Contain(90));
            Assert.That(VideoDisplayUtility.GetMaxFpsDisplayName(-1), Is.EqualTo("Unlimited"));
            Assert.That(VideoDisplayUtility.GetMaxFpsDisplayName(120), Is.EqualTo("120"));
            Assert.That(VideoDisplayUtility.GetMaxFpsDisplayName(90), Is.EqualTo("Custom (90)"));
        }
    }
}
