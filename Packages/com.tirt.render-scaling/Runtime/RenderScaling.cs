using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_AMD
using UnityEngine.AMD;
#endif
#if ENABLE_NVIDIA
using UnityEngine.NVIDIA;
#endif

namespace Tirt.RenderScaling
{
    /// <summary>
    /// Upscalers that enlarge a frame rendered below display resolution. <see cref="Off"/> renders natively.
    /// </summary>
    public enum RenderUpscaler
    {
        Off = 0,
        Bilinear = 1,
        MetalFxSpatial = 2,
        Fsr3 = 3,
        Fsr4 = 4,
        Dlss = 5,
    }

    /// <summary>Player-facing upscaling quality presets mapped to vendor modes or spatial render-scale ratios.</summary>
    public enum RenderScalingPreset
    {
        Quality = 0,
        Balanced = 1,
        Performance = 2,
    }

    /// <summary>
    /// Applies upscaling presets and the active upscaler to Unity 6.7+ URP. Caches device support probes once per
    /// process to avoid re-initializing NVIDIA NGX and invalidating live DLSS feature slots.
    /// </summary>
    public static class RenderScaling
    {
        public const int NativeRenderScalePercent = 100;

        private const int DlssQualityPercent = 67;
        private const int DlssBalancedPercent = 58;
        private const int DlssPerformancePercent = 50;

        private const int FsrQualityPercent = 67;
        private const int FsrBalancedPercent = 59;
        private const int FsrPerformancePercent = 50;

        private const int SpatialQualityPercent = 85;
        private const int SpatialBalancedPercent = 67;
        private const int SpatialPerformancePercent = 50;

        private static readonly RenderUpscaler[] DisplayOrder =
        {
            RenderUpscaler.MetalFxSpatial,
            RenderUpscaler.Dlss,
            RenderUpscaler.Fsr4,
            RenderUpscaler.Fsr3,
            RenderUpscaler.Bilinear,
        };

        [NoAutoStaticsCleanup]
        private static RenderUpscaler[] supportedUpscalers;

        /// <summary>Snapshot of authored scaling settings on a URP asset so Play Mode can restore shared assets.</summary>
        public readonly struct AuthoredPipelineState
        {
            public readonly UniversalRenderPipelineAsset Asset;
            public readonly float RenderScale;
#if ENABLE_NVIDIA
            public readonly DLSSOptions DlssOptions;
            public readonly UpscalerResolutionMode DlssResolutionMode;
            public readonly DLSSQuality DlssQualityMode;
#endif
#if ENABLE_AMD
            public readonly FSR3Options Fsr3Options;
            public readonly UpscalerResolutionMode Fsr3ResolutionMode;
            public readonly FSR3Quality Fsr3QualityMode;
            public readonly FSR4Options Fsr4Options;
            public readonly UpscalerResolutionMode Fsr4ResolutionMode;
            public readonly FSR4Quality Fsr4QualityMode;
#endif

            internal AuthoredPipelineState(UniversalRenderPipelineAsset asset)
            {
                Asset = asset;
                RenderScale = asset.renderScale;

#if ENABLE_NVIDIA
                DlssOptions = asset.GetUpscalerOptions(GetUpscalerId(RenderUpscaler.Dlss)) as DLSSOptions;
                bool hasDlss = DlssOptions != null;
                DlssResolutionMode = hasDlss ? DlssOptions.resolutionMode : UpscalerResolutionMode.QualityMode;
                DlssQualityMode = hasDlss ? DlssOptions.dlssQualityMode : DLSSQuality.MaximumQuality;
#endif
#if ENABLE_AMD
                Fsr3Options = asset.GetUpscalerOptions(GetUpscalerId(RenderUpscaler.Fsr3)) as FSR3Options;
                bool hasFsr3 = Fsr3Options != null;
                Fsr3ResolutionMode = hasFsr3 ? Fsr3Options.resolutionMode : UpscalerResolutionMode.QualityMode;
                Fsr3QualityMode = hasFsr3 ? Fsr3Options.fsr3QualityMode : FSR3Quality.Quality;

                Fsr4Options = asset.GetUpscalerOptions(GetUpscalerId(RenderUpscaler.Fsr4)) as FSR4Options;
                bool hasFsr4 = Fsr4Options != null;
                Fsr4ResolutionMode = hasFsr4 ? Fsr4Options.resolutionMode : UpscalerResolutionMode.QualityMode;
                Fsr4QualityMode = hasFsr4 ? Fsr4Options.fsr4QualityMode : FSR4Quality.Quality;
#endif
            }
        }

        public static RenderScalingPreset GetRecommendedPreset(bool isApple) =>
            isApple ? RenderScalingPreset.Balanced : RenderScalingPreset.Quality;

