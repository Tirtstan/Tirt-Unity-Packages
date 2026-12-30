using System.Collections.Generic;

namespace Tirt.AgentKit.Performance
{
    public enum PerformanceCaptureStatus
    {
        Completed,
        Failed,
    }

    public enum PerformanceCaptureSource
    {
        Player,
        Editor,
    }

    /// <summary>Structured JSON performance capture report for comparing commits and hardware.</summary>
    public sealed class PerformanceCaptureReport
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public PerformanceCaptureStatus Status { get; set; }
        public string Error { get; set; }
        public string Label { get; set; }
        public string CapturedUtc { get; set; }
        public PerformanceCaptureSource Source { get; set; }
        public PerformanceCaptureBuildInfo Build { get; set; }
        public PerformanceCaptureDeviceInfo Device { get; set; }
        public PerformanceCaptureDisplayInfo Display { get; set; }
        public PerformanceCaptureScenario Scenario { get; set; }
        public float WarmupSeconds { get; set; }
        public float DurationSeconds { get; set; }
        public int FrameCount { get; set; }
        public PerformanceFrameBudget Budget { get; set; }
        public Dictionary<PerformanceMetric, PerformanceMetricStats> Metrics { get; set; }
        public List<PerformanceMetric> UnavailableMetrics { get; set; }
        public List<PerformanceCaptureStageChange> StageChanges { get; set; }
        public List<PerformanceCaptureFrame> WorstFrames { get; set; }
        public List<PerformanceCaptureSecond> Timeline { get; set; }
        public string ProfilerLogFile { get; set; }
    }

    public sealed class PerformanceCaptureBuildInfo
    {
        public string Version { get; set; }
        public string UnityVersion { get; set; }
        public bool DevelopmentBuild { get; set; }
        public string Platform { get; set; }
        public string GraphicsApi { get; set; }
    }

    public sealed class PerformanceCaptureDeviceInfo
    {
        public string Model { get; set; }
        public string OperatingSystem { get; set; }
        public string Cpu { get; set; }
        public int CpuCores { get; set; }
        public int MemoryMb { get; set; }
        public string Gpu { get; set; }
        public int GpuMemoryMb { get; set; }
    }

    public sealed class PerformanceCaptureDisplayInfo
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public double RefreshRateHz { get; set; }
        public string FullScreenMode { get; set; }
        public string QualityLevel { get; set; }
        public int VSyncCount { get; set; }
        public int TargetFrameRate { get; set; }
        public bool Uncapped { get; set; }
        public float RenderScale { get; set; }
        public string Upscaler { get; set; }
    }

    /// <summary>
    /// Optional metadata describing what was running during a capture. Use <see cref="Name"/> and
    /// <see cref="Metadata"/> for any game, or the built-in arena fields (<see cref="Map"/>, <see cref="Mode"/>,
    /// <see cref="Bots"/>, <see cref="Seed"/>) for match-based games.
    /// </summary>
    public sealed class PerformanceCaptureScenario
    {
        public string Name { get; set; }
        public string Map { get; set; }
        public string Mode { get; set; }
        public int Bots { get; set; }
        public int Seed { get; set; }
        public Dictionary<string, string> Metadata { get; set; }
    }

    public sealed class PerformanceFrameBudget
    {
        public int Over60FpsFrames { get; set; }
        public int Over30FpsFrames { get; set; }
        public int HitchFrames { get; set; }
        public float HitchThresholdMs { get; set; }
    }

    public sealed class PerformanceMetricStats
    {
        public double Average { get; set; }
        public double P50 { get; set; }
        public double P95 { get; set; }
        public double P99 { get; set; }
        public double Max { get; set; }
    }

    public sealed class PerformanceCaptureStageChange
    {
        public float TimeSeconds { get; set; }
        public string Stage { get; set; }
    }

    public sealed class PerformanceCaptureFrame
    {
        public int Index { get; set; }
        public float TimeSeconds { get; set; }
        public string Stage { get; set; }
        public Dictionary<PerformanceMetric, double> Values { get; set; }
    }

    public sealed class PerformanceCaptureSecond
    {
        public int Second { get; set; }
        public int Frames { get; set; }
        public double AverageFrameMs { get; set; }
        public double MaxFrameMs { get; set; }
        public double? AverageCpuMainMs { get; set; }
        public double? AverageGpuMs { get; set; }
        public double? GcAllocBytes { get; set; }
    }
}
