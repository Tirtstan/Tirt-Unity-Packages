using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Networking;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Posts reports to a Discord Forum channel (<see cref="ReportForumTarget"/>), or saves local backups in debug
    /// simulation mode. Uses unscaled wall-clock time so simulations never stall when <c>Time.timeScale == 0</c>, and
    /// strictly enforces Discord's 6,000-character total embed budget.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ReportForumSender
    {
        private const int MessageContentLimit = 2000;
        private const int ThreadNameLimit = 100;
        private const int EmbedTitleLimit = 256;
        private const int EmbedTotalLimit = 6000;

        private const int SummaryDescriptionCap = 1500;
        private const int ErrorsDescriptionCap = 2000;
        private const int PlayersDescriptionCap = 1200;
        private const int SystemDescriptionCap = 700;
        private const int CrashDescriptionCap = 1800;
        private const int ErrorGroupLimit = 5;
        private const int ErrorMessageLimit = 220;
        private const int StackTraceLineLimit = 10;
        private const int StackTraceCharacterLimit = 900;
        private const int CodeBlockFenceLength = 8;

        private const int ErrorEmbedColor = 0xE74C3C;
        private const int InfoEmbedColor = 0x5865F2;
        private const int UnexpectedCloseEmbedColor = 0xE67E22;

        private const int UploadTimeoutSeconds = 90;
        private const string ReportsDirectoryName = "Reports";
        private const int MaxRetainedReportBackups = 20;
        private const double SimulatedStepSeconds = 0.08d;

        private static readonly JsonSerializerSettings PayloadJsonSettings = new()
        {
            NullValueHandling = NullValueHandling.Ignore,
        };

        internal const string TruncationSuffix = "\n… *(truncated, full text in the attached detailed report)*";

        private class DiscordForumPayload
        {
            public string content;
            public string thread_name;
            public List<string> applied_tags = new();
            public List<DiscordEmbed> embeds = new();
            public DiscordAllowedMentions allowed_mentions = new();
        }

        private class DiscordAllowedMentions
        {
            public List<string> parse = new();
        }

        private class DiscordEmbed
        {
            public string title;
            public string description;
            public int color;
            public DiscordImage image;
            public DiscordFooter footer;
            public string timestamp;
        }

        private class DiscordImage
        {
            public string url;
        }

        private class DiscordFooter
        {
            public string text;
        }

        private readonly struct EmbedSection
        {
            public readonly DiscordEmbed Embed;
            public readonly string Description;
            public readonly int Cap;

            public EmbedSection(DiscordEmbed embed, string description, int cap)
            {
                Embed = embed;
                Description = description;
                Cap = cap;
            }
        }

        public static async Awaitable<ReportSendResult> SendReportAsync(
            ReportForumTarget target,
            UserReport report,
            ReportEvidence evidence,
            bool simulate,
            Action<float> onProgress = null,
            IReportContextProvider contextProvider = null
        )
        {
            IReportContextProvider context = contextProvider ?? ReportContextRegistry.Current;
            string fullReportText = DiagnosticReportBuilder.BuildFullReport(report, context);
            if (!string.IsNullOrEmpty(evidence.ExtraDetailedReportFooter))
                fullReportText += "\n\n" + evidence.ExtraDetailedReportFooter;

            List<string> tagIds = ResolveForumTagIds(target, report, evidence);
            string payloadJson = JsonConvert.SerializeObject(
                BuildPayload(report, evidence, tagIds, context),
                PayloadJsonSettings
            );
            var submission = new ReportSubmission(
                report.Id,
                payloadJson,
                BuildAttachments(report.Id, evidence, fullReportText)
            );

            if (simulate)
            {
                await SimulateSendAsync(report.Id, fullReportText, payloadJson, onProgress);
                return new ReportSendResult(ReportPostOutcome.Accepted, submission);
            }

            SaveReportToPersistentStorage(report.Id, fullReportText, null);
            ReportPostOutcome outcome = await PostAsync(target, submission, onProgress);
            return new ReportSendResult(outcome, submission);
        }

        public static async Awaitable<ReportPostOutcome> PostAsync(
            ReportForumTarget target,
            ReportSubmission submission,
            Action<float> onProgress = null
        )
        {
            if (target == null || !target.HasUrl)
            {
                Debug.LogError("[ReportForumSender] Expected the report forum target to have a URL; actual: empty.");
                return ReportPostOutcome.Rejected;
            }

            List<IMultipartFormSection> formData = new()
            {
                new MultipartFormDataSection("payload_json", submission.PayloadJson, Encoding.UTF8, "application/json"),
            };
            for (int i = 0; i < submission.Attachments.Count; i++)
            {
                ReportAttachment attachment = submission.Attachments[i];
                formData.Add(
                    new MultipartFormFileSection(
                        $"file{i}",
                        attachment.Bytes,
                        attachment.FileName,
                        attachment.ContentType
                    )
                );
            }

            using UnityWebRequest www = UnityWebRequest.Post(target.Url, formData);
            www.timeout = UploadTimeoutSeconds;
            UnityWebRequestAsyncOperation operation = www.SendWebRequest();

            while (!operation.isDone)
            {
                onProgress?.Invoke(www.uploadProgress);
                await Awaitable.NextFrameAsync();
            }

            onProgress?.Invoke(1.0f);

            if (www.result == UnityWebRequest.Result.Success)
            {
                Debug.Log($"[ReportForumSender] Report {submission.ReportId} accepted by the report forum.");
                return ReportPostOutcome.Accepted;
            }

            ReportPostOutcome failure = ClassifyFailure(www.result, www.responseCode);
            string message =
                $"[ReportForumSender] Report {submission.ReportId} submission failed ({failure}): {www.error} "
                + $"(HTTP {www.responseCode})\nResponse: {www.downloadHandler?.text}";
            if (failure == ReportPostOutcome.RetryableFailure)
                Debug.LogWarning(message);
            else
                Debug.LogError(message);

            return failure;
        }

        private static ReportPostOutcome ClassifyFailure(UnityWebRequest.Result result, long responseCode)
        {
            if (result == UnityWebRequest.Result.ConnectionError)
                return ReportPostOutcome.RetryableFailure;

            if (result == UnityWebRequest.Result.ProtocolError && (responseCode == 429 || responseCode >= 500))
                return ReportPostOutcome.RetryableFailure;

            return ReportPostOutcome.Rejected;
        }

        private static List<ReportAttachment> BuildAttachments(
            string reportId,
            ReportEvidence evidence,
            string fullReportText
        )
        {
            var attachments = new List<ReportAttachment>();
            if (evidence.HasScreenshot)
            {
                attachments.Add(
                    new ReportAttachment(ReportFileNames.Screenshot(reportId), "image/jpeg", evidence.ScreenshotJpg)
                );
            }

            attachments.Add(
                new ReportAttachment(
                    ReportFileNames.DetailedReport(reportId),
                    "text/markdown",
                    Encoding.UTF8.GetBytes(fullReportText)
                )
            );

            if (!string.IsNullOrEmpty(evidence.ConsoleLogsMarkdown))
            {
                attachments.Add(
                    new ReportAttachment(
                        ReportFileNames.ConsoleLogs(reportId),
                        "text/markdown",
                        Encoding.UTF8.GetBytes(evidence.ConsoleLogsMarkdown)
                    )
                );
            }

            PreviousSessionExit previousSession = evidence.PreviousSession;
            if (previousSession is { HasLog: true })
            {
                attachments.Add(
                    new ReportAttachment(
                        ReportFileNames.PreviousSessionLog(reportId),
                        "text/plain",
                        previousSession.GetLogAttachmentBytes()
                    )
                );
            }

            if (evidence.ExtraAttachments != null)
            {
                for (int i = 0; i < evidence.ExtraAttachments.Count; i++)
                {
                    ReportAttachment extra = evidence.ExtraAttachments[i];
                    if (extra != null && extra.Bytes != null)
                        attachments.Add(extra);
                }
            }

            return attachments;
        }

        private static List<string> ResolveForumTagIds(
            ReportForumTarget target,
            UserReport report,
            ReportEvidence evidence
        )
        {
            var tagIds = new List<string>();
            if (target == null)
                return tagIds;

            var missingTags = new List<string>();

            if (target.TryGetCategoryTagId(report.Category, out ulong categoryTagId))
                tagIds.Add(categoryTagId.ToString());
            else
                missingTags.Add($"{nameof(ReportForumTarget.CategoryTags)} entry for {report.Category}");

            if (!string.IsNullOrWhiteSpace(evidence.BuildTag))
            {
                if (target.TryGetBuildTagId(evidence.BuildTag, out ulong buildTagId))
                    tagIds.Add(buildTagId.ToString());
                else
                    missingTags.Add($"{evidence.BuildTag} build tag ID");
            }

            bool hasErrors = evidence.ErrorGroups.Count > 0;
            if (hasErrors && target.HasErrorsTagId != 0)
                tagIds.Add(target.HasErrorsTagId.ToString());
            else if (hasErrors)
                missingTags.Add(nameof(ReportForumTarget.HasErrorsTagId));

            if (evidence.PreviousSession != null && target.CrashTagId != 0)
                tagIds.Add(target.CrashTagId.ToString());
            else if (evidence.PreviousSession != null)
                missingTags.Add(nameof(ReportForumTarget.CrashTagId));

            if (missingTags.Count > 0)
            {
                Debug.LogWarning(
                    $"[ReportForumSender] Report {report.Id} is missing forum tags: "
                        + $"{string.Join(", ", missingTags)}. Sending without them."
                );
            }

            return tagIds;
        }

        private static DiscordForumPayload BuildPayload(
            UserReport report,
            ReportEvidence evidence,
            List<string> tagIds,
            IReportContextProvider context
        )
        {
            List<ConsoleErrorGroup> errorGroups = evidence.ErrorGroups;
            string categoryName = UserReportCategories.GetDisplayName(report.Category);
            var summary = new DiscordEmbed
            {
                title = Truncate($"📋 {categoryName} report {report.Id}", EmbedTitleLimit),
                color = UserReportCategories.GetEmbedColor(report.Category),
                footer = new DiscordFooter { text = $"{report.Id} · v{context.DisplayVersion}" },
                timestamp = DateTime.UtcNow.ToString("o"),
            };
            if (evidence.HasScreenshot)
                summary.image = new DiscordImage { url = $"attachment://{ReportFileNames.Screenshot(report.Id)}" };

            var sections = new List<EmbedSection>
            {
                new(summary, BuildSummaryDescription(report, evidence, context), SummaryDescriptionCap),
            };

            PreviousSessionExit previousSession = evidence.PreviousSession;
            if (previousSession != null)
            {
                var crashEmbed = new DiscordEmbed
                {
                    title = previousSession.HasCrashTrace
                        ? "💥 Crashed last session"
                        : "⚠️ Closed unexpectedly last session",
                    color = previousSession.HasCrashTrace ? ErrorEmbedColor : UnexpectedCloseEmbedColor,
                };
                sections.Add(
                    new(
                        crashEmbed,
                        BuildPreviousSessionDescription(report.Id, previousSession, CrashDescriptionCap, context),
                        CrashDescriptionCap
                    )
                );
            }

            if (errorGroups.Count > 0)
            {
                var errorsEmbed = new DiscordEmbed
                {
                    title = $"⚠️ {errorGroups.Count} error{(errorGroups.Count == 1 ? "" : "s")} logged",
                    color = ErrorEmbedColor,
                };
                sections.Add(
                    new(
                        errorsEmbed,
                        BuildErrorsDescription(report.Id, errorGroups, ErrorsDescriptionCap),
                        ErrorsDescriptionCap
                    )
                );
            }

            string roster = context.GetPlayerRoster();
            if (!string.IsNullOrWhiteSpace(roster))
            {
                sections.Add(
                    new(
                        new DiscordEmbed { title = "🎮 Players", color = InfoEmbedColor },
                        roster,
                        PlayersDescriptionCap
                    )
                );
            }

            sections.Add(
                new(
                    new DiscordEmbed { title = "💻 System", color = InfoEmbedColor },
                    SystemInfoCollector.GetReportSpecs(),
                    SystemDescriptionCap
                )
            );

            int remaining = EmbedTotalLimit;
            foreach (EmbedSection section in sections)
                remaining -= section.Embed.title.Length + (section.Embed.footer?.text.Length ?? 0);

            var payload = new DiscordForumPayload
            {
                content = BuildContent(report),
                thread_name = BuildThreadName(report),
                applied_tags = tagIds,
            };

            foreach (EmbedSection section in sections)
            {
                int budget = Mathf.Max(0, Mathf.Min(section.Cap, remaining));
                section.Embed.description = Truncate(section.Description ?? string.Empty, budget);
                remaining -= section.Embed.description.Length;
                payload.embeds.Add(section.Embed);
            }

            return payload;
        }

        private static string BuildContent(UserReport report)
        {
            string description = DiscordSanitizer.Sanitize(report.Description).Trim();
            return string.IsNullOrEmpty(description)
                ? "*(No description provided)*"
                : Truncate(description, MessageContentLimit);
        }

        private static string BuildThreadName(UserReport report)
        {
            string idSuffix = $" · {report.Id}";
            string title = report.Summary.Trim();
            int titleBudget = Mathf.Max(1, ThreadNameLimit - idSuffix.Length);
            if (title.Length > titleBudget)
                title = TrimToLength(title, titleBudget - 1) + "…";

            return title + idSuffix;
        }

        private static string BuildSummaryDescription(
            UserReport report,
            ReportEvidence evidence,
            IReportContextProvider context
        )
        {
            string frequencyLine =
                report.Frequency == UserReportFrequency.NotApplicable
                    ? string.Empty
                    : $"**How often** {UserReportFrequencies.GetReportText(report.Frequency)}\n";

            string baseSummary = frequencyLine + context.GetReportSummary();
            if (!string.IsNullOrWhiteSpace(evidence.ExtraSummaryLine))
                baseSummary += "\n" + evidence.ExtraSummaryLine;

            return baseSummary;
        }

        private static string BuildPreviousSessionDescription(
            string reportId,
            PreviousSessionExit session,
            int cap,
            IReportContextProvider context
        )
        {
            string currentVersion = context.DisplayVersion;
            string version = string.IsNullOrEmpty(session.Version) ? "unknown" : $"v{session.Version}";
            if (!string.IsNullOrEmpty(session.Version) && session.Version != currentVersion)
                version += $" (now v{currentVersion})";

            string scene = string.IsNullOrEmpty(session.LastScene) ? "unknown" : session.LastScene;
            var sb = new StringBuilder($"**Version** {version} · **Last scene** {scene}\n");

            var times = new List<string>();
            if (session.StartedUtc.HasValue)
                times.Add($"**Started** {FormatDiscordTime(session.StartedUtc.Value, 'f')}");
            if (session.EndedUtc.HasValue)
                times.Add($"**Ended** {FormatDiscordTime(session.EndedUtc.Value, 'R')}");
            if (times.Count > 0)
                sb.Append(string.Join(" · ", times)).Append('\n');

            if (!session.HasLog)
            {
                sb.Append($"*No log attached: {DiscordSanitizer.Sanitize(session.MissingLogReason)}*");
                return sb.ToString();
            }

            string logFileName = ReportFileNames.PreviousSessionLog(reportId);
            string heading = session.HasCrashTrace
                ? $"\n**Crash output** (full log in {logFileName})\n"
                : "\n**Last log lines**, no crash output found, so it most likely froze or was force-closed "
                    + $"(full log in {logFileName})\n";
            string excerpt = session.HasCrashTrace ? session.CrashExcerpt : session.LastLogLines;
            int blockBudget = cap - sb.Length - heading.Length - CodeBlockFenceLength;
            string block = TakeWholeLines(excerpt.Replace("```", "'''"), blockBudget);
            if (!string.IsNullOrEmpty(block))
                sb.Append(heading).Append("```\n").Append(block).Append("\n```");

            return sb.ToString();
        }

        private static string FormatDiscordTime(DateTime utc, char style) =>
            $"<t:{new DateTimeOffset(utc, TimeSpan.Zero).ToUnixTimeSeconds()}:{style}>";

        private static string TakeWholeLines(string text, int maxCharacters)
        {
            if (maxCharacters <= 0 || string.IsNullOrEmpty(text))
                return string.Empty;

            var sb = new StringBuilder();
            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.TrimEnd();
                if (sb.Length + line.Length + 1 > maxCharacters)
                    break;

                sb.Append(line).Append('\n');
            }

            return sb.ToString().TrimEnd();
        }

        private static string BuildErrorsDescription(string reportId, List<ConsoleErrorGroup> errorGroups, int cap)
        {
            var sb = new StringBuilder();
            int shownGroups = 0;
            foreach (ConsoleErrorGroup group in errorGroups)
            {
                if (shownGroups == ErrorGroupLimit)
                    break;

                string firstLine = TrimForLine(group.Message.Split('\n')[0].Trim(), ErrorMessageLimit);
                string line = $"`×{group.Count}` **{group.Type}** {DiscordSanitizer.Sanitize(firstLine)}\n";
                if (sb.Length + line.Length > cap)
                    break;

                sb.Append(line);
                shownGroups++;
            }

            int hiddenGroups = errorGroups.Count - shownGroups;
            if (hiddenGroups > 0)
            {
                string more = $"*…and {hiddenGroups} more in {ReportFileNames.ConsoleLogs(reportId)}*\n";
                if (sb.Length + more.Length <= cap)
                    sb.Append(more);
            }

            ConsoleErrorGroup tracedGroup = errorGroups.Find(group => !string.IsNullOrWhiteSpace(group.StackTrace));
            string stackTrace = tracedGroup != null ? FormatStackTrace(tracedGroup.StackTrace) : string.Empty;
            if (!string.IsNullOrEmpty(stackTrace))
            {
                string block = $"\n**Latest stack trace** ({tracedGroup.Type})\n```\n{stackTrace}\n```";
                if (sb.Length + block.Length <= cap)
                    sb.Append(block);
            }

            return sb.ToString().TrimEnd();
        }

        private static string FormatStackTrace(string stackTrace)
        {
            if (string.IsNullOrWhiteSpace(stackTrace))
                return string.Empty;

            string[] lines = stackTrace.Replace("```", "'''").Trim().Split('\n');
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length && i < StackTraceLineLimit; i++)
            {
                string line = lines[i].TrimEnd();
                if (sb.Length + line.Length + 1 > StackTraceCharacterLimit)
                    break;

                sb.Append(line).Append('\n');
            }

            return sb.ToString().TrimEnd();
        }

        private static string TrimForLine(string text, int limit) =>
            text.Length <= limit ? text : TrimToLength(text, limit - 1) + "…";

        /// <summary>
        /// Strictly enforces <paramref name="limit"/> even when <paramref name="limit"/> is shorter than
        /// <see cref="TruncationSuffix"/>, so embeds can never exceed Discord's 6,000-character total budget.
        /// </summary>
        internal static string Truncate(string text, int limit)
        {
            if (string.IsNullOrEmpty(text) || limit <= 0)
                return string.Empty;

            if (text.Length <= limit)
                return text;

            if (limit <= TruncationSuffix.Length)
                return limit == 1 ? "…" : TrimToLength(text, limit - 1) + "…";

            return TrimToLength(text, limit - TruncationSuffix.Length) + TruncationSuffix;
        }

        private static string TrimToLength(string text, int length)
        {
            int cut = Mathf.Clamp(length, 0, text.Length);
            if (cut > 0 && cut < text.Length && char.IsHighSurrogate(text[cut - 1]))
                cut--;

            return text.Substring(0, cut);
        }

        private static async Awaitable SimulateSendAsync(
            string reportId,
            string fullReportText,
            string payloadJson,
            Action<float> onProgress
        )
        {
            Debug.Log($"[ReportForumSender] SIMULATING REPORT {reportId} TRANSMISSION (Debug Mode Active)");
            SaveReportToPersistentStorage(reportId, fullReportText, payloadJson);

            // Use real wall-clock time rather than scaled time so simulated sends work while paused (Time.timeScale == 0).
            if (!Application.isPlaying)
            {
                for (int i = 1; i <= 10; i++)
                    onProgress?.Invoke(i / 10f);
                return;
            }

            for (int i = 1; i <= 10; i++)
            {
                onProgress?.Invoke(i / 10f);
                double deadline = Time.realtimeSinceStartupAsDouble + SimulatedStepSeconds;
                while (Time.realtimeSinceStartupAsDouble < deadline)
                    await Awaitable.NextFrameAsync();
            }
        }

        private static void SaveReportToPersistentStorage(string reportId, string reportText, string payloadJson)
        {
            try
            {
                string reportsDir = Path.Combine(Application.persistentDataPath, ReportsDirectoryName);
                Directory.CreateDirectory(reportsDir);

                File.WriteAllText(Path.Combine(reportsDir, ReportFileNames.DetailedReport(reportId)), reportText);
                if (payloadJson != null)
                    File.WriteAllText(Path.Combine(reportsDir, ReportFileNames.Payload(reportId)), payloadJson);

                PruneOldReportBackups(reportsDir, MaxRetainedReportBackups);
                Debug.Log($"[ReportForumSender] Saved a local diagnostic report backup to {reportsDir}.");
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"[ReportForumSender] Failed to save backup report to persistent storage: {exception.Message}"
                );
            }
        }

        private static void PruneOldReportBackups(string reportsDir, int maxRetained)
        {
            string detailedSuffix = ReportFileNames.DetailedReport(string.Empty);
            var directoryInfo = new DirectoryInfo(reportsDir);
            FileInfo[] reports = directoryInfo.GetFiles(ReportFileNames.DetailedReport("*"));
            if (reports.Length > maxRetained)
            {
                Array.Sort(reports, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for (int i = maxRetained; i < reports.Length; i++)
                {
                    FileInfo oldReport = reports[i];
                    TryDeleteFile(oldReport.FullName);

                    string fileName = oldReport.Name;
                    if (fileName.Length > detailedSuffix.Length)
                    {
                        string oldReportId = fileName.Substring(0, fileName.Length - detailedSuffix.Length);
                        TryDeleteFile(Path.Combine(reportsDir, ReportFileNames.Payload(oldReportId)));
                    }
                }
            }

            PruneDirectoryByLastWrite(reportsDir, ReportFileNames.Payload("*"), maxRetained);
        }

        public static void PruneDirectoryByLastWrite(string directory, string searchPattern, int maxRetained)
        {
            if (!Directory.Exists(directory))
                return;

            FileInfo[] files = new DirectoryInfo(directory).GetFiles(searchPattern);
            if (files.Length <= maxRetained)
                return;

            Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            for (int i = maxRetained; i < files.Length; i++)
                TryDeleteFile(files[i].FullName);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[ReportForumSender] Could not prune old backup '{path}': {exception.Message}");
            }
        }
    }
}
