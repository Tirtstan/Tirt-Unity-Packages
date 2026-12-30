using System;
using System.Collections.Generic;
using System.IO;
using ImGuiNET;
using UnityEngine.SceneManagement;

namespace Tirt.DebugPanel
{
    /// <summary>Generic runtime scene switcher built from <see cref="SceneManager.sceneCountInBuildSettings"/>.</summary>
    [DebugDrawer("Tools", Order = 20, Description = "Load any build scene or custom scene name.")]
    public sealed class BuiltInSceneSwitcherDrawer : IDebugDrawer
    {
        public string DebugTabName => "Scenes";

        private readonly Action<string> sceneLoader;
        private string[] buildScenes;
        private int selectedIndex;
        private string customSceneName = string.Empty;

        public BuiltInSceneSwitcherDrawer(Action<string> customSceneLoader = null)
        {
            sceneLoader = customSceneLoader;
        }

        public void DrawDebugImGui()
        {
            EnsureSceneList();

            DebugPanelUi.Section("Build Scenes");
            ImGui.Text($"Active Scene: {SceneManager.GetActiveScene().name}");

            if (buildScenes.Length == 0)
            {
                ImGui.TextDisabled("No scenes registered in Build Settings.");
            }
            else
            {
                if (selectedIndex >= buildScenes.Length)
                    selectedIndex = 0;

                ImGui.SetNextItemWidth(240f);
                DebugPanelUi.Combo("Scene", ref selectedIndex, buildScenes);

                if (DebugPanelUi.PrimaryButton("Load Selected"))
                    Load(buildScenes[selectedIndex]);

                ImGui.SameLine();
                if (ImGui.Button("Reload Active"))
                    Load(SceneManager.GetActiveScene().name);
            }

            DebugPanelUi.Section("Custom Scene");
            ImGui.SetNextItemWidth(240f);
            ImGui.InputTextWithHint("##CustomScene", "Exact scene name...", ref customSceneName, 128);
            if (DebugPanelUi.PrimaryButton("Load Custom", !string.IsNullOrWhiteSpace(customSceneName)))
                Load(customSceneName.Trim());
        }

        private void Load(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
                return;

            if (sceneLoader != null)
                sceneLoader(sceneName);
            else
                SceneManager.LoadScene(sceneName);
        }

        private void EnsureSceneList()
        {
            if (buildScenes != null)
                return;

            int count = SceneManager.sceneCountInBuildSettings;
            var names = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (!string.IsNullOrEmpty(path))
                    names.Add(Path.GetFileNameWithoutExtension(path));
            }

            buildScenes = names.ToArray();
        }
    }
}
