using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace Tirt.UserReporting
{
    /// <summary>Report categories in form order. Values double as spinner indices, so keep them contiguous from zero.</summary>
    public enum UserReportCategory
    {
        Bug,
        Feedback,
        Gameplay,
        Performance,
        Multiplayer,
        UiUx,
        Audio,
        Other,
    }

    /// <summary>Display names and Discord embed colors for <see cref="UserReportCategory"/>.</summary>
    [NoAutoStaticsCleanup]
    public static class UserReportCategories
    {
        public static readonly IReadOnlyList<UserReportCategory> All = (UserReportCategory[])
            Enum.GetValues(typeof(UserReportCategory));

        public static UserReportCategory FromIndex(int index)
        {
            if (index < 0 || index >= All.Count)
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    $"Expected a report category index in [0, {All.Count - 1}]."
                );

            return All[index];
        }

        public static string GetDisplayName(UserReportCategory category) =>
            category switch
            {
                UserReportCategory.Bug => "Bug",
                UserReportCategory.Feedback => "Feedback",
                UserReportCategory.Gameplay => "Gameplay",
                UserReportCategory.Performance => "Performance",
                UserReportCategory.Multiplayer => "Multiplayer",
                UserReportCategory.UiUx => "UI / UX",
                UserReportCategory.Audio => "Audio",
                UserReportCategory.Other => "Other",
                _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
            };

        public static int GetEmbedColor(UserReportCategory category) =>
            category switch
            {
                UserReportCategory.Bug => 0xE74C3C,
                UserReportCategory.Feedback => 0x2ECC71,
                UserReportCategory.Gameplay => 0x9B59B6,
                UserReportCategory.Performance => 0xE67E22,
                UserReportCategory.Multiplayer => 0x3498DB,
                UserReportCategory.UiUx => 0x1ABC9C,
                UserReportCategory.Audio => 0xF1C40F,
                UserReportCategory.Other => 0x95A5A6,
                _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
            };
    }

    /// <summary>How often the player says the reported problem happens.</summary>
    public enum UserReportFrequency
    {
        NotApplicable = 0,
        Once = 1,
        Sometimes = 2,
        EveryTime = 3,
    }

    [NoAutoStaticsCleanup]
    public static class UserReportFrequencies
    {
        public static readonly IReadOnlyList<UserReportFrequency> All = new[]
        {
            UserReportFrequency.NotApplicable,
            UserReportFrequency.Once,
            UserReportFrequency.Sometimes,
            UserReportFrequency.EveryTime,
        };

        public static UserReportFrequency FromIndex(int index)
        {
            if (!Enum.IsDefined(typeof(UserReportFrequency), index))
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    index,
                    $"Expected a {nameof(UserReportFrequency)} value from 0 to {All.Count - 1}."
                );

            return (UserReportFrequency)index;
        }

        public static string GetDisplayName(UserReportFrequency frequency) =>
            frequency switch
            {
                UserReportFrequency.NotApplicable => "Doesn't apply",
                UserReportFrequency.Once => "Happened once",
                UserReportFrequency.Sometimes => "Happens sometimes",
                UserReportFrequency.EveryTime => "Happens every time",
                _ => throw new ArgumentOutOfRangeException(nameof(frequency), frequency, null),
            };

        public static string GetReportText(UserReportFrequency frequency) =>
            frequency switch
            {
                UserReportFrequency.NotApplicable => "Not given",
                UserReportFrequency.Once => "Once",
                UserReportFrequency.Sometimes => "Sometimes",
                UserReportFrequency.EveryTime => "Every time",
                _ => throw new ArgumentOutOfRangeException(nameof(frequency), frequency, null),
            };
    }

    /// <summary>One report as the player wrote it, stamped with a short human-readable ID.</summary>
    public sealed class UserReport
    {
        public const string DefaultIdPrefix = "RPT-";
        private const string IdAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        private const int IdLength = 6;

        public string Id { get; }
        public string Summary { get; }
        public string Description { get; }
        public UserReportCategory Category { get; }
        public UserReportFrequency Frequency { get; }

        public UserReport(
            string summary,
            string description,
            UserReportCategory category,
            UserReportFrequency frequency,
            string idPrefix = null
        )
        {
            string prefix = string.IsNullOrWhiteSpace(idPrefix) ? ReportContextRegistry.Current.IdPrefix : idPrefix;
            Id = CreateId(string.IsNullOrWhiteSpace(prefix) ? DefaultIdPrefix : prefix);
            Summary = summary ?? string.Empty;
            Description = description ?? string.Empty;
            Category = category;
            Frequency = frequency;
        }

        private static string CreateId(string prefix)
        {
            byte[] randomBytes = Guid.NewGuid().ToByteArray();
            var characters = new char[IdLength];
            for (int i = 0; i < IdLength; i++)
                characters[i] = IdAlphabet[randomBytes[i] % IdAlphabet.Length];

            return prefix + new string(characters);
        }
    }

    /// <summary>A report ready to post: the forum post JSON and its attached files, unchanged on retry.</summary>
    public sealed class ReportSubmission
    {
        public string ReportId { get; }
        public string PayloadJson { get; }
        public IReadOnlyList<ReportAttachment> Attachments { get; }

        public ReportSubmission(string reportId, string payloadJson, IReadOnlyList<ReportAttachment> attachments)
        {
            ReportId = reportId;
            PayloadJson = payloadJson;
            Attachments = attachments;
        }
    }

    /// <summary>One file attached to a report post.</summary>
    public sealed class ReportAttachment
    {
        public string FileName { get; }
        public string ContentType { get; }
        public byte[] Bytes { get; }

        public ReportAttachment(string fileName, string contentType, byte[] bytes)
        {
            FileName = fileName;
            ContentType = contentType;
            Bytes = bytes;
        }
    }

    public enum ReportPostOutcome
    {
        Accepted,
        RetryableFailure,
        Rejected,
    }

    public readonly struct ReportSendResult
    {
        public ReportPostOutcome Outcome { get; }
        public ReportSubmission Submission { get; }

        public ReportSendResult(ReportPostOutcome outcome, ReportSubmission submission)
        {
            Outcome = outcome;
            Submission = submission;
        }
    }

    public enum ReportDestination
    {
        DevelopmentForum,
        ProductionForum,
    }

    public enum ReportSubmitResult
    {
        Sent,
        SavedForRetry,
        Failed,
    }
}
