using System;
using System.Collections.Generic;
using System.IO;

namespace Tirt.SteamPipe
{
    /// <summary>
    /// Pre-upload Steam build cleanup. Removes Burst <c>DoNotShip</c> folders and stray root <c>.ini</c> files
    /// from the local player output so SteamCMD never distributes them.
    /// </summary>
    public static class SteamPipeContentSanitizer
    {
        public const string DoNotShipMarker = "DoNotShip";
        public const string IniSearchPattern = "*.ini";

        public static SteamPipeSanitizeScan Scan(string contentRoot)
        {
            var doNotShipDirs = new List<string>();
            var iniFiles = new List<string>();

            if (string.IsNullOrWhiteSpace(contentRoot) || !Directory.Exists(contentRoot))
                return new SteamPipeSanitizeScan(doNotShipDirs, iniFiles);

            foreach (string directory in Directory.GetDirectories(contentRoot, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(directory);
                if (name.IndexOf(DoNotShipMarker, StringComparison.OrdinalIgnoreCase) >= 0)
                    doNotShipDirs.Add(directory);
            }

            foreach (string file in Directory.GetFiles(contentRoot, IniSearchPattern, SearchOption.TopDirectoryOnly))
                iniFiles.Add(file);

            doNotShipDirs.Sort(StringComparer.OrdinalIgnoreCase);
            iniFiles.Sort(StringComparer.OrdinalIgnoreCase);

            return new SteamPipeSanitizeScan(doNotShipDirs, iniFiles);
        }

        public static SteamPipeSanitizeResult Sanitize(string contentRoot)
        {
            var removedDirectories = new List<string>();
            var removedFiles = new List<string>();
            var failures = new List<string>();

            if (string.IsNullOrWhiteSpace(contentRoot))
            {
                failures.Add("Content root is empty, so pre-upload cleanup was skipped.");
                return new SteamPipeSanitizeResult(removedDirectories, removedFiles, failures);
            }

            if (!Directory.Exists(contentRoot))
            {
                failures.Add($"Content root was not found at \"{contentRoot}\", so pre-upload cleanup was skipped.");
                return new SteamPipeSanitizeResult(removedDirectories, removedFiles, failures);
            }

            SteamPipeSanitizeScan scan = Scan(contentRoot);

            scan.DoNotShipDirectories.Sort((a, b) => b.Length.CompareTo(a.Length));
            foreach (string directory in scan.DoNotShipDirectories)
            {
                if (!Directory.Exists(directory))
                    continue;

                try
                {
                    Directory.Delete(directory, recursive: true);
                    removedDirectories.Add(directory);
                }
                catch (Exception e)
                {
                    failures.Add($"Could not remove DoNotShip folder \"{directory}\": {e.Message}");
                }
            }

            foreach (string file in scan.IniFiles)
            {
                if (!File.Exists(file))
                    continue;

                try
                {
                    File.Delete(file);
                    removedFiles.Add(file);
                }
                catch (Exception e)
                {
                    failures.Add($"Could not remove .ini file \"{file}\": {e.Message}");
                }
            }

            removedDirectories.Sort(StringComparer.OrdinalIgnoreCase);
            removedFiles.Sort(StringComparer.OrdinalIgnoreCase);

            return new SteamPipeSanitizeResult(removedDirectories, removedFiles, failures);
        }
    }

    public readonly struct SteamPipeSanitizeScan
    {
        public List<string> DoNotShipDirectories { get; }
        public List<string> IniFiles { get; }

        public SteamPipeSanitizeScan(List<string> doNotShipDirectories, List<string> iniFiles)
        {
            DoNotShipDirectories = doNotShipDirectories ?? new List<string>();
            IniFiles = iniFiles ?? new List<string>();
        }

        public int TotalCount => DoNotShipDirectories.Count + IniFiles.Count;
        public bool HasWork => TotalCount > 0;
    }

    public readonly struct SteamPipeSanitizeResult
    {
        public List<string> RemovedDirectories { get; }
        public List<string> RemovedFiles { get; }
        public List<string> Failures { get; }

        public SteamPipeSanitizeResult(
            List<string> removedDirectories,
            List<string> removedFiles,
            List<string> failures
        )
        {
            RemovedDirectories = removedDirectories ?? new List<string>();
            RemovedFiles = removedFiles ?? new List<string>();
            Failures = failures ?? new List<string>();
        }

        public bool Succeeded => Failures.Count == 0;
        public int RemovedCount => RemovedDirectories.Count + RemovedFiles.Count;
    }
}
