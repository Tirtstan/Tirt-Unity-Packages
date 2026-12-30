using System;
using System.Collections.Generic;
using System.Text;
using ImGuiNET;
using UnityEngine;

namespace Tirt.DebugPanel
{
    /// <summary>Built-in Dear ImGui tab showing captured Unity console logs with filtering, search, and copy.</summary>
    [DebugDrawer("Tools", Order = 10, Description = "Filter, inspect, and copy captured Unity logs.")]
    public sealed class LogViewerDrawer : IDebugDrawer
    {
        public string DebugTabName => "Logs";

        private bool showLogs = true;
        private bool showWarnings = true;
        private bool showErrors = true;
        private bool showExceptions = true;
        private bool autoScroll = true;
        private bool wordWrap = true;
        private string searchFilter = string.Empty;
        private int expandedFilteredIndex = -1;
        private int lastRenderedLogCount;

        public void DrawDebugImGui()
        {
            List<DebugLogEntry> logs = DebugLogBuffer.GetSnapshot();
            List<DebugLogEntry> filteredLogs = BuildFilteredLogs(logs);

            ImGui.Text($"Captured logs: {logs.Count} (showing {filteredLogs.Count})");

            ImGui.Checkbox("Log", ref showLogs);
            ImGui.SameLine();
            ImGui.Checkbox("Warning", ref showWarnings);
            ImGui.SameLine();
            ImGui.Checkbox("Error", ref showErrors);
            ImGui.SameLine();
            ImGui.Checkbox("Exception", ref showExceptions);
            ImGui.SameLine();
            ImGui.Checkbox("Auto-scroll", ref autoScroll);
            ImGui.SameLine();
            ImGui.Checkbox("Word wrap", ref wordWrap);

            ImGui.SetNextItemWidth(-1f);
            ImGui.InputTextWithHint("##LogSearch", "Search messages and stack traces...", ref searchFilter, 128);

            if (ImGui.Button("Clear"))
            {
                DebugLogBuffer.Clear();
                expandedFilteredIndex = -1;
                lastRenderedLogCount = 0;
            }

            ImGui.SameLine();
            if (ImGui.Button("Copy Visible"))
                GUIUtility.systemCopyBuffer = BuildFormattedLogs(filteredLogs);

            ImGui.SameLine();
            if (ImGui.Button("Copy All"))
                GUIUtility.systemCopyBuffer = DebugLogBuffer.GetFormattedLogs();

            ImGui.Separator();

            if (ImGui.BeginChild("LogViewerScroll", new System.Numerics.Vector2(0f, 0f), ImGuiChildFlags.None))
            {
                bool scrollToBottom = false;
                if (autoScroll)
                {
                    float scrollY = ImGui.GetScrollY();
                    float scrollMaxY = ImGui.GetScrollMaxY();
                    bool atBottom = scrollMaxY <= 0f || scrollY >= scrollMaxY - 2f;
                    scrollToBottom = atBottom || filteredLogs.Count > lastRenderedLogCount;
                }

                lastRenderedLogCount = filteredLogs.Count;

                if (filteredLogs.Count == 0)
                {
                    ImGui.TextDisabled("No logs match the current filters.");
                }
                else
                {
                    const int maxDrawnRows = 120;
                    int start = Math.Max(0, filteredLogs.Count - maxDrawnRows);
                    if (start > 0)
                        ImGui.TextDisabled($"... {start} older logs hidden (clear or filter to reduce)");

                    for (int i = start; i < filteredLogs.Count; i++)
                        DrawLogEntry(filteredLogs[i], i);
                }

                if (scrollToBottom)
                    ImGui.SetScrollHereY(1.0f);

                ImGui.EndChild();
            }
        }

