using System;
using System.Collections.Generic;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.DebugPanel
{
    /// <summary>Immutable snapshot of one captured Unity console log line.</summary>
    public readonly struct DebugLogEntry
    {
        public readonly string Timestamp;
        public readonly LogType Type;
        public readonly string Message;
        public readonly string StackTrace;

        public DebugLogEntry(string timestamp, LogType type, string message, string stackTrace)
        {
            Timestamp = timestamp;
            Type = type;
            Message = message;
            StackTrace = stackTrace;
        }
    }

    /// <summary>
    /// Thread-safe bounded ring buffer capturing Unity logs for <see cref="LogViewerDrawer"/>.
    /// Explicitly resets under lock on Domain-Reload-Disabled Play Mode entry.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class DebugLogBuffer
    {
        private const int MaxEntries = 500;
        private static readonly object SyncRoot = new();
        private static readonly Queue<DebugLogEntry> Entries = new(MaxEntries);
        private static bool initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitializeOnLoad()
        {
            lock (SyncRoot)
                Entries.Clear();

            EnsureSubscribed();
        }

        public static void EnsureSubscribed()
        {
            lock (SyncRoot)
            {
                if (initialized)
                    return;

                Application.logMessageReceivedThreaded += HandleLog;
                initialized = true;
            }
        }

        public static void Clear()
        {
            lock (SyncRoot)
                Entries.Clear();
        }

        public static List<DebugLogEntry> GetSnapshot()
        {
            EnsureSubscribed();
            lock (SyncRoot)
                return new List<DebugLogEntry>(Entries);
        }

        public static string GetFormattedLogs()
        {
            List<DebugLogEntry> snapshot = GetSnapshot();
            var sb = new StringBuilder();
            for (int i = 0; i < snapshot.Count; i++)
            {
                DebugLogEntry entry = snapshot[i];
                sb.Append('[')
                    .Append(entry.Timestamp)
                    .Append("] [")
                    .Append(entry.Type)
                    .Append("] ")
                    .AppendLine(entry.Message);
                if (
                    !string.IsNullOrEmpty(entry.StackTrace)
                    && (entry.Type == LogType.Error || entry.Type == LogType.Exception || entry.Type == LogType.Assert)
                )
                    sb.AppendLine(entry.StackTrace);
            }

            return sb.ToString();
        }

        internal static void RecordForTests(LogType type, string message, string stackTrace = "") =>
            HandleLog(message, stackTrace, type);

        private static void HandleLog(string condition, string stackTrace, LogType type)
        {
            var entry = new DebugLogEntry(
                DateTime.Now.ToString("HH:mm:ss"),
                type,
                condition ?? string.Empty,
                stackTrace
            );
            lock (SyncRoot)
            {
                if (Entries.Count >= MaxEntries)
                    Entries.Dequeue();

                Entries.Enqueue(entry);
            }
        }
    }
}
