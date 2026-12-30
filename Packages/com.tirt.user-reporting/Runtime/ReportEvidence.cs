using System.Collections.Generic;

namespace Tirt.UserReporting
{
    /// <summary>
    /// All diagnostic evidence carried by a report alongside the player's own text.
    /// </summary>
    public sealed class ReportEvidence
    {
        /// <summary>Optional build-flavor tag name (for example "Demo" or "Playtest"; null/empty for standard builds).</summary>
        public string BuildTag { get; }
        public byte[] ScreenshotJpg { get; }
        public List<ConsoleErrorGroup> ErrorGroups { get; }
        public string ConsoleLogsMarkdown { get; }
        public IReadOnlyList<ReportAttachment> ExtraAttachments { get; }
        public string ExtraSummaryLine { get; }
        public string ExtraDetailedReportFooter { get; }
        public PreviousSessionExit PreviousSession { get; }

        public bool HasScreenshot => ScreenshotJpg != null && ScreenshotJpg.Length > 0;

        public ReportEvidence(
            string buildTag,
            byte[] screenshotJpg,
            List<ConsoleErrorGroup> errorGroups,
            string consoleLogsMarkdown,
            PreviousSessionExit previousSession = null,
            IReadOnlyList<ReportAttachment> extraAttachments = null,
            string extraSummaryLine = null,
            string extraDetailedReportFooter = null
        )
        {
            BuildTag = buildTag;
            ScreenshotJpg = screenshotJpg;
            ErrorGroups = errorGroups ?? new List<ConsoleErrorGroup>();
            ConsoleLogsMarkdown = consoleLogsMarkdown ?? string.Empty;
            PreviousSession = previousSession;
            ExtraAttachments = extraAttachments;
            ExtraSummaryLine = extraSummaryLine;
            ExtraDetailedReportFooter = extraDetailedReportFooter;
        }

        public static ReportEvidence CollectLive(
            byte[] screenshotJpg,
            string buildTag = null,
            PreviousSessionExit previousSession = null,
            IReadOnlyList<ReportAttachment> extraAttachments = null,
            string extraSummaryLine = null,
            string extraDetailedReportFooter = null
        ) =>
            new(
                buildTag,
                screenshotJpg,
                ConsoleLogCollector.GetErrorGroups(),
                ConsoleLogCollector.GetFormattedLogs(),
                previousSession,
                extraAttachments,
                extraSummaryLine,
                extraDetailedReportFooter
            );
    }
}
