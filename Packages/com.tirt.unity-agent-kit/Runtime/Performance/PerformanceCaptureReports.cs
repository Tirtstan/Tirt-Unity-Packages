using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.AgentKit.Performance
{
    /// <summary>Populates device/display metadata on capture reports and writes them safely to disk.</summary>
    [NoAutoStaticsCleanup]
    public static class PerformanceCaptureReports
    {
        private const int MaxLabelLength = 48;

        private static readonly JsonSerializerSettings SerializerSettings = new()
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            Converters = { new StringEnumConverter() },
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
        };

        /// <summary>Optional delegate supplying the active render scale (e.g. from <c>Tirt.RenderScaling</c>).</summary>
        public static Func<float> RenderScaleProvider { get; set; }

        /// <summary>Optional delegate supplying the active upscaler name.</summary>
        public static Func<string> UpscalerNameProvider { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RenderScaleProvider = null;
            UpscalerNameProvider = null;
        }

        public static PerformanceCaptureReport Create(
            PerformanceCaptureSource source,
            PerformanceCaptureSettings settings,
            PerformanceCaptureScenario scenario
        )
        {
            return new PerformanceCaptureReport
            {
                Label = settings.Label,
                CapturedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                Source = source,
                Build = new PerformanceCaptureBuildInfo
                {
                    Version = Application.version,
                    UnityVersion = Application.unityVersion,
                    DevelopmentBuild = Debug.isDebugBuild,
                    Platform = Application.platform.ToString(),
                    GraphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                },
                Device = new PerformanceCaptureDeviceInfo
                {
                    Model = SystemInfo.deviceModel,
                    OperatingSystem = SystemInfo.operatingSystem,
                    Cpu = SystemInfo.processorType,
                    CpuCores = SystemInfo.processorCount,
                    MemoryMb = SystemInfo.systemMemorySize,
                    Gpu = SystemInfo.graphicsDeviceName,
                    GpuMemoryMb = SystemInfo.graphicsMemorySize,
                },
                Display = CreateDisplayInfo(),
                Scenario = scenario,
                WarmupSeconds = settings.WarmupSeconds,
                DurationSeconds = settings.DurationSeconds,
            };
        }

        public static PerformanceCaptureReport CreateFailure(
            PerformanceCaptureSource source,
            PerformanceCaptureSettings settings,
            PerformanceCaptureScenario scenario,
            string error
        )
        {
            PerformanceCaptureReport report = Create(source, settings, scenario);
            report.Status = PerformanceCaptureStatus.Failed;
            report.Error = error;
            return report;
        }

        public static string Serialize(object value) => JsonConvert.SerializeObject(value, SerializerSettings);

        public static string CreatePathStem(PerformanceCaptureSource source, PerformanceCaptureSettings settings)
        {
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string label = SanitizeLabel(settings.Label);
            string name = string.IsNullOrEmpty(label)
                ? $"perf-{source.ToString().ToLowerInvariant()}-{stamp}"
                : $"perf-{source.ToString().ToLowerInvariant()}-{stamp}-{label}";
            return Path.Combine(settings.OutputDirectory, name);
        }

        /// <summary>Writes the JSON report safely, creating directories first and logging actionable I/O errors.</summary>
        public static string Write(PerformanceCaptureReport report, string pathStem)
        {
            try
            {
                string directory = Path.GetDirectoryName(pathStem);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                string reportPath = pathStem + ".json";
                File.WriteAllText(reportPath, Serialize(report));
                return reportPath;
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"[PerformanceCapture] Failed to write performance report to '{pathStem}.json': {exception.Message}"
                );
                return null;
            }
        }

        private static PerformanceCaptureDisplayInfo CreateDisplayInfo()
        {
            int qualityIndex = QualitySettings.GetQualityLevel();
            string[] qualityNames = QualitySettings.names;
            string qualityName =
                qualityIndex >= 0 && qualityIndex < qualityNames.Length
                    ? qualityNames[qualityIndex]
                    : qualityIndex.ToString(CultureInfo.InvariantCulture);

            float renderScale = 1f;
            if (RenderScaleProvider != null)
            {
                try
                {
                    renderScale = RenderScaleProvider();
                }
                catch (Exception)
                {
                    renderScale = 1f;
                }
            }

            string upscaler = string.Empty;
            if (UpscalerNameProvider != null)
            {
                try
                {
                    upscaler = UpscalerNameProvider() ?? string.Empty;
                }
                catch (Exception)
                {
                    upscaler = string.Empty;
                }
            }

            return new PerformanceCaptureDisplayInfo
            {
                Width = Screen.width,
                Height = Screen.height,
                RefreshRateHz = Math.Round(Screen.currentResolution.refreshRateRatio.value, 2),
                FullScreenMode = Screen.fullScreenMode.ToString(),
                QualityLevel = qualityName,
                VSyncCount = QualitySettings.vSyncCount,
                TargetFrameRate = Application.targetFrameRate,
                Uncapped = QualitySettings.vSyncCount == 0 && Application.targetFrameRate <= 0,
                RenderScale = renderScale,
                Upscaler = upscaler,
            };
        }

        private static string SanitizeLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return string.Empty;

            var chars = new char[Math.Min(label.Length, MaxLabelLength)];
            int count = 0;
            for (int i = 0; i < label.Length && count < chars.Length; i++)
            {
                char c = label[i];
                chars[count++] = char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_';
            }

            return new string(chars, 0, count).Trim('_');
        }
    }
}
