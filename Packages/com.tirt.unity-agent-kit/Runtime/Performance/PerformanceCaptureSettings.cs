using System;

namespace Tirt.AgentKit.Performance
{
    public enum PerformanceProfilerLog
    {
        Off,
        Timing,
        Allocations,
    }

    public sealed class PerformanceCaptureSettings
    {
        public float WarmupSeconds { get; }
        public float DurationSeconds { get; }
        public string Label { get; }
        public string OutputDirectory { get; }
        public PerformanceProfilerLog ProfilerLog { get; }

        public PerformanceCaptureSettings(
            float warmupSeconds,
            float durationSeconds,
            string label,
            string outputDirectory,
            PerformanceProfilerLog profilerLog
        )
        {
            if (!(warmupSeconds >= 0f) || float.IsInfinity(warmupSeconds))
                throw new ArgumentOutOfRangeException(
                    nameof(warmupSeconds),
                    warmupSeconds,
                    "Warmup expected finite seconds >= 0."
                );
            if (!(durationSeconds > 0f) || float.IsInfinity(durationSeconds))
                throw new ArgumentOutOfRangeException(
                    nameof(durationSeconds),
                    durationSeconds,
                    "Duration expected finite seconds > 0."
                );
            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new ArgumentException(
                    "Output directory expected a path; actual: empty.",
                    nameof(outputDirectory)
                );
            if (!Enum.IsDefined(typeof(PerformanceProfilerLog), profilerLog))
                throw new ArgumentOutOfRangeException(
                    nameof(profilerLog),
                    profilerLog,
                    $"Profiler log expected one of {string.Join(", ", Enum.GetNames(typeof(PerformanceProfilerLog)))}."
                );

            WarmupSeconds = warmupSeconds;
            DurationSeconds = durationSeconds;
            Label = label ?? string.Empty;
            OutputDirectory = outputDirectory;
            ProfilerLog = profilerLog;
        }
    }
}
