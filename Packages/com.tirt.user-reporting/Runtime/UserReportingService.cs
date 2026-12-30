using System;
using UnityEngine;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Standalone Unity 6.7 <see cref="Awaitable"/> facade for games using <see cref="ReportConfigSO"/>.
    /// </summary>
    public static class UserReportingService
    {
        public static bool IsDebugMode(ReportConfigSO config) => config != null && config.DebugMode;

        public static bool IsAvailable(ReportConfigSO config) =>
            config != null && (config.DebugMode || ResolveForumTarget(config).HasUrl);

        public static ReportForumTarget ResolveForumTarget(ReportConfigSO config)
        {
#if UNITY_EDITOR
            return ReportDevForumSettings.instance.Target;
#else
            return config != null ? config.ForumTarget : new ReportForumTarget();
#endif
        }

        public static ReportDestination CurrentDestination =>
#if UNITY_EDITOR
            ReportDestination.DevelopmentForum;
#else
            ReportDestination.ProductionForum;
#endif

        public static Awaitable<byte[]> TakeScreenshotJpgAsync(ReportConfigSO config = null)
        {
            int maxW = config != null ? config.ScreenshotMaxWidth : 1920;
            int maxH = config != null ? config.ScreenshotMaxHeight : 1080;
            int quality = config != null ? config.ScreenshotJpegQuality : 85;
            return ScreenshotCollector.CaptureScreenshotJpgAsync(maxW, maxH, quality);
        }

        public static async Awaitable<ReportSubmitResult> SendReportAsync(
            ReportConfigSO config,
            UserReport report,
            byte[] screenshotJpg,
            Action<float> onProgress = null,
            string buildTag = null,
            PreviousSessionExit previousSession = null
        )
        {
            if (!IsAvailable(config))
            {
                Debug.LogError(
                    $"[UserReportingService] Cannot send report: expected an assigned {nameof(ReportConfigSO)} and forum URL."
                );
                return ReportSubmitResult.Failed;
            }

            ReportForumTarget target = ResolveForumTarget(config);
            ReportSendResult result = await ReportForumSender.SendReportAsync(
                target,
                report,
                ReportEvidence.CollectLive(screenshotJpg, buildTag, previousSession),
                config.DebugMode,
                onProgress
            );

            switch (result.Outcome)
            {
                case ReportPostOutcome.Accepted:
                    if (!config.DebugMode && target.HasUrl)
                        _ = ReportOutbox.RetryAsync(target, CurrentDestination);
                    return ReportSubmitResult.Sent;
                case ReportPostOutcome.RetryableFailure:
                    return ReportOutbox.TryEnqueue(result.Submission, CurrentDestination)
                        ? ReportSubmitResult.SavedForRetry
                        : ReportSubmitResult.Failed;
                case ReportPostOutcome.Rejected:
                    return ReportSubmitResult.Failed;
                default:
                    throw new ArgumentOutOfRangeException(nameof(result.Outcome), result.Outcome, null);
            }
        }

        public static bool IsOnCooldown(ReportConfigSO config, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            if (config == null || !ReportCooldown.ValidateSteps(config.CooldownStepsSeconds, config.name))
                return false;

            TimeSpan remaining = ReportCooldown.EvaluateRemaining(
                ReportCooldown.LoadState(),
                DateTime.UtcNow,
                config.CooldownStepsSeconds
            );
            if (remaining <= TimeSpan.Zero)
                return false;

            remainingSeconds = (float)remaining.TotalSeconds;
            return true;
        }

        public static void RecordSubmission(ReportConfigSO config)
        {
            if (config == null || config.DebugMode)
                return;

            if (!ReportCooldown.ValidateSteps(config.CooldownStepsSeconds, config.name))
                return;

            ReportCooldownState next = ReportCooldown.AdvanceState(
                ReportCooldown.LoadState(),
                DateTime.UtcNow,
                config.CooldownStepsSeconds,
                config.CooldownResetMinutes
            );
            ReportCooldown.SaveState(next);
        }
    }
}
