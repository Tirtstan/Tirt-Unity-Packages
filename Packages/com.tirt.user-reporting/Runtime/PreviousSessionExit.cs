using System;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.UserReporting
{
    public enum UncleanExitKind
    {
        Crashed,
        ClosedUnexpectedly,
    }

    [Serializable]
    public class SessionMarker
    {
        public string Version = string.Empty;
        public string StartedUtc = string.Empty;
        public string LastScene = string.Empty;
    }

    /// <summary>
    /// Describes an earlier run of the game that ended without a normal quit and captures the tail of its log.
    /// </summary>
    [NoAutoStaticsCleanup]
    public sealed class PreviousSessionExit
    {
        private const int LogTailBytes = 1024 * 1024;
        private const int CrashExcerptLineLimit = 30;
        private const int LastLinesCount = 15;
        private const int CrashBlockSpan = 4000;

        private static readonly string[] CrashMarkers =
        {
            "Crash!!!",
            "========== OUTPUTTING STACK TRACE ==================",
            "Received signal SIG",
            "Native Crash Reporting",
        };

        public string Version { get; }
        public DateTime? StartedUtc { get; }
        public string LastScene { get; }
        public DateTime? EndedUtc { get; }
        public string LogTail { get; }
        public bool LogTailIsPartial { get; }
        public string CrashExcerpt { get; }
        public string LastLogLines { get; }
        public string MissingLogReason { get; }

        public bool HasLog => LogTail != null;
        public bool HasCrashTrace => CrashExcerpt != null;
        public UncleanExitKind Kind => HasCrashTrace ? UncleanExitKind.Crashed : UncleanExitKind.ClosedUnexpectedly;

        public float SessionSeconds =>
            StartedUtc.HasValue && EndedUtc.HasValue
                ? Mathf.Max(0f, (float)(EndedUtc.Value - StartedUtc.Value).TotalSeconds)
                : -1f;

        public PreviousSessionExit(
            string version,
            DateTime? startedUtc,
            string lastScene,
            DateTime? endedUtc,
            string logTail,
            bool logTailIsPartial,
            string missingLogReason
        )
        {
            Version = version;
            StartedUtc = startedUtc;
            LastScene = lastScene;
            EndedUtc = endedUtc;
            LogTail = logTail;
            LogTailIsPartial = logTailIsPartial;
            MissingLogReason = missingLogReason;

            if (logTail == null)
                return;

            CrashExcerpt = FindCrashExcerpt(logTail);
            LastLogLines = TakeLastLines(logTail, LastLinesCount);
        }

        public static PreviousSessionExit Read(SessionMarker marker, string logPath)
        {
            DateTime? startedUtc = ParseUtc(marker.StartedUtc);
            if (!File.Exists(logPath))
                return Create(marker, startedUtc, null, null, false, $"No log found at {logPath}.");

            DateTime lastWriteUtc = File.GetLastWriteTimeUtc(logPath);
            if (startedUtc.HasValue && lastWriteUtc < startedUtc.Value.AddMinutes(-1))
            {
                return Create(
                    marker,
                    startedUtc,
                    null,
                    null,
                    false,
                    $"The log at {logPath} was last written {lastWriteUtc:u}, before that session started "
                        + $"({startedUtc.Value:u}), so it belongs to another run."
                );
            }

            try
            {
                using var stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                bool isPartial = stream.Length > LogTailBytes;
                if (isPartial)
                    stream.Seek(-LogTailBytes, SeekOrigin.End);

                using var reader = new StreamReader(stream, Encoding.UTF8);
                string tail = reader.ReadToEnd();
                if (isPartial)
                {
                    int firstLineEnd = tail.IndexOf('\n');
                    if (firstLineEnd >= 0)
                        tail = tail.Substring(firstLineEnd + 1);
                }

                return Create(marker, startedUtc, lastWriteUtc, tail, isPartial, null);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Create(
                    marker,
                    startedUtc,
                    lastWriteUtc,
                    null,
                    false,
                    $"Could not read {logPath}: {exception.Message}"
                );
            }
        }

        public byte[] GetLogAttachmentBytes()
        {
            string header = LogTailIsPartial
                ? $"[Only the last {LogTailBytes / 1024} KB of the log are included.]\n\n"
                : string.Empty;
            return Encoding.UTF8.GetBytes(header + LogTail);
        }

        private static PreviousSessionExit Create(
            SessionMarker marker,
            DateTime? startedUtc,
            DateTime? endedUtc,
            string logTail,
            bool isPartial,
            string missingLogReason
        ) => new(marker.Version, startedUtc, marker.LastScene, endedUtc, logTail, isPartial, missingLogReason);

        private static DateTime? ParseUtc(string value) =>
            DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsed)
                ? parsed.ToUniversalTime()
                : null;

        private static string FindCrashExcerpt(string log)
        {
            var lastPositions = new int[CrashMarkers.Length];
            int latest = -1;
            for (int i = 0; i < CrashMarkers.Length; i++)
            {
                lastPositions[i] = log.LastIndexOf(CrashMarkers[i], StringComparison.Ordinal);
                latest = Mathf.Max(latest, lastPositions[i]);
            }

            if (latest < 0)
                return null;

            int start = latest;
            foreach (int position in lastPositions)
            {
                if (position >= 0 && latest - position <= CrashBlockSpan)
                    start = Mathf.Min(start, position);
            }

            int lineStart = log.LastIndexOf('\n', start) + 1;
            string[] lines = log.Substring(lineStart).Split('\n');
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length && i < CrashExcerptLineLimit; i++)
                sb.Append(lines[i].TrimEnd()).Append('\n');

            return sb.ToString().TrimEnd();
        }

        private static string TakeLastLines(string log, int count)
        {
            string[] lines = log.TrimEnd().Split('\n');
            int first = Mathf.Max(0, lines.Length - count);
            var sb = new StringBuilder();
            for (int i = first; i < lines.Length; i++)
                sb.Append(lines[i].TrimEnd()).Append('\n');

            return sb.ToString().TrimEnd();
        }
    }
}
