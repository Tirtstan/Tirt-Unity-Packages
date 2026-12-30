using NUnit.Framework;
using UnityEngine;

namespace Tirt.SceneFlow.Tests
{
    public sealed class SceneFlowTests
    {
        private sealed class FakeOverlay : ILoadingOverlay
        {
            public float DefaultFadeInDuration => 0.2f;
            public int ForceHideCount;

            public Awaitable ShowAsync(float? durationOverride = null) => null;

            public Awaitable HideAsync() => null;

            public void ForceHide() => ForceHideCount++;
        }

        [Test]
        public void SetOverlay_StoresCustomOverlayReference()
        {
            var go = new GameObject("SceneFlowTest");
            try
            {
                SceneFlowService service = go.AddComponent<SceneFlowService>();
                var overlay = new FakeOverlay();
                service.SetOverlay(overlay);
                Assert.That(service.Overlay, Is.SameAs(overlay));
                Assert.That(service.IsLoading, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