        public static string GetUpscalerId(RenderUpscaler upscaler) =>
            upscaler switch
            {
                RenderUpscaler.Bilinear => "unity.bilinear",
                RenderUpscaler.MetalFxSpatial => "apple.metalfx-spatial",
                RenderUpscaler.Fsr3 => "amd.fsr3",
                RenderUpscaler.Fsr4 => "amd.fsr4",
                RenderUpscaler.Dlss => "nvidia.dlss4",
                _ => throw new ArgumentOutOfRangeException(
                    nameof(upscaler),
                    upscaler,
                    "Expected an upscaler; Off renders at display resolution without one."
                ),
            };

        public static int GetNominalRenderScalePercent(RenderScalingPreset preset, RenderUpscaler upscaler)
        {
            if (upscaler == RenderUpscaler.Off)
                return NativeRenderScalePercent;

            return upscaler switch
            {
                RenderUpscaler.Dlss => preset switch
                {
                    RenderScalingPreset.Quality => DlssQualityPercent,
                    RenderScalingPreset.Balanced => DlssBalancedPercent,
                    RenderScalingPreset.Performance => DlssPerformancePercent,
                    _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Expected a defined preset."),
                },
                RenderUpscaler.Fsr3 or RenderUpscaler.Fsr4 => preset switch
                {
                    RenderScalingPreset.Quality => FsrQualityPercent,
                    RenderScalingPreset.Balanced => FsrBalancedPercent,
                    RenderScalingPreset.Performance => FsrPerformancePercent,
                    _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Expected a defined preset."),
                },
                RenderUpscaler.MetalFxSpatial or RenderUpscaler.Bilinear => preset switch
                {
                    RenderScalingPreset.Quality => SpatialQualityPercent,
                    RenderScalingPreset.Balanced => SpatialBalancedPercent,
                    RenderScalingPreset.Performance => SpatialPerformancePercent,
                    _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Expected a defined preset."),
                },
                _ => throw new ArgumentOutOfRangeException(nameof(upscaler), upscaler, "Expected a defined upscaler."),
            };
        }

        public static bool IsSupported(RenderUpscaler upscaler)
        {
            if (upscaler == RenderUpscaler.Off)
                return true;

            RenderUpscaler[] supported = GetOrProbeSupportedUpscalers();
            for (int i = 0; i < supported.Length; i++)
            {
                if (supported[i] == upscaler)
                    return true;
            }

            return false;
        }

        public static IReadOnlyList<RenderUpscaler> GetSupportedUpscalers() => GetOrProbeSupportedUpscalers();

        public static AuthoredPipelineState CaptureAuthoredState(UniversalRenderPipelineAsset asset)
        {
            if (asset == null)
                throw new ArgumentNullException(nameof(asset));

            return new AuthoredPipelineState(asset);
        }

        public static void RestoreAuthoredState(AuthoredPipelineState state)
        {
            if (state.Asset == null)
                return;

            state.Asset.renderScale = state.RenderScale;

#if ENABLE_NVIDIA
            if (state.DlssOptions != null)
            {
                state.DlssOptions.resolutionMode = state.DlssResolutionMode;
                state.DlssOptions.dlssQualityMode = state.DlssQualityMode;
            }
#endif
#if ENABLE_AMD
            if (state.Fsr3Options != null)
            {
                state.Fsr3Options.resolutionMode = state.Fsr3ResolutionMode;
                state.Fsr3Options.fsr3QualityMode = state.Fsr3QualityMode;
            }

            if (state.Fsr4Options != null)
            {
                state.Fsr4Options.resolutionMode = state.Fsr4ResolutionMode;
                state.Fsr4Options.fsr4QualityMode = state.Fsr4QualityMode;
            }
#endif
        }

        public static void Apply(RenderScalingPreset preset, RenderUpscaler upscaler)
        {
            if (!Enum.IsDefined(typeof(RenderScalingPreset), preset))
                throw new ArgumentOutOfRangeException(nameof(preset), preset, "Expected a defined scaling preset.");

            if (!Enum.IsDefined(typeof(RenderUpscaler), upscaler))
                throw new ArgumentOutOfRangeException(nameof(upscaler), upscaler, "Expected a defined upscaler.");

            UniversalRenderPipelineAsset asset = GetActiveAsset();
            UniversalRenderPipeline pipeline = GetActivePipeline();

            bool isOff = upscaler == RenderUpscaler.Off;
            string upscalerId = GetUpscalerId(isOff ? RenderUpscaler.Bilinear : upscaler);

            ApplyTemporalOptions(asset, preset, upscaler, upscalerId);
            asset.renderScale = GetNominalRenderScalePercent(preset, upscaler) / 100f;

            if (!pipeline.SetUpscaler(upscalerId))
            {
                throw new InvalidOperationException(
                    $"Upscaler '{upscalerId}' expected one of [{string.Join(", ", pipeline.availableUpscalerIds)}]."
                );
            }
        }

