using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;

namespace Tirt.SteamPipe
{
    /// <summary>Unity 6.7 Build Profile inspection helpers shared across build windows and stampers.</summary>
    public static class BuildProfileEditorUtility
    {
        public readonly struct TargetInfo
        {
            public string Name { get; }
            public BuildTarget Target { get; }
            public BuildProfile Profile { get; }
            public string UnsupportedReason { get; }
            public bool IsUsable => Profile != null && string.IsNullOrEmpty(UnsupportedReason);

            public TargetInfo(string name, BuildTarget target, BuildProfile profile, string unsupportedReason)
            {
                Name = name;
                Target = target;
                Profile = profile;
                UnsupportedReason = unsupportedReason;
            }
        }

        public static string GetResolvedBundleVersion(BuildProfile profile, string fallbackVersion = null)
        {
            string fallback = fallbackVersion ?? PlayerSettings.bundleVersion;
            if (profile == null)
                return fallback;

            PlayerSettings settings = profile.GetComponent<PlayerSettings>();
            if (settings == null)
                return fallback;

            using var serialized = new SerializedObject(settings);
            SerializedProperty bundleVersion = serialized.FindProperty("bundleVersion");
            return bundleVersion != null && !string.IsNullOrWhiteSpace(bundleVersion.stringValue)
                ? bundleVersion.stringValue
                : fallback;
        }

        public static string DescribeBundleVersionSource(BuildProfile profile)
        {
            PlayerSettings settings = profile != null ? profile.GetComponent<PlayerSettings>() : null;
            if (settings != null && AssetDatabase.IsSubAsset(settings))
                return $"Build Profile \"{profile.name}\"";

            return "Project Settings";
        }

        public static bool IsDevelopmentBuild(BuildProfile profile)
        {
            if (profile == null)
                return false;

            using var serialized = new SerializedObject(profile);
            SerializedProperty development = serialized
                .FindProperty("m_PlatformBuildProfile")
                ?.FindPropertyRelative("m_Development");

            return development != null
                && development.propertyType == SerializedPropertyType.Boolean
                && development.boolValue;
        }

        public static BuildTarget GetBuildTarget(BuildProfile profile)
        {
            if (profile == null)
                return BuildTarget.StandaloneWindows64;

            using var serialized = new SerializedObject(profile);
            SerializedProperty buildTarget = serialized.FindProperty("m_BuildTarget");
            return buildTarget != null ? (BuildTarget)buildTarget.intValue : BuildTarget.StandaloneWindows64;
        }

        public static string[] GetScriptingDefines(BuildProfile profile) =>
            profile != null ? profile.scriptingDefines ?? Array.Empty<string>() : Array.Empty<string>();

        public static TargetInfo[] LoadAllProfileTargets()
        {
            var targets = new List<TargetInfo>();
            foreach (string guid in AssetDatabase.FindAssets("t:BuildProfile"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (!TryReadSerializedBuildTarget(path, out BuildTarget target))
                {
                    targets.Add(new TargetInfo(name, default, null, "Could not read the serialized build target."));
                    continue;
                }

                BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
                if (!BuildPipeline.IsBuildTargetSupported(group, target))
                {
                    targets.Add(
                        new TargetInfo(
                            name,
                            target,
                            null,
                            $"{target} support is not installed on this editor or operating system."
                        )
                    );
                    continue;
                }

                BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                if (!IsTargetUsable(profile, out string reason))
                    targets.Add(new TargetInfo(name, target, profile, reason));
                else
                    targets.Add(new TargetInfo(name, target, profile, string.Empty));
            }

            return targets.OrderBy(info => info.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static bool IsTargetUsable(BuildProfile profile, out string reason)
        {
            if (profile == null)
            {
                reason = "Missing Build Profile asset.";
                return false;
            }

            BuildTarget target = GetBuildTarget(profile);
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                reason = $"{target} support is not installed on this editor or operating system.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        public static bool DefinesMatch(string[] expected, string[] actual)
        {
            var expectedSet = new HashSet<string>(expected ?? Array.Empty<string>(), StringComparer.Ordinal);
            var actualSet = new HashSet<string>(actual ?? Array.Empty<string>(), StringComparer.Ordinal);
            return expectedSet.SetEquals(actualSet);
        }

        private static bool TryReadSerializedBuildTarget(string assetPath, out BuildTarget target)
        {
            target = default;
            string absolutePath = Path.GetFullPath(assetPath);
            if (!File.Exists(absolutePath))
                return false;

            foreach (string line in File.ReadLines(absolutePath))
            {
                string trimmed = line.Trim();
                if (!trimmed.StartsWith("m_BuildTarget:", StringComparison.Ordinal))
                    continue;

                string value = trimmed.Substring("m_BuildTarget:".Length).Trim();
                if (int.TryParse(value, out int serializedTarget))
                {
                    target = (BuildTarget)serializedTarget;
                    return true;
                }
            }

            return false;
        }
    }
}
