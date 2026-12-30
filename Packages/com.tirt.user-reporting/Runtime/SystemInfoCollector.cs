using System.Collections.Generic;
using UnityEngine;

namespace Tirt.UserReporting
{
    /// <summary>Collects hardware specs, OS information, display settings, and graphics capabilities.</summary>
    public static class SystemInfoCollector
    {
        public static string GetReportSpecs()
        {
            int gpuRamGb = Mathf.RoundToInt(SystemInfo.graphicsMemorySize / 1024f);
            int ramGb = Mathf.RoundToInt(SystemInfo.systemMemorySize / 1024f);
            int refreshRate = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            int vsync = QualitySettings.vSyncCount;
            string vsyncText = vsync > 0 ? (vsync == 1 ? "On" : $"On ({vsync})") : "Off";
            int qualityLevel = QualitySettings.GetQualityLevel();
            string[] qualityNames = QualitySettings.names;
            string quality =
                qualityLevel >= 0 && qualityLevel < qualityNames.Length
                    ? qualityNames[qualityLevel]
                    : $"Level {qualityLevel}";
            string targetFps = Application.targetFrameRate > 0 ? $"{Application.targetFrameRate} FPS" : "Unlimited";

            return $"**OS** {SystemInfo.operatingSystem}\n"
                + $"**CPU** {SystemInfo.processorType} ({SystemInfo.processorCount} threads)\n"
                + $"**GPU** {SystemInfo.graphicsDeviceName} ({gpuRamGb} GB) · {SystemInfo.graphicsDeviceType}\n"
                + $"**RAM** {ramGb} GB\n"
                + $"**Display** {Screen.width}x{Screen.height}@{refreshRate}Hz {FormatWindowMode(Screen.fullScreenMode)} · "
                + $"VSync {vsyncText} · Cap {targetFps} · Quality {quality}";
        }

        public static Dictionary<string, string> GetDetailedMetadata()
        {
            string[] qualityNames = QualitySettings.names;
            int qualityLevel = QualitySettings.GetQualityLevel();
            string qualityName =
                qualityLevel >= 0 && qualityLevel < qualityNames.Length ? qualityNames[qualityLevel] : "Unknown";

            return new Dictionary<string, string>
            {
                { "OperatingSystem", SystemInfo.operatingSystem },
                { "DeviceModel", SystemInfo.deviceModel },
                { "DeviceType", SystemInfo.deviceType.ToString() },
                { "ProcessorType", SystemInfo.processorType },
                { "ProcessorCount", SystemInfo.processorCount.ToString() },
                { "SystemMemorySizeMB", SystemInfo.systemMemorySize.ToString() },
                { "GraphicsDeviceName", SystemInfo.graphicsDeviceName },
                { "GraphicsMemorySizeMB", SystemInfo.graphicsMemorySize.ToString() },
                { "GraphicsDeviceType", SystemInfo.graphicsDeviceType.ToString() },
                { "GraphicsDeviceVersion", SystemInfo.graphicsDeviceVersion },
                { "GraphicsShaderLevel", SystemInfo.graphicsShaderLevel.ToString() },
                { "MaxTextureSize", SystemInfo.maxTextureSize.ToString() },
                { "SupportsShadows", SystemInfo.supportsShadows.ToString() },
                { "SupportsComputeShaders", SystemInfo.supportsComputeShaders.ToString() },
                { "ResolutionWidth", Screen.width.ToString() },
                { "ResolutionHeight", Screen.height.ToString() },
                {
                    "ScreenRefreshRateHz",
                    Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value).ToString()
                },
                {
                    "CurrentResolution",
                    $"{Screen.currentResolution.width}x{Screen.currentResolution.height}@{Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value)}Hz"
                },
                { "IsFullScreen", Screen.fullScreen.ToString() },
                { "FullScreenMode", Screen.fullScreenMode.ToString() },
                { "DisplayCount", Display.displays.Length.ToString() },
                { "VSyncCount", QualitySettings.vSyncCount.ToString() },
                {
                    "VSyncStatus",
                    QualitySettings.vSyncCount > 0 ? $"Enabled ({QualitySettings.vSyncCount})" : "Disabled"
                },
                { "QualityLevel", qualityName },
                { "TargetFrameRate", Application.targetFrameRate.ToString() },
                { "BatteryStatus", SystemInfo.batteryStatus.ToString() },
                {
                    "BatteryLevel",
                    SystemInfo.batteryLevel >= 0f ? $"{Mathf.RoundToInt(SystemInfo.batteryLevel * 100f)}%" : "N/A"
                },
                { "AudioSpeakerMode", AudioSettings.speakerMode.ToString() },
                { "AudioOutputSampleRate", AudioSettings.outputSampleRate.ToString() },
                { "AudioDSPBufferSize", GetAudioDspBufferInfo() },
            };
        }

        private static string FormatWindowMode(FullScreenMode mode) =>
            mode switch
            {
                FullScreenMode.ExclusiveFullScreen => "Exclusive Fullscreen",
                FullScreenMode.FullScreenWindow => "Borderless",
                FullScreenMode.MaximizedWindow => "Maximized Window",
                FullScreenMode.Windowed => "Windowed",
                _ => mode.ToString(),
            };

        private static string GetAudioDspBufferInfo()
        {
            AudioSettings.GetDSPBufferSize(out int bufferLength, out int numBuffers);
            return $"{bufferLength} (buffers: {numBuffers})";
        }
    }
}
