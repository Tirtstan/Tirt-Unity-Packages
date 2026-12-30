using System;
using UnityEditor;

namespace Tirt.SteamPipe
{
    /// <summary>Keeps locally installed Roslyn DLLs under <c>Assets/Plugins/Roslyn</c> restricted to the Editor.</summary>
    [InitializeOnLoad]
    internal sealed class RoslynPluginImportPostprocessor : AssetPostprocessor
    {
        private const string RoslynPluginsFolder = "Assets/Plugins/Roslyn";
        private const string RoslynPluginsPrefix = RoslynPluginsFolder + "/";

        static RoslynPluginImportPostprocessor()
        {
            EditorApplication.delayCall += RestrictExistingRoslynPlugins;
        }

        private void OnPreprocessAsset()
        {
            if (assetImporter is not PluginImporter pluginImporter)
                return;

            if (!assetPath.StartsWith(RoslynPluginsPrefix, StringComparison.OrdinalIgnoreCase))
                return;

            RestrictToEditor(pluginImporter);
        }

        private static void RestrictExistingRoslynPlugins()
        {
            if (!AssetDatabase.IsValidFolder(RoslynPluginsFolder))
                return;

            string[] pluginGuids = AssetDatabase.FindAssets(string.Empty, new[] { RoslynPluginsFolder });
            bool startedBatch = false;

            try
            {
                for (int i = 0; i < pluginGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(pluginGuids[i]);
                    if (AssetImporter.GetAtPath(path) is not PluginImporter pluginImporter)
                        continue;

                    if (!pluginImporter.GetCompatibleWithAnyPlatform() && pluginImporter.GetCompatibleWithEditor())
                        continue;

                    if (!startedBatch)
                    {
                        AssetDatabase.StartAssetEditing();
                        startedBatch = true;
                    }

                    RestrictToEditor(pluginImporter);
                    pluginImporter.SaveAndReimport();
                }
            }
            finally
            {
                if (startedBatch)
                    AssetDatabase.StopAssetEditing();
            }
        }

        private static void RestrictToEditor(PluginImporter pluginImporter)
        {
            pluginImporter.SetCompatibleWithAnyPlatform(false);
            pluginImporter.SetCompatibleWithEditor(true);
        }
    }
}
