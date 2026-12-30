namespace Tirt.UserReporting
{
    /// <summary>Names of files a report carries, each led by the report ID so downloaded files sort together.</summary>
    public static class ReportFileNames
    {
        public static string Screenshot(string reportId) => $"{reportId}_screenshot.jpg";

        public static string DetailedReport(string reportId) => $"{reportId}_detailed_report.md";

        public static string ConsoleLogs(string reportId) => $"{reportId}_console_logs.md";

        public static string PreviousSessionLog(string reportId) => $"{reportId}_previous_session_log.txt";

        public static string CustomAttachment(string reportId, string fileSuffix)
        {
            string suffix = string.IsNullOrWhiteSpace(fileSuffix) ? "attachment.bin" : fileSuffix.Trim().TrimStart('_');
            return $"{reportId}_{suffix}";
        }

        public static string Payload(string reportId) => $"{reportId}_payload.json";
    }
}
