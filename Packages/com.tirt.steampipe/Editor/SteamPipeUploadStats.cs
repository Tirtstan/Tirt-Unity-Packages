using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;

namespace Tirt.SteamPipe
{
    public enum SteamPipeDepotLogLineKind
    {
        Detail,
        Milestone,
        ChunkRetry,
    }

    /// <summary>Size and chunk figures for one SteamPipe upload, parsed from SteamCMD's console and depot logs.</summary>
    [NoAutoStaticsCleanup]
    public sealed class SteamPipeUploadStats
    {
        private const string Size = @"([\d.]+)\s*(bytes|B|KB|MB|GB|TB)";

        private static readonly Regex ContentPattern = new(
            @"Found (\d+) files \(" + Size + @"\) for depot",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex NewChunksPattern = new(
            @"Found (\d+) new chunks \(\s*(\d+) used previously\s*\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex SummaryPattern = new(
            @"Summary: (\d+) files added \("
                + Size
                + @"\), (\d+) files changed \("
                + Size
                + @"\), (\d+) files removed \("
                + Size
                + @"\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex MissingChunksPattern = new(
            @"Uploading (\d+) out of (\d+) missing chunks",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex ChunkRetryPattern = new(
            @"Retrying chunk.*?HTTP (\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex ManifestPattern = new(
            @"New manifestID (\d+) created and (\d+) new chunks uploaded",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );
        private static readonly Regex BuildIdPattern = new(@"\(BuildID (\d+)\)", RegexOptions.Compiled);
        private static readonly Regex UploadMeterPattern = new(
            @"^" + Size + @"\s*\((\d{1,3})%\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );

        private long firstMeterBytes;
        private DateTime firstMeterUtc;
        private DateTime lastMeterUtc;

        public SteamPipeUploadStats(DateTime startedUtc) => StartedUtc = startedUtc;

        public DateTime StartedUtc { get; }
        public DateTime? FinishedUtc { get; private set; }
        public int? ContentFiles { get; private set; }
        public long? ContentBytes { get; private set; }
        public int? NewChunks { get; private set; }
        public int? ReusedChunks { get; private set; }
        public int? FilesAdded { get; private set; }
        public long? BytesAdded { get; private set; }
        public int? FilesChanged { get; private set; }
        public long? BytesChanged { get; private set; }
        public int? FilesRemoved { get; private set; }
        public long? BytesRemoved { get; private set; }
        public int? MissingChunks { get; private set; }
        public int? ChunksUploaded { get; private set; }
        public string ManifestId { get; private set; }
        public string BuildId { get; private set; }
        public long? UploadedBytes { get; private set; }
        public float? UploadedFraction { get; private set; }
        public int ChunkRetries { get; private set; }
        public int? LastRetryHttpStatus { get; private set; }

        public long? EstimatedUploadBytes =>
            UploadedBytes.HasValue && UploadedFraction is > 0.01f
                ? (long)(UploadedBytes.Value / UploadedFraction.Value)
                : null;

        public double? BytesPerSecond
        {
            get
            {
                if (!UploadedBytes.HasValue)
                    return null;

                double seconds = (lastMeterUtc - firstMeterUtc).TotalSeconds;
                return seconds >= 1d ? (UploadedBytes.Value - firstMeterBytes) / seconds : null;
            }
        }

        public void MarkFinished(DateTime nowUtc) => FinishedUtc ??= nowUtc;

        public SteamPipeDepotLogLineKind ApplyDepotLogLine(string line)
        {
            Match match = ChunkRetryPattern.Match(line);
            if (match.Success)
            {
                ChunkRetries++;
                LastRetryHttpStatus = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                return SteamPipeDepotLogLineKind.ChunkRetry;
            }

            match = ContentPattern.Match(line);
            if (match.Success)
            {
                ContentFiles = ParseInt(match.Groups[1]);
                ContentBytes = ParseSize(match.Groups[2], match.Groups[3]);
                return SteamPipeDepotLogLineKind.Milestone;
            }

            match = NewChunksPattern.Match(line);
            if (match.Success)
            {
                NewChunks = ParseInt(match.Groups[1]);
                ReusedChunks = ParseInt(match.Groups[2]);
                return SteamPipeDepotLogLineKind.Milestone;
            }

            match = SummaryPattern.Match(line);
            if (match.Success)
            {
                FilesAdded = ParseInt(match.Groups[1]);
                BytesAdded = ParseSize(match.Groups[2], match.Groups[3]);
                FilesChanged = ParseInt(match.Groups[4]);
                BytesChanged = ParseSize(match.Groups[5], match.Groups[6]);
                FilesRemoved = ParseInt(match.Groups[7]);
                BytesRemoved = ParseSize(match.Groups[8], match.Groups[9]);
                return SteamPipeDepotLogLineKind.Milestone;
            }

            match = MissingChunksPattern.Match(line);
            if (match.Success)
            {
                MissingChunks ??= ParseInt(match.Groups[2]);
                return SteamPipeDepotLogLineKind.Milestone;
            }

            match = ManifestPattern.Match(line);
            if (match.Success)
            {
                ManifestId = match.Groups[1].Value;
                ChunksUploaded = ParseInt(match.Groups[2]);
                return SteamPipeDepotLogLineKind.Milestone;
            }

            return SteamPipeDepotLogLineKind.Detail;
        }

        public void ApplyConsoleLine(string line)
        {
            Match match = BuildIdPattern.Match(line);
            if (match.Success)
                BuildId = match.Groups[1].Value;
        }

        public bool ApplyUploadMeter(string line, DateTime nowUtc)
        {
            Match match = UploadMeterPattern.Match(line);
            if (!match.Success)
                return false;

            long bytes = ParseSize(match.Groups[1], match.Groups[2]);
            if (!UploadedBytes.HasValue)
            {
                firstMeterBytes = bytes;
                firstMeterUtc = nowUtc;
            }

            UploadedBytes = bytes;
            UploadedFraction = ParseInt(match.Groups[3]) / 100f;
            lastMeterUtc = nowUtc;
            return true;
        }

        private static int ParseInt(Group group) => int.Parse(group.Value, CultureInfo.InvariantCulture);

        private static long ParseSize(Group number, Group unit)
        {
            double value = double.Parse(number.Value, CultureInfo.InvariantCulture);
            double multiplier = unit.Value.ToUpperInvariant() switch
            {
                "KB" => 1024d,
                "MB" => 1024d * 1024d,
                "GB" => 1024d * 1024d * 1024d,
                "TB" => 1024d * 1024d * 1024d * 1024d,
                _ => 1d,
            };
            return (long)Math.Round(value * multiplier);
        }
    }
}
