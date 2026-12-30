using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tirt.AgentKit.Editor
{
    /// <summary>Extensibility hook allowing games to map scenes to domain buckets (e.g. main_menu, lobby, gameplay).</summary>
    public interface ISceneClassifier
    {
        string Classify(string scenePath, string sceneName);
    }

    /// <summary>Extensibility hook allowing games to contribute custom fields into an agent project context snapshot.</summary>
    public interface IProjectContextContributor
    {
        string SectionKey { get; }
        object BuildSection();
    }

    /// <summary>Shared camelCase Newtonsoft.Json serialization utilities for agent and MCP tools.</summary>
    [NoAutoStaticsCleanup]
    public static class AgentJsonUtility
    {
        public static readonly JsonSerializer CamelCaseSerializer = JsonSerializer.Create(
            new JsonSerializerSettings
            {
                ContractResolver = new CamelCasePropertyNamesContractResolver(),
                NullValueHandling = NullValueHandling.Ignore,
                DefaultValueHandling = DefaultValueHandling.Include,
            }
        );

        public static JObject ToJsonObject(object value) =>
            value == null ? new JObject() : JObject.FromObject(value, CamelCaseSerializer);
    }

    /// <summary>Reusable prefab override and missing-script inspection helpers for Editor tools and tests.</summary>
    public static class AgentPrefabAuditUtility
    {
        public sealed class PrefabAuditSummary
        {
            public string AssetPath { get; set; }
            public int MissingScriptCount { get; set; }
            public List<string> MissingScriptObjects { get; set; } = new();
        }

        public static List<PrefabAuditSummary> FindPrefabsWithMissingScripts(string searchFolder = "Assets")
        {
            var results = new List<PrefabAuditSummary>();
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { searchFolder });

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                    continue;

                var summary = new PrefabAuditSummary { AssetPath = path };
                foreach (Transform child in prefab.GetComponentsInChildren<Transform>(includeInactive: true))
                {
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject);
                    if (missing <= 0)
                        continue;

                    summary.MissingScriptCount += missing;
                    summary.MissingScriptObjects.Add(child.name);
                }

                if (summary.MissingScriptCount > 0)
                    results.Add(summary);
            }

            return results;
        }

        public static List<string> AuditPrefabInstanceOverrides(GameObject instanceRoot)
        {
            var overrides = new List<string>();
            if (instanceRoot == null || !PrefabUtility.IsPartOfPrefabInstance(instanceRoot))
                return overrides;

            PropertyModification[] mods = PrefabUtility.GetPropertyModifications(instanceRoot);
            if (mods == null)
                return overrides;

            for (int i = 0; i < mods.Length; i++)
            {
                PropertyModification mod = mods[i];
                if (mod == null || mod.propertyPath.StartsWith("m_LocalPosition", StringComparison.Ordinal))
                    continue;

                string targetName = mod.target != null ? mod.target.name : "<null>";
                overrides.Add($"{targetName}.{mod.propertyPath}={mod.value}");
            }

            return overrides;
        }

        public static string ClassifySceneByConventions(
            string scenePath,
            string sceneName,
            ISceneClassifier customClassifier = null
        )
        {
            if (customClassifier != null)
            {
                string custom = customClassifier.Classify(scenePath, sceneName);
                if (!string.IsNullOrEmpty(custom))
                    return custom;
            }

            if (ContainsToken(scenePath, sceneName, "MainMenu") || ContainsToken(scenePath, sceneName, "Main Menu"))
                return "main_menu";
            if (ContainsToken(scenePath, sceneName, "Lobby"))
                return "lobby";
            if (ContainsToken(scenePath, sceneName, "Gameplay"))
                return "gameplay";
            if (ContainsToken(scenePath, sceneName, "Trailer"))
                return "trailer";

            return "other";
        }

        public static string GetActiveScenePath()
        {
            Scene scene = SceneManager.GetActiveScene();
            return string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
        }

        private static bool ContainsToken(string path, string name, string token) =>
            (!string.IsNullOrEmpty(path) && path.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
            || (!string.IsNullOrEmpty(name) && name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
    }
}
