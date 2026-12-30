using System;
using System.Collections.Generic;
using System.Text;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Compiles high-detail diagnostic data from <see cref="IReportContextProvider"/> and
    /// <see cref="SystemInfoCollector"/> into a structured Markdown document.
    /// </summary>
    public static class DiagnosticReportBuilder
    {
        public static string BuildFullReport(UserReport report, IReportContextProvider contextProvider = null)
        {
            IReportContextProvider context = contextProvider ?? ReportContextRegistry.Current;
            var sb = new StringBuilder();

            sb.AppendLine($"# {context.ReportTitle} - DIAGNOSTIC REPORT");
            sb.AppendLine();
            sb.AppendLine($"- **Generated (UTC):** {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- **Report ID:** {report.Id}");
            sb.AppendLine($"- **Category:** {UserReportCategories.GetDisplayName(report.Category)}");
            sb.AppendLine($"- **How often:** {UserReportFrequencies.GetReportText(report.Frequency)}");
            sb.AppendLine($"- **Summary:** {DiscordSanitizer.Sanitize(report.Summary)}");
            sb.AppendLine();
            sb.AppendLine("## Description");
            sb.AppendLine(
                string.IsNullOrWhiteSpace(report.Description)
                    ? "*(No description provided)*"
                    : DiscordSanitizer.Sanitize(report.Description)
            );
            sb.AppendLine();

            sb.AppendLine("## 1. Game Context & Runtime State");
            sb.AppendLine();
            sb.AppendLine("### Runtime Metadata");
            sb.AppendLine("| Key | Value |");
            sb.AppendLine("| :--- | :--- |");
            IReadOnlyDictionary<string, string> gameContext = context.GetDetailedMetadata();
            if (gameContext != null)
            {
                foreach (KeyValuePair<string, string> kvp in gameContext)
                    sb.AppendLine($"| {kvp.Key} | {kvp.Value} |");
            }

            sb.AppendLine();

            IReadOnlyDictionary<string, string> playerOptions = context.GetPlayerOptionsMetadata();
            if (playerOptions != null && playerOptions.Count > 0)
            {
                sb.AppendLine("## 2. In-Game Settings & Configuration");
                sb.AppendLine();
                sb.AppendLine("| Setting | Value |");
                sb.AppendLine("| :--- | :--- |");
                foreach (KeyValuePair<string, string> kvp in playerOptions)
                    sb.AppendLine($"| {kvp.Key} | {kvp.Value} |");

                sb.AppendLine();
            }

            string playerDiagnostics = context.GetPlayerAndInputDiagnostics();
            if (!string.IsNullOrWhiteSpace(playerDiagnostics))
            {
                sb.AppendLine("## 3. Players, Inputs & Connected Clients");
                sb.AppendLine();
                sb.AppendLine(playerDiagnostics);
                sb.AppendLine();
            }

            sb.AppendLine("## 4. System & Hardware Specifications");
            sb.AppendLine();
            sb.AppendLine("| Key | Value |");
            sb.AppendLine("| :--- | :--- |");
            foreach (KeyValuePair<string, string> kvp in SystemInfoCollector.GetDetailedMetadata())
                sb.AppendLine($"| {kvp.Key} | {kvp.Value} |");

            sb.AppendLine();
            sb.AppendLine("## 5. Recent Console Logs & Exception Traces");
            sb.AppendLine();
            sb.AppendLine(
                $"*Console logs have been captured and attached separately as `{ReportFileNames.ConsoleLogs(report.Id)}`.*"
            );

            return sb.ToString();
        }
    }
}
