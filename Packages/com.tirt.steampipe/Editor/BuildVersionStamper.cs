using System;
using System.IO;
using Tirt.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Tirt.SteamPipe
{
    /// <summary>
    /// Temporarily stamps <see cref="PlayerSettings.bundleVersion"/> during a build session and always restores the
    /// clean base version afterward (and across domain reloads / crashes). Keys are namespaced per project GUID.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class BuildVersionStamper
    {
        private const string FallbackVersion = "0.0.0";
        private static readonly TimeSpan BuildMetadataCacheLifetime = TimeSpan.FromSeconds(5);

        private static int sessionDepth;
        private static string savedBundleVersion;
        private static string cachedBuildMetadata;
        private static DateTime cachedBuildMetadataUtc;
        private static string cachedRepoRoot;

        private static string SavedBundleVersionPrefKey =>
            $"Tirt.SteamPipe.{PlayerSettings.productGUID}.BuildVersionStamper.SavedBundleVersion";

        public static bool IsSessionActive => sessionDepth > 0;

        public static void BeginSession(string stampedFullVersion, string label = null)
        {
            if (sessionDepth == 0)
            {
                InvalidateBuildMetadataCache();
                savedBundleVersion = ResolveCleanRestoreVersion();
                EditorPrefs.SetString(SavedBundleVersionPrefKey, savedBundleVersion);

                string fullVersion = string.IsNullOrWhiteSpace(stampedFullVersion)
                    ? ComputePreviewVersion()
                    : stampedFullVersion.Trim();
                PlayerSettings.bundleVersion = fullVersion;

                string targetSuffix = string.IsNullOrWhiteSpace(label) ? string.Empty : $" for \"{label}\"";
                Debug.Log(
                    $"[BuildVersionStamper] Stamped bundleVersion=\"{fullVersion}\" (base \"{savedBundleVersion}\"){targetSuffix}."
                );
            }

            sessionDepth++;
        }

        public static void EndSession()
        {
            if (sessionDepth <= 0)
                return;

            sessionDepth--;
            if (sessionDepth > 0)
                return;

            RestoreSavedBundleVersion();
            InvalidateBuildMetadataCache();
        }

        public static void ForceRestore()
        {
            sessionDepth = 0;
            RestoreSavedBundleVersion();
            InvalidateBuildMetadataCache();
        }

        public static void InvalidateBuildMetadataCache() => cachedBuildMetadata = null;

        public static void EnsureProjectBundleVersionIsClean()
        {
            if (IsSessionActive)
                return;

            if (EditorPrefs.HasKey(SavedBundleVersionPrefKey))
            {
                ForceRestore();
                return;
            }

            string current = PlayerSettings.bundleVersion;
            string clean = BuildVersionUtility.GetCleanBaseVersion(current);
            if (string.IsNullOrWhiteSpace(current) || current == clean)
                return;

            PlayerSettings.bundleVersion = clean;
            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildVersionStamper] Cleaned leftover stamped bundleVersion \"{current}\" → \"{clean}\".");
        }

        public static string ReadBaseVersion()
        {
            string rawBundleVersion = GetRawStoredBundleVersion();
            return NormalizeBaseVersion(BuildVersionUtility.GetCleanBaseVersion(rawBundleVersion));
        }

        public static string DescribeBaseVersionSource()
        {
            BuildProfile unityProfile = BuildProfile.GetActiveBuildProfile();
            return unityProfile != null
                ? BuildProfileEditorUtility.DescribeBundleVersionSource(unityProfile)
                : "Project Settings";
        }

        public static string ComputePreviewVersion(string extraSuffix = null)
        {
            string version = ReadBaseVersion();
            if (!string.IsNullOrWhiteSpace(extraSuffix))
                version += extraSuffix;

            version += GetDevelopmentSuffix();
            string metadata = GetGitShortCommitHash();
            if (!string.IsNullOrEmpty(metadata))
                version += "+" + metadata;

            return version;
        }

        public static string GetDevelopmentSuffix()
        {
            BuildProfile unityProfile = BuildProfile.GetActiveBuildProfile();
            if (unityProfile == null)
                return string.Empty;

            return BuildProfileEditorUtility.IsDevelopmentBuild(unityProfile) ? "-dev" : string.Empty;
        }

        public static string GetGitShortCommitHash()
        {
            if (cachedBuildMetadata != null && DateTime.UtcNow - cachedBuildMetadataUtc < BuildMetadataCacheLifetime)
                return cachedBuildMetadata;

            string hash = RunGit("rev-parse --short=8 HEAD");
            cachedBuildMetadata = string.IsNullOrEmpty(hash) ? string.Empty : hash;
            cachedBuildMetadataUtc = DateTime.UtcNow;
            return cachedBuildMetadata;
        }

        private static void RestoreSavedBundleVersion()
        {
            string restoreVersion = savedBundleVersion;
            if (string.IsNullOrEmpty(restoreVersion) && EditorPrefs.HasKey(SavedBundleVersionPrefKey))
                restoreVersion = EditorPrefs.GetString(SavedBundleVersionPrefKey);

            EditorPrefs.DeleteKey(SavedBundleVersionPrefKey);
            savedBundleVersion = null;

            if (string.IsNullOrEmpty(restoreVersion))
                return;

            string clean = BuildVersionUtility.GetCleanBaseVersion(restoreVersion);
            if (PlayerSettings.bundleVersion != clean)
            {
                PlayerSettings.bundleVersion = clean;
                AssetDatabase.SaveAssets();
                Debug.Log($"[BuildVersionStamper] Restored bundleVersion to \"{clean}\".");
            }
        }

        private static string ResolveCleanRestoreVersion()
        {
            string raw =
                sessionDepth > 0 && savedBundleVersion != null ? savedBundleVersion : PlayerSettings.bundleVersion;
            return NormalizeBaseVersion(BuildVersionUtility.GetCleanBaseVersion(raw));
        }

        private static string GetRawStoredBundleVersion()
        {
            string fallback =
                sessionDepth > 0 && savedBundleVersion != null ? savedBundleVersion : PlayerSettings.bundleVersion;

            BuildProfile unityProfile = BuildProfile.GetActiveBuildProfile();
            return unityProfile != null
                ? BuildProfileEditorUtility.GetResolvedBundleVersion(unityProfile, fallback)
                : fallback;
        }

        private static string NormalizeBaseVersion(string baseVersion) =>
            string.IsNullOrWhiteSpace(baseVersion) ? FallbackVersion : baseVersion.Trim();

        private static string RunGit(string arguments)
        {
            string repoRoot = FindRepoRoot();
            if (string.IsNullOrEmpty(repoRoot))
                return string.Empty;

            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = arguments,
                    WorkingDirectory = repoRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                using var process = System.Diagnostics.Process.Start(psi);
                if (process == null)
                    return string.Empty;

                string output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit(5000);
                return process.ExitCode == 0 ? output : string.Empty;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BuildVersionStamper] git command failed: {e.Message}");
                return string.Empty;
            }
        }

        private static string FindRepoRoot()
        {
            if (cachedRepoRoot != null)
                return cachedRepoRoot;

            string directory = Directory.GetParent(Application.dataPath)?.FullName;
            while (!string.IsNullOrEmpty(directory))
            {
                if (Directory.Exists(Path.Combine(directory, ".git")) || File.Exists(Path.Combine(directory, ".git")))
                {
                    cachedRepoRoot = directory;
                    return cachedRepoRoot;
                }

                string parent = Directory.GetParent(directory)?.FullName;
                if (parent == directory)
                    break;

                directory = parent;
            }

            cachedRepoRoot = string.Empty;
            return cachedRepoRoot;
        }
    }

    [InitializeOnLoad]
    internal static class BuildVersionSessionCleanup
    {
        static BuildVersionSessionCleanup()
        {
            AssemblyReloadEvents.beforeAssemblyReload += BuildVersionStamper.ForceRestore;
            EditorApplication.delayCall += BuildVersionStamper.EnsureProjectBundleVersionIsClean;
        }
    }
}
