using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tirt.AgentKit.Editor
{
    public sealed class ContractValidationOptions
    {
        public bool IsReleaseBuild { get; set; }
        public string ScriptsRootDirectory { get; set; }
        public bool CheckLegacyRpcs { get; set; } = true;
        public bool CheckSilentNullFallbacks { get; set; } = true;
        public bool CheckSceneAudioMixerGroups { get; set; } = true;
        public bool CheckMissingScriptsInLoadedScenes { get; set; } = true;
        public bool CheckReleaseDebugObjects { get; set; } = true;
        public IReadOnlyList<string> DebugObjectNameTokens { get; set; } =
            new[] { "Performance Capture Runner", "DebugOnly" };
    }

    /// <summary>
    /// Reusable mechanical project contract validator for EditMode tests, MenuItem audits, and optional pre-build gates.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class ProjectContractValidator
    {
        private static readonly Regex LegacyRpcRegex = new(@"\[\s*(ServerRpc|ClientRpc)\b", RegexOptions.Compiled);

        private static readonly Regex NullFallbackCreateRegex = new(
            @"==\s*null[\s\S]{0,120}\b(ScriptableObject\.CreateInstance|AddComponent)\s*<",
            RegexOptions.Compiled
        );

        [MenuItem("Tools/Tirt/Validate Project Contracts")]
        public static void ValidateFromMenu()
        {
            List<string> issues = RunValidation(new ContractValidationOptions { IsReleaseBuild = false });
            if (issues.Count == 0)
            {
                Debug.Log("[ProjectContractValidator] All contract checks passed.");
                return;
            }

            foreach (string issue in issues)
                Debug.LogError($"[ProjectContractValidator] {issue}");
        }

        public static List<string> RunValidation(ContractValidationOptions options = null)
        {
            options ??= new ContractValidationOptions();
            var issues = new List<string>();

            if (options.CheckLegacyRpcs || options.CheckSilentNullFallbacks)
            {
                string scriptsRoot = string.IsNullOrWhiteSpace(options.ScriptsRootDirectory)
                    ? Path.Combine(Application.dataPath, "Scripts")
                    : options.ScriptsRootDirectory;
                ValidateSourceDirectory(scriptsRoot, issues, options);
            }

            ValidateLoadedScenes(issues, options);
            return issues;
        }

        public static void ValidateSourceText(
            string sourceText,
            string displayPath,
            List<string> issues,
            ContractValidationOptions options = null
        )
        {
            options ??= new ContractValidationOptions();
            if (string.IsNullOrEmpty(sourceText))
                return;

            if (options.CheckLegacyRpcs && LegacyRpcRegex.IsMatch(sourceText))
                issues.Add($"{displayPath}: uses legacy [ServerRpc]/[ClientRpc]; use [Rpc(SendTo.X)].");

            if (options.CheckSilentNullFallbacks && NullFallbackCreateRegex.IsMatch(sourceText))
                issues.Add($"{displayPath}: appears to hide a null reference behind CreateInstance/AddComponent.");
        }

        public static void ValidateSourceDirectory(
            string rootDirectory,
            List<string> issues,
            ContractValidationOptions options = null
        )
        {
            options ??= new ContractValidationOptions();
            if (string.IsNullOrEmpty(rootDirectory) || !Directory.Exists(rootDirectory))
                return;

            foreach (string file in Directory.EnumerateFiles(rootDirectory, "*.cs", SearchOption.AllDirectories))
            {
                if (file.EndsWith("ContractValidator.cs", StringComparison.OrdinalIgnoreCase))
                    continue;

                string text = File.ReadAllText(file);
                string relPath = file.StartsWith(Application.dataPath, StringComparison.OrdinalIgnoreCase)
                    ? "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/')
                    : file;
                ValidateSourceText(text, relPath, issues, options);
            }
        }

        public static void ValidateLoadedScenes(List<string> issues, ContractValidationOptions options = null)
        {
            options ??= new ContractValidationOptions();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded)
                    continue;

                foreach (GameObject root in scene.GetRootGameObjects())
                    ValidateHierarchy(root, scene.name, issues, options);
            }
        }

        public static void ValidateHierarchy(
            GameObject root,
            string scopeName,
            List<string> issues,
            ContractValidationOptions options = null
        )
        {
            options ??= new ContractValidationOptions();
            if (root == null)
                return;

            if (options.CheckSceneAudioMixerGroups)
            {
                AudioSource[] sources = root.GetComponentsInChildren<AudioSource>(includeInactive: true);
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i].outputAudioMixerGroup == null)
                    {
                        issues.Add(
                            $"Scope '{scopeName}' AudioSource '{sources[i].name}' has no AudioMixerGroup assigned."
                        );
                    }
                }
            }

            if (options.CheckMissingScriptsInLoadedScenes)
            {
                Transform[] transforms = root.GetComponentsInChildren<Transform>(includeInactive: true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transforms[i].gameObject);
                    if (missing > 0)
                    {
                        issues.Add(
                            $"Scope '{scopeName}' GameObject '{transforms[i].name}' has {missing} missing script(s)."
                        );
                    }
                }
            }

            if (options.CheckReleaseDebugObjects && options.IsReleaseBuild && options.DebugObjectNameTokens != null)
            {
                Transform[] transforms = root.GetComponentsInChildren<Transform>(includeInactive: true);
                for (int i = 0; i < transforms.Length; i++)
                {
                    string objectName = transforms[i].name;
                    for (int t = 0; t < options.DebugObjectNameTokens.Count; t++)
                    {
                        string token = options.DebugObjectNameTokens[t];
                        if (!string.IsNullOrEmpty(token) && objectName.IndexOf(token, StringComparison.Ordinal) >= 0)
                            issues.Add($"Release build scope '{scopeName}' contains debug object '{objectName}'.");
                    }
                }
            }
        }
    }
}
