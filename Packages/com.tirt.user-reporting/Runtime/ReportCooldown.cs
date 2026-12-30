using System;
using UnityEngine;

namespace Tirt.UserReporting
{
    public readonly struct ReportCooldownState
    {
        public readonly bool HasLastSubmission;
        public readonly DateTime LastSubmissionUtc;
        public readonly int StepIndex;

        public ReportCooldownState(bool hasLastSubmission, DateTime lastSubmissionUtc, int stepIndex)
        {
            HasLastSubmission = hasLastSubmission;
            LastSubmissionUtc = lastSubmissionUtc;
            StepIndex = stepIndex;
        }
    }

    /// <summary>Owns staggered bug-report cooldown state and timing math.</summary>
    public static class ReportCooldown
    {
        private const string LastReportTimeSuffix = "LastSubmissionTime";
        private const string CooldownStepSuffix = "CooldownStep";
        public const string DefaultKeyPrefix = "UserReport_";

        public static bool ValidateSteps(int[] stepsSeconds, string sourceName)
        {
            if (stepsSeconds == null || stepsSeconds.Length == 0)
            {
                Debug.LogError(
                    $"[ReportCooldown] {sourceName} expected non-empty CooldownStepsSeconds; actual: {(stepsSeconds == null ? "null" : "empty")}."
                );
                return false;
            }

            for (int i = 0; i < stepsSeconds.Length; i++)
            {
                if (stepsSeconds[i] <= 0)
                {
                    Debug.LogError(
                        $"[ReportCooldown] {sourceName} expected positive CooldownStepsSeconds[{i}] (> 0); actual: {stepsSeconds[i]}."
                    );
                    return false;
                }
            }

            return true;
        }

        public static TimeSpan EvaluateRemaining(ReportCooldownState state, DateTime utcNow, int[] stepsSeconds)
        {
            if (!state.HasLastSubmission || stepsSeconds == null || stepsSeconds.Length == 0)
                return TimeSpan.Zero;

            TimeSpan elapsed = utcNow - state.LastSubmissionUtc;
            if (elapsed < TimeSpan.Zero)
                return TimeSpan.Zero;

            int stepIndex = Math.Clamp(state.StepIndex, 0, stepsSeconds.Length - 1);
            double cooldownSeconds = stepsSeconds[stepIndex];
            if (cooldownSeconds <= 0.0 || elapsed.TotalSeconds >= cooldownSeconds)
                return TimeSpan.Zero;

            return TimeSpan.FromSeconds(cooldownSeconds - elapsed.TotalSeconds);
        }

        public static ReportCooldownState AdvanceState(
            ReportCooldownState previous,
            DateTime utcNow,
            int[] stepsSeconds,
            float resetMinutes
        )
        {
            if (stepsSeconds == null || stepsSeconds.Length == 0)
                return new ReportCooldownState(true, utcNow, 0);

            int nextStep = 0;
            if (previous.HasLastSubmission)
            {
                TimeSpan elapsed = utcNow - previous.LastSubmissionUtc;
                double resetSeconds = resetMinutes > 0f ? resetMinutes * 60.0 : 0.0;
                bool resetElapsed = resetSeconds > 0.0 && elapsed.TotalSeconds >= resetSeconds;
                if (elapsed >= TimeSpan.Zero && !resetElapsed)
                    nextStep = Math.Min(Math.Max(0, previous.StepIndex) + 1, stepsSeconds.Length - 1);
            }

            return new ReportCooldownState(true, utcNow, nextStep);
        }

        public static string FormatRemainingMessage(float remainingSeconds)
        {
            int totalSeconds = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds));
            if (totalSeconds < 60)
                return $"Please wait {totalSeconds} more second{(totalSeconds == 1 ? "" : "s")} before submitting another report.";

            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            if (seconds == 0)
                return $"Please wait {minutes} more minute{(minutes == 1 ? "" : "s")} before submitting another report.";

            return $"Please wait {minutes} minute{(minutes == 1 ? "" : "s")} and {seconds} second{(seconds == 1 ? "" : "s")} before submitting another report.";
        }

        public static ReportCooldownState LoadState(string keyPrefix = DefaultKeyPrefix)
        {
            string timeKey = keyPrefix + LastReportTimeSuffix;
            if (!PlayerPrefs.HasKey(timeKey))
                return default;

            string timeStr = PlayerPrefs.GetString(timeKey);
            if (!long.TryParse(timeStr, out long binaryTime))
                return default;

            DateTime lastUtc = DateTime.FromBinary(binaryTime);
            int stepIndex = Mathf.Max(0, PlayerPrefs.GetInt(keyPrefix + CooldownStepSuffix, 0));
            return new ReportCooldownState(true, lastUtc, stepIndex);
        }

        public static void SaveState(ReportCooldownState state, string keyPrefix = DefaultKeyPrefix)
        {
            PlayerPrefs.SetString(keyPrefix + LastReportTimeSuffix, state.LastSubmissionUtc.ToBinary().ToString());
            PlayerPrefs.SetInt(keyPrefix + CooldownStepSuffix, Mathf.Max(0, state.StepIndex));
            PlayerPrefs.Save();
        }

        public static void Reset(string keyPrefix = DefaultKeyPrefix)
        {
            PlayerPrefs.DeleteKey(keyPrefix + LastReportTimeSuffix);
            PlayerPrefs.DeleteKey(keyPrefix + CooldownStepSuffix);
            PlayerPrefs.Save();
        }
    }
}
