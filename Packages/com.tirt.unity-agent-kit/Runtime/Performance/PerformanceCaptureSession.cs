using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace Tirt.AgentKit.Performance
{
    public enum PerformanceCaptureState
    {
        NotStarted,
        WarmingUp,
        Recording,
        Completed,
        Failed,
    }

    /// <summary>
    /// Records per-frame timings, profiler markers, and render/memory counters for a fixed duration after warmup,
    /// then writes a <see cref="PerformanceCaptureReport"/>. Ensures directories exist before starting binary profiler
    /// logs and uses Unity 6.7 <see cref="Awaitable"/> with zero external async dependencies.
    /// </summary>
    public sealed class PerformanceCaptureSession
    {
        private const float HitchThresholdMs = 50f;
        private const double Over60FpsMs = 1000d / 60d;
        private const double Over30FpsMs = 1000d / 30d;
        private const double NanosecondsPerMillisecond = 1_000_000d;
        private const int WorstFrameCount = 10;
        private const int InitialFrameCapacity = 8192;

        private readonly PerformanceCaptureSettings settings;
        private readonly PerformanceCaptureSource source;
        private readonly PerformanceCaptureScenario scenario;
        private readonly Func<string> stageProvider;
        private readonly string pathStem;

        private readonly ProfilerRecorder[][] recorders = new ProfilerRecorder[PerformanceMetrics.All.Count][];
        private readonly List<double>[] samples = new List<double>[PerformanceMetrics.All.Count];
        private readonly List<float> frameTimes = new(InitialFrameCapacity);
        private readonly List<string> frameStages = new(InitialFrameCapacity);
        private readonly List<PerformanceCaptureStageChange> stageChanges = new();

        private double phaseStartRealtime;

        public PerformanceCaptureState State { get; private set; }
        public PerformanceCaptureReport Report { get; private set; }
        public string ReportPath { get; private set; }

        public float PhaseElapsedSeconds =>
            State is PerformanceCaptureState.WarmingUp or PerformanceCaptureState.Recording
                ? (float)(Time.realtimeSinceStartupAsDouble - phaseStartRealtime)
                : 0f;

        public PerformanceCaptureSession(
            PerformanceCaptureSource source,
            PerformanceCaptureSettings settings,
            PerformanceCaptureScenario scenario,
            Func<string> stageProvider = null
        )
        {
            this.source = source;
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.scenario = scenario;
            this.stageProvider = stageProvider;
            pathStem = PerformanceCaptureReports.CreatePathStem(source, settings);

            for (int i = 0; i < PerformanceMetrics.All.Count; i++)
            {
                if (PerformanceMetrics.All[i].Metric != (PerformanceMetric)i)
                {
                    throw new InvalidOperationException(
                        $"PerformanceMetrics.All expected {(PerformanceMetric)i} at index {i}; actual: {PerformanceMetrics.All[i].Metric}."
                    );
                }

                samples[i] = new List<double>(InitialFrameCapacity);
            }
        }

        public async Awaitable<PerformanceCaptureReport> RunAsync(CancellationToken cancellationToken)
        {
            if (State != PerformanceCaptureState.NotStarted)
                throw new InvalidOperationException($"A capture session runs once; actual state: {State}.");

            Report = PerformanceCaptureReports.Create(source, settings, scenario);
            try
            {
                StartRecorders();

                State = PerformanceCaptureState.WarmingUp;
                phaseStartRealtime = Time.realtimeSinceStartupAsDouble;
                while (PhaseElapsedSeconds < settings.WarmupSeconds)
                    await Awaitable.NextFrameAsync(cancellationToken);

                if (settings.ProfilerLog != PerformanceProfilerLog.Off)
                    StartProfilerLog();

                State = PerformanceCaptureState.Recording;
                phaseStartRealtime = Time.realtimeSinceStartupAsDouble;
                while (PhaseElapsedSeconds < settings.DurationSeconds)
                {
                    await Awaitable.NextFrameAsync(cancellationToken);
                    SampleFrame(PhaseElapsedSeconds);
                }

                StopProfilerLog();
                FillResults(Report);
                Report.Status = PerformanceCaptureStatus.Completed;
                State = PerformanceCaptureState.Completed;
            }
            catch (OperationCanceledException)
            {
                State = PerformanceCaptureState.Failed;
                throw;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Report.Status = PerformanceCaptureStatus.Failed;
                Report.Error = exception.Message;
                State = PerformanceCaptureState.Failed;
            }
            finally
            {
                StopProfilerLog();
                DisposeRecorders();
            }

            ReportPath = PerformanceCaptureReports.Write(Report, pathStem);
            if (!string.IsNullOrEmpty(ReportPath))
                Debug.Log($"[PerformanceCapture] {Report.Status} capture written to {ReportPath}");

            return Report;
        }

        private void StartRecorders()
        {
            for (int i = 0; i < PerformanceMetrics.All.Count; i++)
            {
                PerformanceMetricDefinition definition = PerformanceMetrics.All[i];
                recorders[i] = new ProfilerRecorder[definition.RecorderNames.Length];
                for (int r = 0; r < definition.RecorderNames.Length; r++)
                {
                    recorders[i][r] = ProfilerRecorder.StartNew(
                        definition.Category,
                        definition.RecorderNames[r],
                        1,
                        ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame
                    );
                }
            }
        }

        private void DisposeRecorders()
        {
            foreach (ProfilerRecorder[] metricRecorders in recorders)
            {
                if (metricRecorders == null)
                    continue;

                for (int r = 0; r < metricRecorders.Length; r++)
                    metricRecorders[r].Dispose();
            }
        }

        private void StartProfilerLog()
        {
            string directory = Path.GetDirectoryName(pathStem);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            Profiler.logFile = pathStem;
            Profiler.enableBinaryLog = true;
            Profiler.enableAllocationCallstacks = settings.ProfilerLog == PerformanceProfilerLog.Allocations;
            Profiler.enabled = true;
            Report.ProfilerLogFile = pathStem + ".raw";
        }

        private void StopProfilerLog()
        {
            if (Report == null || Report.ProfilerLogFile == null || !Profiler.enableBinaryLog)
                return;

            Profiler.enabled = false;
            Profiler.enableAllocationCallstacks = false;
            Profiler.enableBinaryLog = false;
            Profiler.logFile = string.Empty;
        }

        private void SampleFrame(float timeSeconds)
        {
            frameTimes.Add(timeSeconds);
            string stage = stageProvider != null ? stageProvider() ?? "None" : "None";
            if (frameStages.Count == 0 || !string.Equals(frameStages[^1], stage, StringComparison.Ordinal))
                stageChanges.Add(new PerformanceCaptureStageChange { TimeSeconds = timeSeconds, Stage = stage });
            frameStages.Add(stage);

            for (int i = 0; i < PerformanceMetrics.All.Count; i++)
            {
                PerformanceMetricDefinition definition = PerformanceMetrics.All[i];
                double value = definition.UsesRecorders ? ReadRecorders(i) : Time.unscaledDeltaTime * 1000d;
                if (definition.NanosecondsToMilliseconds)
                    value /= NanosecondsPerMillisecond;

                samples[i].Add(value);
            }
        }

        private double ReadRecorders(int metricIndex)
        {
            double total = 0d;
            ProfilerRecorder[] metricRecorders = recorders[metricIndex];
            for (int r = 0; r < metricRecorders.Length; r++)
            {
                if (metricRecorders[r].Valid)
                    total += metricRecorders[r].LastValue;
            }

            return total;
        }

        private void FillResults(PerformanceCaptureReport report)
        {
            int frameCount = frameTimes.Count;
            if (frameCount == 0)
                throw new InvalidOperationException("Capture expected at least one recorded frame; actual: 0.");

            bool[] available = FindAvailableMetrics();
            List<double> frameMs = samples[(int)PerformanceMetric.FrameMs];

            report.FrameCount = frameCount;
            report.Metrics = new Dictionary<PerformanceMetric, PerformanceMetricStats>();
            report.UnavailableMetrics = new List<PerformanceMetric>();
            for (int i = 0; i < samples.Length; i++)
            {
                if (available[i])
                    report.Metrics[(PerformanceMetric)i] = CalculateStats(samples[i]);
                else
                    report.UnavailableMetrics.Add((PerformanceMetric)i);
            }

            report.Budget = new PerformanceFrameBudget { HitchThresholdMs = HitchThresholdMs };
            foreach (double frame in frameMs)
            {
                if (frame > Over60FpsMs)
                    report.Budget.Over60FpsFrames++;
                if (frame > Over30FpsMs)
                    report.Budget.Over30FpsFrames++;
                if (frame > HitchThresholdMs)
                    report.Budget.HitchFrames++;
            }

            report.StageChanges = stageChanges;
            report.WorstFrames = CreateWorstFrames(frameMs, available);
            report.Timeline = CreateTimeline(available);
        }

        private bool[] FindAvailableMetrics()
        {
            var available = new bool[samples.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                PerformanceMetricDefinition definition = PerformanceMetrics.All[i];
                if (!definition.UsesRecorders)
                {
                    available[i] = true;
                    continue;
                }

                bool anyValid = false;
                foreach (ProfilerRecorder recorder in recorders[i])
                    anyValid |= recorder.Valid;

                available[i] = anyValid && (!definition.ZeroMeansUnavailable || ContainsNonZero(samples[i]));
            }

            return available;
        }

        private static bool ContainsNonZero(List<double> values)
        {
            foreach (double value in values)
            {
                if (value != 0d)
                    return true;
            }

            return false;
        }

        private static PerformanceMetricStats CalculateStats(List<double> values)
        {
            double[] sorted = values.ToArray();
            Array.Sort(sorted);

            double sum = 0d;
            foreach (double value in sorted)
                sum += value;

            return new PerformanceMetricStats
            {
                Average = Round(sum / sorted.Length),
                P50 = Round(Percentile(sorted, 0.50)),
                P95 = Round(Percentile(sorted, 0.95)),
                P99 = Round(Percentile(sorted, 0.99)),
                Max = Round(sorted[^1]),
            };
        }

        private static double Percentile(double[] sorted, double percentile)
        {
            int rank = (int)Math.Ceiling(percentile * sorted.Length) - 1;
            return sorted[Math.Clamp(rank, 0, sorted.Length - 1)];
        }

        private List<PerformanceCaptureFrame> CreateWorstFrames(List<double> frameMs, bool[] available)
        {
            var order = new int[frameMs.Count];
            for (int i = 0; i < order.Length; i++)
                order[i] = i;
            Array.Sort(order, (a, b) => frameMs[b].CompareTo(frameMs[a]));

            int count = Math.Min(WorstFrameCount, order.Length);
            var frames = new List<PerformanceCaptureFrame>(count);
            for (int n = 0; n < count; n++)
            {
                int index = order[n];
                var values = new Dictionary<PerformanceMetric, double>();
                for (int i = 0; i < samples.Length; i++)
                {
                    if (available[i])
                        values[(PerformanceMetric)i] = Round(samples[i][index]);
                }

                frames.Add(
                    new PerformanceCaptureFrame
                    {
                        Index = index,
                        TimeSeconds = (float)Round(frameTimes[index]),
                        Stage = frameStages[index],
                        Values = values,
                    }
                );
            }

            return frames;
        }

        private List<PerformanceCaptureSecond> CreateTimeline(bool[] available)
        {
            List<double> frameMs = samples[(int)PerformanceMetric.FrameMs];
            List<double> cpuMainMs = samples[(int)PerformanceMetric.CpuMainMs];
            List<double> gpuMs = samples[(int)PerformanceMetric.GpuMs];
            List<double> gcAllocBytes = samples[(int)PerformanceMetric.GcAllocBytes];
            bool hasCpu = available[(int)PerformanceMetric.CpuMainMs];
            bool hasGpu = available[(int)PerformanceMetric.GpuMs];
            bool hasGc = available[(int)PerformanceMetric.GcAllocBytes];

            var timeline = new List<PerformanceCaptureSecond>();
            int start = 0;
            while (start < frameTimes.Count)
            {
                int second = (int)frameTimes[start];
                int end = start;
                double frameSum = 0d;
                double frameMax = 0d;
                double cpuSum = 0d;
                double gpuSum = 0d;
                double gcSum = 0d;
                while (end < frameTimes.Count && (int)frameTimes[end] == second)
                {
                    frameSum += frameMs[end];
                    frameMax = Math.Max(frameMax, frameMs[end]);
                    cpuSum += cpuMainMs[end];
                    gpuSum += gpuMs[end];
                    gcSum += gcAllocBytes[end];
                    end++;
                }

                int frames = end - start;
                timeline.Add(
                    new PerformanceCaptureSecond
                    {
                        Second = second,
                        Frames = frames,
                        AverageFrameMs = Round(frameSum / frames),
                        MaxFrameMs = Round(frameMax),
                        AverageCpuMainMs = hasCpu ? Round(cpuSum / frames) : null,
                        AverageGpuMs = hasGpu ? Round(gpuSum / frames) : null,
                        GcAllocBytes = hasGc ? gcSum : null,
                    }
                );
                start = end;
            }

            return timeline;
        }

        private static double Round(double value) => Math.Round(value, 3);
    }
}
