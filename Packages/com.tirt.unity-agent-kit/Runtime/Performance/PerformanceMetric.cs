using System.Collections.Generic;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;

namespace Tirt.AgentKit.Performance
{
    public enum PerformanceMetric
    {
        FrameMs,
        CpuMainMs,
        CpuRenderMs,
        GpuMs,
        ScriptsUpdateMs,
        ScriptsLateUpdateMs,
        ScriptsFixedUpdateMs,
        PhysicsMs,
        AnimationMs,
        ParticlesMs,
        UiCanvasMs,
        RenderingMs,
        PresentWaitMs,
        NetworkMs,
        GcCollectMs,
        GcAllocBytes,
        DrawCalls,
        SetPassCalls,
        Batches,
        Triangles,
        GcUsedBytes,
        SystemUsedBytes,
    }

    public readonly struct PerformanceMetricDefinition
    {
        public readonly PerformanceMetric Metric;
        public readonly ProfilerCategory Category;
        public readonly string[] RecorderNames;
        public readonly bool NanosecondsToMilliseconds;
        public readonly bool ZeroMeansUnavailable;

        public PerformanceMetricDefinition(
            PerformanceMetric metric,
            ProfilerCategory category,
            bool nanosecondsToMilliseconds,
            params string[] recorderNames
        )
            : this(metric, category, nanosecondsToMilliseconds, false, recorderNames) { }

        public PerformanceMetricDefinition(
            PerformanceMetric metric,
            ProfilerCategory category,
            bool nanosecondsToMilliseconds,
            bool zeroMeansUnavailable,
            params string[] recorderNames
        )
        {
            Metric = metric;
            Category = category;
            RecorderNames = recorderNames;
            NanosecondsToMilliseconds = nanosecondsToMilliseconds;
            ZeroMeansUnavailable = zeroMeansUnavailable;
        }

        public bool UsesRecorders => RecorderNames.Length > 0;
    }

    [NoAutoStaticsCleanup]
    public static class PerformanceMetrics
    {
        public static readonly IReadOnlyList<PerformanceMetricDefinition> All = new[]
        {
            new PerformanceMetricDefinition(PerformanceMetric.FrameMs, ProfilerCategory.Internal, false),
            new PerformanceMetricDefinition(
                PerformanceMetric.CpuMainMs,
                ProfilerCategory.Internal,
                true,
                true,
                "CPU Main Thread Frame Time"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.CpuRenderMs,
                ProfilerCategory.Internal,
                true,
                true,
                "CPU Render Thread Frame Time"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.GpuMs,
                ProfilerCategory.Internal,
                true,
                true,
                "GPU Frame Time"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.ScriptsUpdateMs,
                ProfilerCategory.Scripts,
                true,
                "Update.ScriptRunBehaviourUpdate"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.ScriptsLateUpdateMs,
                ProfilerCategory.Scripts,
                true,
                "PreLateUpdate.ScriptRunBehaviourLateUpdate"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.ScriptsFixedUpdateMs,
                ProfilerCategory.Scripts,
                true,
                "FixedUpdate.ScriptRunBehaviourFixedUpdate"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.PhysicsMs,
                ProfilerCategory.Physics,
                true,
                "FixedUpdate.PhysicsFixedUpdate"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.AnimationMs,
                ProfilerCategory.Animation,
                true,
                "PreLateUpdate.DirectorUpdateAnimationBegin",
                "PreLateUpdate.DirectorUpdateAnimationEnd"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.ParticlesMs,
                ProfilerCategory.Particles,
                true,
                "PostLateUpdate.ParticleSystemEndUpdateAll"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.UiCanvasMs,
                ProfilerCategory.Gui,
                true,
                "PostLateUpdate.PlayerUpdateCanvases"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.RenderingMs,
                ProfilerCategory.Render,
                true,
                "PostLateUpdate.FinishFrameRendering"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.PresentWaitMs,
                ProfilerCategory.Render,
                true,
                "Gfx.WaitForPresentOnGfxThread"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.NetworkMs,
                ProfilerCategory.Scripts,
                true,
                "NetworkManager.TransportPoll",
                "NetworkManager.HandleIncomingData"
            ),
            new PerformanceMetricDefinition(PerformanceMetric.GcCollectMs, ProfilerCategory.Memory, true, "GC.Collect"),
            new PerformanceMetricDefinition(
                PerformanceMetric.GcAllocBytes,
                ProfilerCategory.Memory,
                false,
                "GC Allocated In Frame"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.DrawCalls,
                ProfilerCategory.Render,
                false,
                "Draw Calls Count"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.SetPassCalls,
                ProfilerCategory.Render,
                false,
                "SetPass Calls Count"
            ),
            new PerformanceMetricDefinition(PerformanceMetric.Batches, ProfilerCategory.Render, false, "Batches Count"),
            new PerformanceMetricDefinition(
                PerformanceMetric.Triangles,
                ProfilerCategory.Render,
                false,
                "Triangles Count"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.GcUsedBytes,
                ProfilerCategory.Memory,
                false,
                "GC Used Memory"
            ),
            new PerformanceMetricDefinition(
                PerformanceMetric.SystemUsedBytes,
                ProfilerCategory.Memory,
                false,
                "System Used Memory"
            ),
        };
    }
}
