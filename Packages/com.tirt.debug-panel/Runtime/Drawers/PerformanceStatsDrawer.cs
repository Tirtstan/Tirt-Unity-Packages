using System.Collections.Generic;
using ImGuiNET;
using UnityEngine;
using UnityEngine.Profiling;

namespace Tirt.DebugPanel
{
    /// <summary>Built-in Dear ImGui tab displaying live frame timing, display, and memory statistics.</summary>
    [DebugDrawer(
        "Presentation",
        Order = 10,
        Description = "Inspect live frame timing, display, and memory statistics."
    )]
    public sealed class PerformanceStatsDrawer : IDebugDrawer, IDebugDrawerTabLifecycle
    {
        private const int MaxFrameSamples = 120;
        private const float SnapshotIntervalSeconds = 0.5f;
        private const double BytesPerMegabyte = 1024d * 1024d;

        public string DebugTabName => "Performance";

        private readonly Queue<float> frameTimesMs = new();
        private readonly FrameTiming[] frameTimings = new FrameTiming[1];
        private string[] qualityNames;

        private float nextSnapshotRealtime;
        private float averageFrameTimeMs;
        private float minimumFps;
        private float maximumFps;
        private double cpuFrameTimeMs;
        private double gpuFrameTimeMs;
        private long managedHeapUsedBytes;
        private long totalAllocatedBytes;
        private long totalReservedBytes;

        public void OnDebugTabOpened()
        {
            frameTimesMs.Clear();
            nextSnapshotRealtime = 0f;
            CaptureSnapshot();
        }

        public void DrawDebugImGui()
        {
            SampleFrame();

            if (Time.realtimeSinceStartup >= nextSnapshotRealtime)
                CaptureSnapshot();

            DrawFrameTimingSection();
            DrawDisplaySection();
            DrawMemorySection();
        }

        private void SampleFrame()
        {
            float frameTimeMs = Time.unscaledDeltaTime * 1000f;
            if (frameTimeMs <= 0f)
                return;

            frameTimesMs.Enqueue(frameTimeMs);
            if (frameTimesMs.Count > MaxFrameSamples)
                frameTimesMs.Dequeue();
        }

        private void CaptureSnapshot()
        {
            CaptureFrameSampleSummary();
            CaptureCpuAndGpuTiming();

            managedHeapUsedBytes = Profiler.GetMonoUsedSizeLong();
            totalAllocatedBytes = Profiler.GetTotalAllocatedMemoryLong();
            totalReservedBytes = Profiler.GetTotalReservedMemoryLong();
            nextSnapshotRealtime = Time.realtimeSinceStartup + SnapshotIntervalSeconds;
        }

        private void CaptureFrameSampleSummary()
        {
            if (frameTimesMs.Count == 0)
            {
                averageFrameTimeMs = 0f;
                minimumFps = 0f;
                maximumFps = 0f;
                return;
            }

            float totalFrameTimeMs = 0f;
            float shortestFrameTimeMs = float.MaxValue;
            float longestFrameTimeMs = 0f;

            foreach (float frameTimeMs in frameTimesMs)
            {
                totalFrameTimeMs += frameTimeMs;
                shortestFrameTimeMs = Mathf.Min(shortestFrameTimeMs, frameTimeMs);
                longestFrameTimeMs = Mathf.Max(longestFrameTimeMs, frameTimeMs);
            }

            averageFrameTimeMs = totalFrameTimeMs / frameTimesMs.Count;
            minimumFps = 1000f / longestFrameTimeMs;
            maximumFps = 1000f / shortestFrameTimeMs;
        }

        private void CaptureCpuAndGpuTiming()
        {
            FrameTimingManager.CaptureFrameTimings();
            uint timingCount = FrameTimingManager.GetLatestTimings(1, frameTimings);
            if (timingCount == 0)
            {
                cpuFrameTimeMs = 0d;
                gpuFrameTimeMs = 0d;
                return;
            }

            cpuFrameTimeMs = frameTimings[0].cpuFrameTime;
            gpuFrameTimeMs = frameTimings[0].gpuFrameTime;
        }

        private void DrawFrameTimingSection()
        {
            ImGui.TextColored(DebugPanelUi.Accent, "Frame Timing");

            if (averageFrameTimeMs <= 0f)
            {
                ImGui.TextDisabled("Collecting frame samples...");
                return;
            }

            ImGui.Text($"FPS: {1000f / averageFrameTimeMs:F1}");
            ImGui.Text($"Frame Time: {averageFrameTimeMs:F2} ms");
            ImGui.Text($"Recent FPS Range: {minimumFps:F1} - {maximumFps:F1}");
            ImGui.TextDisabled($"Based on the latest {frameTimesMs.Count} rendered debug-menu frames.");

            if (cpuFrameTimeMs > 0d)
                ImGui.Text($"CPU Frame Time: {cpuFrameTimeMs:F2} ms");
            else
                ImGui.TextDisabled("CPU Frame Time: unavailable");

            if (gpuFrameTimeMs > 0d)
                ImGui.Text($"GPU Frame Time: {gpuFrameTimeMs:F2} ms");
            else
                ImGui.TextDisabled("GPU Frame Time: unavailable");
        }

        private void DrawDisplaySection()
        {
            qualityNames ??= QualitySettings.names;
            int qualityLevel = QualitySettings.GetQualityLevel();
            string qualityLabel =
                qualityLevel >= 0 && qualityLevel < qualityNames.Length
                    ? qualityNames[qualityLevel]
                    : $"Level {qualityLevel}";

            ImGui.Separator();
            ImGui.TextColored(DebugPanelUi.Accent, "Display");
            ImGui.Text(
                $"Resolution: {Screen.width} x {Screen.height} @ {Screen.currentResolution.refreshRateRatio.value:F2} Hz"
            );
            ImGui.Text(
                $"FPS Limit: {(Application.targetFrameRate > 0 ? Application.targetFrameRate.ToString() : "Unlimited")}"
            );
            ImGui.Text($"VSync Count: {QualitySettings.vSyncCount}");
            ImGui.Text($"Quality Level: {qualityLabel}");
        }

        private void DrawMemorySection()
        {
            ImGui.Separator();
            ImGui.TextColored(DebugPanelUi.Accent, "Memory");
            ImGui.Text($"Managed Heap Used: {ToMegabytes(managedHeapUsedBytes):F1} MB");
            ImGui.Text($"Total Allocated: {ToMegabytes(totalAllocatedBytes):F1} MB");
            ImGui.Text($"Total Reserved: {ToMegabytes(totalReservedBytes):F1} MB");
        }

        private static double ToMegabytes(long bytes) => bytes / BytesPerMegabyte;
    }
}
