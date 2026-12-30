using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tirt.RenderScaling
{
    /// <summary>Reusable display/graphics settings helpers for options menus and runtime appliers.</summary>
    public static class VideoDisplayUtility
    {
        private static readonly int[] StandardMaxFpsOptions = { -1, 30, 60, 75, 100, 120, 144, 240, 360 };

        public static IReadOnlyList<int> MaxFpsOptions => StandardMaxFpsOptions;

        public static IReadOnlyList<int> GetMaxFpsOptions(int persistedMaxFps)
        {
            var options = new List<int>(StandardMaxFpsOptions);
            if (persistedMaxFps <= 0 || IsStandardMaxFpsOption(persistedMaxFps))
                return options;

            options.Add(persistedMaxFps);
            options.Sort();
            options.Remove(-1);
            options.Insert(0, -1);
            return options;
        }

        public static string GetMaxFpsDisplayName(int maxFps) =>
            maxFps == -1 ? "Unlimited"
            : IsStandardMaxFpsOption(maxFps) ? maxFps.ToString()
            : $"Custom ({maxFps})";

        public static int FindCurrentResolutionIndex()
        {
            Resolution[] resolutions = Screen.resolutions;
            Resolution current = Screen.currentResolution;

            for (int i = 0; i < resolutions.Length; i++)
            {
                int hzCmp = resolutions[i].refreshRateRatio.value.CompareTo(current.refreshRateRatio.value);
                if (resolutions[i].width == current.width && resolutions[i].height == current.height && hzCmp == 0)
                    return i;
            }

            return 0;
        }

        public static void ApplyResolution(int resolutionIndex, FullScreenMode mode)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer)
                return;

            Resolution[] resolutions = Screen.resolutions;
            if (resolutions.Length == 0)
                return;

            Resolution target = resolutions[Mathf.Abs(resolutionIndex) % resolutions.Length];
            if (
                Screen.width == target.width
                && Screen.height == target.height
                && Screen.fullScreenMode == mode
                && (
                    mode != FullScreenMode.ExclusiveFullScreen
                    || Screen.currentResolution.refreshRateRatio.value.CompareTo(target.refreshRateRatio.value) == 0
                )
            )
                return;

            Screen.SetResolution(target.width, target.height, mode, target.refreshRateRatio);
        }

        public static void ApplyFrameTiming(int vSyncCount, int maxFps)
        {
            bool isMobile = Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer;
            QualitySettings.vSyncCount = isMobile ? 0 : Mathf.Clamp(vSyncCount, 0, 4);
            Application.targetFrameRate = maxFps;
        }

        public static RenderUpscaler GetRecommendedDefaultUpscaler()
        {
            bool isApple =
                Application.platform
                is RuntimePlatform.OSXPlayer
                    or RuntimePlatform.OSXEditor
                    or RuntimePlatform.IPhonePlayer;

            if (isApple && RenderScaling.IsSupported(RenderUpscaler.MetalFxSpatial))
                return RenderUpscaler.MetalFxSpatial;

            return RenderUpscaler.Off;
        }

        private static bool IsStandardMaxFpsOption(int maxFps)
        {
            for (int i = 0; i < StandardMaxFpsOptions.Length; i++)
            {
                if (StandardMaxFpsOptions[i] == maxFps)
                    return true;
            }

            return false;
        }
    }
}
