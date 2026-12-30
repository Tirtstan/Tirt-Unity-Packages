using System;
using System.Collections.Generic;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.UserReporting
{
    public struct ConsoleLogEntry
    {
        public string Timestamp;
        public LogType Type;
        public string Message;
        public string StackTrace;
    }

    /// <summary>Every buffered occurrence of one error message. <see cref="StackTrace"/> is from the latest occurrence.</summary>
    public sealed class ConsoleErrorGroup
    {
        public LogType Type;
        public string Message;
        public string StackTrace;
        public int Count;
        public string LastTimestamp;
    }

    /// <summary>
    /// Captures Unity console logs and exceptions in a thread-safe bounded ring buffer, safely reset across disabled
    /// domain reloads.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ConsoleLogCollector
    {
        private const int DefaultMaxLogs = 500;

        private static readonly Queue<ConsoleLogEntry> LogQueue = new();
        private static readonly object LockObj = new();
        private static bool isInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            lock (LockObj)
            {
                Application.logMessageReceivedThreaded -= HandleLog;
                LogQueue.Clear();
                isInitialized = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Initialize()
        {
            lock (LockObj)
            {
                if (isInitialized)
                    return;

                Application.logMessageReceivedThreaded -= HandleLog;
                Application.logMessageReceivedThreaded += HandleLog;
                isInitialized = true;
            }
        }

        private static void HandleLog(string logString, string stackTrace, LogType type)
        {
            lock (LockObj)
            {
                if (LogQueue.Count >= DefaultMaxLogs)
                    LogQueue.Dequeue();

                LogQueue.Enqueue(
                    new ConsoleLogEntry
                    {
                        Timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff"),
                        Type = type,
                        Message = logString,
                        StackTrace = stackTrace,
                    }
                );
            }
        }

        public static List<ConsoleLogEntry> GetLogsSnapshot()
        {
            lock (LockObj)
                return new List<ConsoleLogEntry>(LogQueue);
        }

        public static void Clear()
        {
            lock (LockObj)
                LogQueue.Clear();
        }

        public static string GetFormattedLogs(int maxCount = DefaultMaxLogs)
        {
            var sb = new StringBuilder();
            List<ConsoleLogEntry> logsSnapshot;

            lock (LockObj)
                logsSnapshot = new List<ConsoleLogEntry>(LogQueue);

            int countToTake = Math.Min(logsSnapshot.Count, maxCount);
            int startIndex = logsSnapshot.Count - 1;
            int endIndex = logsSnapshot.Count - countToTake;

            for (int i = startIndex; i >= endIndex; i--)
            {
                ConsoleLogEntry log = logsSnapshot[i];
                sb.AppendLine($"* **[{log.Timestamp}] [{log.Type}]** {DiscordSanitizer.Sanitize(log.Message)}");
                if (
                    !string.IsNullOrEmpty(log.StackTrace)
                    && (log.Type == LogType.Exception || log.Type == LogType.Error)
                )
                {
                    sb.AppendLine("  ```");
                    sb.AppendLine(DiscordSanitizer.Sanitize(log.StackTrace));
                    sb.AppendLine("  ```");
                }
            }

            return sb.ToString();
        }

        public static List<ConsoleErrorGroup> GetErrorGroups()
        {
            var groupsByMessage = new Dictionary<string, ConsoleErrorGroup>();
            var order = new List<ConsoleErrorGroup>();

            lock (LockObj)
            {
                foreach (ConsoleLogEntry log in LogQueue)
                {
                    if (log.Type is not (LogType.Error or LogType.Exception or LogType.Assert))
                        continue;

                    if (groupsByMessage.TryGetValue(log.Message, out ConsoleErrorGroup group))
                    {
                        group.Count++;
                        group.LastTimestamp = log.Timestamp;
                        group.StackTrace = log.StackTrace;
                        order.Remove(group);
                    }
                    else
                    {
                        group = new ConsoleErrorGroup
                        {
                            Type = log.Type,
                            Message = log.Message,
                            StackTrace = log.StackTrace,
                            Count = 1,
                            LastTimestamp = log.Timestamp,
                        };
                        groupsByMessage.Add(log.Message, group);
                    }

                    order.Add(group);
                }
            }

            order.Reverse();
            return order;
        }
    }
}
