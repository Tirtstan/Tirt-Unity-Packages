using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Persists reports that failed due to transient network/server errors and retries them later. Safely protects
    /// in-flight retry folders from concurrent queue trimming.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ReportOutbox
    {
        private const string FolderName = "ReportOutbox";
        private const string EntryFileName = "entry.json";
        private const string PayloadFileName = "payload.json";
        private const string FilesFolderName = "files";
        private const string PartialSuffix = ".partial";
        internal const int MaxQueuedReports = 10;
        private const int MaxAttempts = 5;
        private const int MessageContentLimit = 2000;
        private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

        private static bool isRetrying;
        private static string activeRetryFolder;
        private static string customRootFolderForTests;

        [Serializable]
        private class OutboxEntry
        {
            public string ReportId = string.Empty;
            public string CreatedUtc = string.Empty;
            public int Attempts;
            public ReportDestination Destination;
            public List<OutboxAttachment> Attachments = new();
        }

        [Serializable]
        private class OutboxAttachment
        {
            public string FileName = string.Empty;
            public string ContentType = string.Empty;
        }

        private readonly struct LoadedEntry
        {
            public readonly string Folder;
            public readonly OutboxEntry Entry;
            public readonly DateTime CreatedUtc;

            public LoadedEntry(string folder, OutboxEntry entry, DateTime createdUtc)
            {
                Folder = folder;
                Entry = entry;
                CreatedUtc = createdUtc;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            isRetrying = false;
            activeRetryFolder = null;
            customRootFolderForTests = null;
        }

        internal static void SetTestRootFolder(string folder) => customRootFolderForTests = folder;

        internal static void SetRetryingStateForTests(bool retrying, string activeFolder = null)
        {
            isRetrying = retrying;
            activeRetryFolder = activeFolder;
        }

        private static string RootFolder =>
            !string.IsNullOrEmpty(customRootFolderForTests)
                ? customRootFolderForTests
                : Path.Combine(Application.persistentDataPath, FolderName);

        public static bool TryEnqueue(ReportSubmission submission, ReportDestination destination)
        {
            string folder = Path.Combine(RootFolder, submission.ReportId);
            string partialFolder = folder + PartialSuffix;
            try
            {
                if (Directory.Exists(partialFolder))
                    Directory.Delete(partialFolder, true);

                string filesFolder = Path.Combine(partialFolder, FilesFolderName);
                Directory.CreateDirectory(filesFolder);

                var entry = new OutboxEntry
                {
                    ReportId = submission.ReportId,
                    CreatedUtc = DateTime.UtcNow.ToString("o"),
                    Destination = destination,
                };
                foreach (ReportAttachment attachment in submission.Attachments)
                {
                    File.WriteAllBytes(Path.Combine(filesFolder, attachment.FileName), attachment.Bytes);
                    entry.Attachments.Add(
                        new OutboxAttachment { FileName = attachment.FileName, ContentType = attachment.ContentType }
                    );
                }

                File.WriteAllText(Path.Combine(partialFolder, PayloadFileName), submission.PayloadJson);
                File.WriteAllText(Path.Combine(partialFolder, EntryFileName), JsonUtility.ToJson(entry));

                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);

                Directory.Move(partialFolder, folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError(
                    $"[ReportOutbox] Expected to save report {submission.ReportId} for a later retry in {folder}; "
                        + $"actual: {exception.GetType().Name}: {exception.Message}."
                );
                TryDeleteFolder(partialFolder);
                return false;
            }

            Debug.Log($"[ReportOutbox] Saved report {submission.ReportId} to retry later.");
            TrimToLimit(destination);
            return true;
        }

        public static async Awaitable<int> RetryAsync(ReportForumTarget target, ReportDestination destination)
        {
            if (isRetrying)
                return 0;

            isRetrying = true;
            int accepted = 0;
            try
            {
                foreach (LoadedEntry loaded in LoadEntries(destination))
                {
                    if (IsExpired(loaded))
                    {
                        Debug.LogWarning(
                            $"[ReportOutbox] Dropping report {loaded.Entry.ReportId}: saved {loaded.CreatedUtc:u} after "
                                + $"{loaded.Entry.Attempts} failed attempts (limit {MaxAttempts} attempts or {MaxAge.TotalDays} days)."
                        );
                        TryDeleteFolder(loaded.Folder);
                        continue;
                    }

                    activeRetryFolder = loaded.Folder;
                    if (!TryLoadSubmission(loaded, out ReportSubmission submission))
                    {
                        activeRetryFolder = null;
                        continue;
                    }

                    ReportPostOutcome outcome = await ReportForumSender.PostAsync(target, submission);
                    activeRetryFolder = null;

                    if (outcome == ReportPostOutcome.Accepted)
                    {
                        accepted++;
                        TryDeleteFolder(loaded.Folder);
                        continue;
                    }

                    if (outcome == ReportPostOutcome.Rejected)
                    {
                        Debug.LogError(
                            $"[ReportOutbox] Dropping report {loaded.Entry.ReportId}: the forum refused it on retry."
                        );
                        TryDeleteFolder(loaded.Folder);
                        continue;
                    }

                    loaded.Entry.Attempts++;
                    TryWriteEntry(loaded);
                    break;
                }
            }
            finally
            {
                activeRetryFolder = null;
                isRetrying = false;
            }

            TrimToLimit(destination);

            if (accepted > 0)
                Debug.Log($"[ReportOutbox] Sent {accepted} saved report{(accepted == 1 ? "" : "s")}.");

            return accepted;
        }

        private static bool IsExpired(LoadedEntry loaded) =>
            loaded.Entry.Attempts >= MaxAttempts || DateTime.UtcNow - loaded.CreatedUtc > MaxAge;

        private static List<LoadedEntry> LoadEntries(ReportDestination destination)
        {
            var entries = new List<LoadedEntry>();
            if (!Directory.Exists(RootFolder))
                return entries;

            foreach (string folder in Directory.GetDirectories(RootFolder))
            {
                if (folder.EndsWith(PartialSuffix, StringComparison.Ordinal))
                {
                    TryDeleteFolder(folder);
                    continue;
                }

                OutboxEntry entry = TryReadEntry(folder);
                if (
                    entry == null
                    || !DateTime.TryParse(
                        entry.CreatedUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out DateTime createdUtc
                    )
                )
                {
                    Debug.LogWarning($"[ReportOutbox] Deleting unreadable saved report {folder}.");
                    TryDeleteFolder(folder);
                    continue;
                }

                if (entry.Destination == destination)
                    entries.Add(new LoadedEntry(folder, entry, createdUtc.ToUniversalTime()));
            }

            return entries.OrderBy(entry => entry.CreatedUtc).ToList();
        }

        private static OutboxEntry TryReadEntry(string folder)
        {
            try
            {
                string path = Path.Combine(folder, EntryFileName);
                return File.Exists(path) ? JsonUtility.FromJson<OutboxEntry>(File.ReadAllText(path)) : null;
            }
            catch (Exception exception)
                when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return null;
            }
        }

        private static string AddSentLateNote(string payloadJson, LoadedEntry loaded)
        {
            long sentUnix = new DateTimeOffset(loaded.CreatedUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            int tries = loaded.Entry.Attempts + 2;
            string note = $"⏳ **Sent late:** written <t:{sentUnix}:f>, delivered after {tries} tries.";

            JObject payload;
            try
            {
                payload = JObject.Parse(payloadJson);
            }
            catch (JsonReaderException exception)
            {
                Debug.LogWarning(
                    $"[ReportOutbox] Saved report {loaded.Entry.ReportId} has unreadable post JSON: {exception.Message}"
                );
                return payloadJson;
            }

            string content = (string)payload["content"] ?? string.Empty;
            string combined = note + "\n\n" + content;
            if (combined.Length > MessageContentLimit)
            {
                int cut = MessageContentLimit - 1;
                if (char.IsHighSurrogate(combined[cut - 1]))
                    cut--;

                combined = combined.Substring(0, cut).TrimEnd() + "…";
            }

            payload["content"] = combined;
            return payload.ToString(Formatting.None);
        }

        private static bool TryLoadSubmission(LoadedEntry loaded, out ReportSubmission submission)
        {
            try
            {
                string payloadJson = File.ReadAllText(Path.Combine(loaded.Folder, PayloadFileName));
                var attachments = new List<ReportAttachment>();
                foreach (OutboxAttachment attachment in loaded.Entry.Attachments)
                {
                    string path = Path.Combine(loaded.Folder, FilesFolderName, attachment.FileName);
                    attachments.Add(
                        new ReportAttachment(attachment.FileName, attachment.ContentType, File.ReadAllBytes(path))
                    );
                }

                submission = new ReportSubmission(
                    loaded.Entry.ReportId,
                    AddSentLateNote(payloadJson, loaded),
                    attachments
                );
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning(
                    $"[ReportOutbox] Deleting saved report {loaded.Entry.ReportId}: files unreadable ({exception.Message})."
                );
                TryDeleteFolder(loaded.Folder);
                submission = null;
                return false;
            }
        }

        private static void TryWriteEntry(LoadedEntry loaded)
        {
            try
            {
                File.WriteAllText(Path.Combine(loaded.Folder, EntryFileName), JsonUtility.ToJson(loaded.Entry));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError(
                    $"[ReportOutbox] Failed to update attempt count for {loaded.Entry.ReportId}: {exception.Message}"
                );
            }
        }

        /// <summary>
        /// Keeps at most <see cref="MaxQueuedReports"/> saved reports per destination by dropping the oldest, skipping
        /// trim while a retry pass is active so in-flight report folders are never deleted underneath <see cref="RetryAsync"/>.
        /// </summary>
        internal static void TrimToLimit(ReportDestination destination)
        {
            if (isRetrying)
                return;

            List<LoadedEntry> entries = LoadEntries(destination);
            for (int i = 0; i < entries.Count - MaxQueuedReports; i++)
            {
                if (string.Equals(entries[i].Folder, activeRetryFolder, StringComparison.OrdinalIgnoreCase))
                    continue;

                Debug.LogWarning(
                    $"[ReportOutbox] Dropping report {entries[i].Entry.ReportId}: more than {MaxQueuedReports} reports waiting."
                );
                TryDeleteFolder(entries[i].Folder);
            }
        }

        private static void TryDeleteFolder(string folder)
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"[ReportOutbox] Failed to delete {folder}: {exception.Message}");
            }
        }
    }
}
