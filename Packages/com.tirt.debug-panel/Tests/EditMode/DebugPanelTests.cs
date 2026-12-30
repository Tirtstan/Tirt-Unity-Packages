using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Tirt.DebugPanel.Tests
{
    public sealed class DebugPanelTests
    {
        [DebugDrawer("Audio", Order = 5, Description = "Test drawer description")]
        private sealed class AttributedDrawer : IDebugDrawer
        {
            public string DebugTabName => "Sample";

            public void DrawDebugImGui() { }
        }

        [TearDown]
        public void TearDown()
        {
            DebugPanelRegistry.Clear();
            DebugLogBuffer.Clear();
        }

        [Test]
        public void Registry_ResolvesAttributeMetadataAndUnregistersCleanly()
        {
            var drawer = new AttributedDrawer();
            DebugPanelRegistry.Register(drawer);

            (string cat, int order, string desc) = DebugPanelRegistry.ResolveMetadata(drawer);
            Assert.That(cat, Is.EqualTo("Audio"));
            Assert.That(order, Is.EqualTo(5));
            Assert.That(desc, Is.EqualTo("Test drawer description"));

            DebugPanelRegistry.Unregister(drawer);
            DebugPanelRegistry.SetCategoryOrder("Gameplay", "Audio", "Tools");
            Assert.That(
                DebugPanelRegistry.GetCategoryOrder("Gameplay"),
                Is.LessThan(DebugPanelRegistry.GetCategoryOrder("Audio"))
            );
        }

        [Test]
        public void LogBuffer_CapturesBoundedHistoryAndClears()
        {
            DebugLogBuffer.Clear();
            DebugLogBuffer.RecordForTests(LogType.Warning, "test-warning");
            DebugLogBuffer.RecordForTests(LogType.Error, "test-error", "stack-line");

            List<DebugLogEntry> snapshot = DebugLogBuffer.GetSnapshot();
            Assert.That(snapshot.Count, Is.EqualTo(2));
            Assert.That(snapshot[0].Message, Is.EqualTo("test-warning"));
            Assert.That(snapshot[1].StackTrace, Is.EqualTo("stack-line"));

            DebugLogBuffer.Clear();
            Assert.That(DebugLogBuffer.GetSnapshot().Count, Is.EqualTo(0));
        }
    }
}