        public static UniversalRenderPipelineAsset GetActiveAsset()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset && asset != null)
                return asset;

            throw new InvalidOperationException(
                $"Render scaling expected a URP pipeline asset; actual: {GraphicsSettings.currentRenderPipeline}."
            );
        }

        public static float CurrentRenderScale => GetActiveAsset().renderScale;

        public static string CurrentUpscalerName =>
            RenderPipelineManager.currentPipeline is UniversalRenderPipeline pipeline
                ? pipeline.activeUpscalerName
                : string.Empty;

        private static RenderUpscaler[] GetOrProbeSupportedUpscalers()
        {
            if (supportedUpscalers != null)
                return supportedUpscalers;

            var supported = new List<RenderUpscaler>(DisplayOrder.Length);
            for (int i = 0; i < DisplayOrder.Length; i++)
            {
                if (ProbeSupport(DisplayOrder[i]))
                    supported.Add(DisplayOrder[i]);
            }

            supportedUpscalers = supported.ToArray();
            return supportedUpscalers;
        }

        private static bool ProbeSupport(RenderUpscaler upscaler)
        {
            if (!UpscalerRegistry.s_RegisteredUpscalers.TryGetValue(GetUpscalerId(upscaler), out var registered))
                return false;

            var instance = (IUpscaler)Activator.CreateInstance(registered.UpscalerType);
            return instance.isSupportedOnDevice;
        }

        private static void ApplyTemporalOptions(
            UniversalRenderPipelineAsset asset,
            RenderScalingPreset preset,
            RenderUpscaler upscaler,
            string upscalerId
        )
        {
#if ENABLE_NVIDIA
            if (upscaler == RenderUpscaler.Dlss)
            {
                UpscalerOptions options = asset.GetUpscalerOptions(upscalerId);
                if (options is not DLSSOptions dlss || dlss == null)
                {
                    throw new InvalidOperationException(
                        $"{asset.name} requires a {nameof(DLSSOptions)} sub-asset for '{upscalerId}'; actual: {options}."
                    );
                }

                dlss.resolutionMode = UpscalerResolutionMode.QualityMode;
                dlss.dlssQualityMode = preset switch
                {
                    RenderScalingPreset.Quality => DLSSQuality.MaximumQuality,
                    RenderScalingPreset.Balanced => DLSSQuality.Balanced,
                    RenderScalingPreset.Performance => DLSSQuality.MaximumPerformance,
                    _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Expected a defined preset."),
                };
            }
#endif
#if ENABLE_AMD
            if (upscaler == RenderUpscaler.Fsr3)
            {
                UpscalerOptions options = asset.GetUpscalerOptions(upscalerId);
                if (options is not FSR3Options fsr3 || fsr3 == null)
                {
                    throw new InvalidOperationException(
                        $"{asset.name} requires an {nameof(FSR3Options)} sub-asset for '{upscalerId}'; actual: {options}."
                    );
                }

                fsr3.resolutionMode = UpscalerResolutionMode.QualityMode;
                fsr3.fsr3QualityMode = preset switch
                {
                    RenderScalingPreset.Quality => FSR3Quality.Quality,
                    RenderScalingPreset.Balanced => FSR3Quality.Balanced,
                    RenderScalingPreset.Performance => FSR3Quality.Performance,
                    _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Expected a defined preset."),
                };
            }
            else if (upscaler == RenderUpscaler.Fsr4)
            {
                UpscalerOptions options = asset.GetUpscalerOptions(upscalerId);
                if (options is not FSR4Options fsr4 || fsr4 == null)
                {
                    throw new InvalidOperationException(
                        $"{asset.name} requires an {nameof(FSR4Options)} sub-asset for '{upscalerId}'; actual: {options}."
                    );
                }

                fsr4.resolutionMode = UpscalerResolutionMode.QualityMode;
                fsr4.fsr4QualityMode = preset switch
                {
                    RenderScalingPreset.Quality => FSR4Quality.Quality,
                    RenderScalingPreset.Balanced => FSR4Quality.Balanced,
                    RenderScalingPreset.Performance => FSR4Quality.Performance,
                    _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Expected a defined preset."),
                };
            }
#endif
        }

        private static UniversalRenderPipeline GetActivePipeline()
        {
            if (RenderPipelineManager.currentPipeline is UniversalRenderPipeline pipeline)
                return pipeline;

            throw new InvalidOperationException(
                $"Render scaling expected an active URP pipeline; actual: {RenderPipelineManager.currentPipeline}."
            );
        }
    }
}