        private List<DebugLogEntry> BuildFilteredLogs(List<DebugLogEntry> logs)
        {
            var filteredLogs = new List<DebugLogEntry>(logs.Count);
            string filter = searchFilter.Trim();

            for (int i = 0; i < logs.Count; i++)
            {
                DebugLogEntry log = logs[i];
                if (!ShouldShowType(log.Type))
                    continue;

                if (filter.Length > 0 && !MatchesFilter(log, filter))
                    continue;

                filteredLogs.Add(log);
            }

            if (expandedFilteredIndex >= filteredLogs.Count)
                expandedFilteredIndex = -1;

            return filteredLogs;
        }

        private bool ShouldShowType(LogType type) =>
            type switch
            {
                LogType.Log => showLogs,
                LogType.Warning => showWarnings,
                LogType.Error => showErrors,
                LogType.Exception => showExceptions,
                LogType.Assert => showErrors,
                _ => true,
            };

        private static bool MatchesFilter(DebugLogEntry log, string filter) =>
            (log.Message != null && log.Message.Contains(filter, StringComparison.OrdinalIgnoreCase))
            || (log.StackTrace != null && log.StackTrace.Contains(filter, StringComparison.OrdinalIgnoreCase))
            || log.Type.ToString().Contains(filter, StringComparison.OrdinalIgnoreCase);

        private void DrawLogEntry(DebugLogEntry log, int filteredIndex)
        {
            System.Numerics.Vector4 color = GetLogColor(log.Type);
            bool hasStackTrace =
                !string.IsNullOrEmpty(log.StackTrace)
                && (log.Type == LogType.Error || log.Type == LogType.Exception || log.Type == LogType.Assert);
            bool isExpanded = expandedFilteredIndex == filteredIndex;

            ImGui.PushStyleColor(ImGuiCol.Text, color);
            string label = $"[{log.Timestamp}] [{log.Type}] {log.Message}";
            if (hasStackTrace)
            {
                if (wordWrap)
                {
                    ImGui.TextWrapped(label);
                    if (ImGui.IsItemClicked())
                        expandedFilteredIndex = isExpanded ? -1 : filteredIndex;
                }
                else if (ImGui.Selectable($"{label}##log_{filteredIndex}", isExpanded))
                {
                    expandedFilteredIndex = isExpanded ? -1 : filteredIndex;
                }
            }
            else if (wordWrap)
            {
                ImGui.TextWrapped(label);
            }
            else
            {
                ImGui.TextUnformatted(label);
            }

            ImGui.PopStyleColor();

            if (hasStackTrace && isExpanded)
            {
                ImGui.Indent();
                ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.75f, 0.75f, 0.75f, 1f));
                if (wordWrap)
                    ImGui.TextWrapped(log.StackTrace);
                else
                    ImGui.TextUnformatted(log.StackTrace);
                ImGui.PopStyleColor();
                ImGui.Unindent();
            }
        }

        private static System.Numerics.Vector4 GetLogColor(LogType type) =>
            type switch
            {
                LogType.Warning => new System.Numerics.Vector4(1f, 0.85f, 0.2f, 1f),
                LogType.Error => new System.Numerics.Vector4(1f, 0.35f, 0.35f, 1f),
                LogType.Exception => new System.Numerics.Vector4(1f, 0.45f, 0.75f, 1f),
                LogType.Assert => new System.Numerics.Vector4(1f, 0.35f, 0.35f, 1f),
                _ => new System.Numerics.Vector4(0.9f, 0.9f, 0.9f, 1f),
            };

        private static string BuildFormattedLogs(IReadOnlyList<DebugLogEntry> logs)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < logs.Count; i++)
            {
                DebugLogEntry log = logs[i];
                sb.Append('[')
                    .Append(log.Timestamp)
                    .Append("] [")
                    .Append(log.Type)
                    .Append("] ")
                    .AppendLine(log.Message);
                if (
                    !string.IsNullOrEmpty(log.StackTrace)
                    && (log.Type == LogType.Error || log.Type == LogType.Exception || log.Type == LogType.Assert)
                )
                    sb.AppendLine(log.StackTrace);
            }

            return sb.ToString();
        }
    }
}
