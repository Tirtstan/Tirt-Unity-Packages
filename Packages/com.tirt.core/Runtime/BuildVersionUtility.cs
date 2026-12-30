using System;
using System.Collections.Generic;

namespace Tirt.Core
{
    /// <summary>Shared version parsing helpers for editor stamping and runtime compatibility checks.</summary>
    public static class BuildVersionUtility
    {
        private const string FallbackVersion = "0.0.0";

        private static readonly string[] DefaultDistributionSuffixes =
        {
            "-playtest",
            "-nextfest",
            "-arcade",
            "-demo",
            "-web",
            "-dev",
        };

        /// <summary>Strips git build metadata (<c>+SHORT_HASH</c>) from a version string.</summary>
        public static string StripBuildMetadata(string version)
        {
            if (string.IsNullOrWhiteSpace(version))
                return string.Empty;

            int metadataIndex = version.IndexOf('+');
            return metadataIndex >= 0 ? version[..metadataIndex] : version;
        }

        /// <summary>
        /// Returns the semver base (<c>MAJOR.MINOR.PATCH</c>) from a decorated version string, removing build
        /// metadata and any matching trailing distribution suffixes.
        /// </summary>
        public static string GetCleanBaseVersion(string version, IReadOnlyList<string> distributionSuffixes = null)
        {
            if (string.IsNullOrWhiteSpace(version))
                return FallbackVersion;

            IReadOnlyList<string> suffixes = distributionSuffixes ?? DefaultDistributionSuffixes;
            string stripped = StripBuildMetadata(version.Trim());

            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < suffixes.Count; i++)
                {
                    string suffix = suffixes[i];
                    if (string.IsNullOrEmpty(suffix) || !stripped.EndsWith(suffix, StringComparison.Ordinal))
                        continue;

                    stripped = stripped[..^suffix.Length];
                    changed = true;
                    break;
                }
            } while (changed);

            return string.IsNullOrWhiteSpace(stripped) ? FallbackVersion : stripped;
        }

        /// <summary>Compatibility key derived from a stamped <c>Application.version</c> without build metadata.</summary>
        public static string GetCompatibilityVersionKey(string applicationVersion) =>
            StripBuildMetadata(applicationVersion);
    }
}
