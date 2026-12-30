using System;
using System.Collections.Generic;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Tirt.HierarchyTools
{
    [NoAutoStaticsCleanup]
    public sealed class HierarchySceneSwitcherPopup : EditorWindow
    {
        public const string StyleSheetPath = "Packages/com.tirt.hierarchy-tools/Editor/HierarchySceneSwitcher.uss";

        private const string SettingsPath = "UserSettings/TirtHierarchySceneSwitcher.json";
        private const string ProjectScenesPrefix = "Assets/Scenes/";
        private const float PopupWidth = 340f;
        private const float PopupHeight = 430f;

        [Serializable]
        private sealed class FavoritesData
        {
            public List<string> favoriteGuids = new();
        }

        private readonly struct SceneEntry
        {
            public readonly string Guid;
            public readonly string Path;
            public readonly string Name;
            public readonly string Subfolder;
            public readonly bool IsBuildScene;
            public readonly bool IsProjectScene;

            public SceneEntry(
                string guid,
                string path,
                string name,
                string subfolder,
                bool isBuildScene,
                bool isProjectScene
            )
            {
                Guid = guid;
                Path = path;
                Name = name;
                Subfolder = subfolder;
                IsBuildScene = isBuildScene;
                IsProjectScene = isProjectScene;
            }
        }

        private readonly List<SceneEntry> allScenes = new();
        private readonly HashSet<string> favoriteGuids = new(StringComparer.Ordinal);
        private readonly List<string> favoriteOrder = new();
        private readonly HashSet<string> openScenePaths = new(StringComparer.OrdinalIgnoreCase);

        private ToolbarSearchField searchField;
        private Toggle demosToggle;
        private ScrollView listContainer;
        private Label footerLabel;

        private string searchQuery = string.Empty;
        private string firstVisibleScenePath;
        private bool showDemoScenes;

        public static void Show(Rect activatorScreenRect)
        {
            var popup = CreateInstance<HierarchySceneSwitcherPopup>();
            popup.LoadFavorites();
            popup.CollectScenes();
            popup.ShowAsDropDown(activatorScreenRect, new Vector2(PopupWidth, PopupHeight));
        }

        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.AddToClassList("qss-root");
            if (!EditorGUIUtility.isProSkin)
                root.AddToClassList("qss-light");

            StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (styleSheet != null)
                root.styleSheets.Add(styleSheet);

            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);

            var header = new VisualElement();
            header.AddToClassList("qss-header");

            searchField = new ToolbarSearchField();
            searchField.AddToClassList("qss-search");
            searchField.RegisterValueChangedCallback(evt =>
            {
                searchQuery = evt.newValue != null ? evt.newValue.Trim() : string.Empty;
                RebuildList();
            });
            header.Add(searchField);

            demosToggle = new Toggle("Demos")
            {
                value = showDemoScenes,
                tooltip = "Include sample and package scenes outside Assets/Scenes/",
            };
            demosToggle.AddToClassList("qss-demos-toggle");
            demosToggle.RegisterValueChangedCallback(evt =>
            {
                showDemoScenes = evt.newValue;
                RebuildList();
            });
            header.Add(demosToggle);
            root.Add(header);

            if (EditorApplication.isPlaying)
            {
                var banner = new Label("Play Mode active — scene opening is paused (favorites & ping still work).");
                banner.AddToClassList("qss-playmode-banner");
                root.Add(banner);
            }

            listContainer = new ScrollView(ScrollViewMode.Vertical);
            listContainer.AddToClassList("qss-list");
            root.Add(listContainer);

            var footer = new VisualElement();
            footer.AddToClassList("qss-footer");
            footerLabel = new Label();
            footerLabel.AddToClassList("qss-footer-label");
            footer.Add(footerLabel);
            root.Add(footer);

            RebuildList();
            EditorApplication.delayCall += FocusSearchField;
        }

        private void FocusSearchField()
        {
            if (searchField != null)
                searchField.Focus();
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                Close();
                return;
            }

            if (
                (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                && !string.IsNullOrEmpty(firstVisibleScenePath)
                && !EditorApplication.isPlaying
            )
            {
                evt.StopPropagation();
                OpenSceneSingle(firstVisibleScenePath);
            }
        }

        private void CollectScenes()
        {
            allScenes.Clear();
            openScenePaths.Clear();

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded.IsValid() && !string.IsNullOrEmpty(loaded.path))
                    openScenePaths.Add(loaded.path);
            }

            var buildScenePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            EditorBuildSettingsScene[] activeBuildScenes = GetActiveBuildScenes();
            for (int i = 0; i < activeBuildScenes.Length; i++)
            {
                EditorBuildSettingsScene buildScene = activeBuildScenes[i];
                if (buildScene != null && buildScene.enabled && !string.IsNullOrEmpty(buildScene.path))
                    buildScenePaths.Add(buildScene.path);
            }

            string[] guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string guid = guids[i];
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                    continue;

                string name = Path.GetFileNameWithoutExtension(path);
                bool isProjectScene = path.StartsWith(ProjectScenesPrefix, StringComparison.OrdinalIgnoreCase);
                string subfolder = ComputeSubfolder(path, isProjectScene);
                bool isBuildScene = buildScenePaths.Contains(path);

                allScenes.Add(new SceneEntry(guid, path, name, subfolder, isBuildScene, isProjectScene));
            }

            allScenes.Sort(
                (a, b) =>
                {
                    int folderCompare = string.Compare(a.Subfolder, b.Subfolder, StringComparison.OrdinalIgnoreCase);
                    if (folderCompare != 0)
                        return folderCompare;

                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                }
            );
        }

        private static EditorBuildSettingsScene[] GetActiveBuildScenes()
        {
            BuildProfile activeProfile = BuildProfile.GetActiveBuildProfile();
            if (activeProfile != null && activeProfile.overrideGlobalScenes && activeProfile.scenes != null)
                return activeProfile.scenes;

            return EditorBuildSettings.scenes;
        }

        private static string ComputeSubfolder(string assetPath, bool isProjectScene)
        {
            string dir = Path.GetDirectoryName(assetPath)?.Replace('\\', '/') ?? string.Empty;
            if (isProjectScene)
            {
                if (string.Equals(dir, "Assets/Scenes", StringComparison.OrdinalIgnoreCase))
                    return string.Empty;

                return dir.Length > ProjectScenesPrefix.Length
                    ? dir.Substring(ProjectScenesPrefix.Length)
                    : string.Empty;
            }

            return dir.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                ? dir.Substring("Assets/".Length)
                : dir;
        }

        private void RebuildList()
        {
            if (listContainer == null)
                return;

            listContainer.Clear();
            firstVisibleScenePath = null;

            bool hasSearch = !string.IsNullOrEmpty(searchQuery);
            var favoriteEntries = new List<SceneEntry>();
            var buildEntries = new List<SceneEntry>();
            var projectEntries = new List<SceneEntry>();
            var demoEntries = new List<SceneEntry>();

            var entryByGuid = new Dictionary<string, SceneEntry>(StringComparer.Ordinal);
            for (int i = 0; i < allScenes.Count; i++)
                entryByGuid[allScenes[i].Guid] = allScenes[i];

            for (int i = 0; i < favoriteOrder.Count; i++)
            {
                if (entryByGuid.TryGetValue(favoriteOrder[i], out SceneEntry fav) && MatchesSearch(fav))
                    favoriteEntries.Add(fav);
            }

            for (int i = 0; i < allScenes.Count; i++)
            {
                SceneEntry entry = allScenes[i];
                if (favoriteGuids.Contains(entry.Guid))
                    continue;

                if (!MatchesSearch(entry))
                    continue;

                if (entry.IsBuildScene)
                    buildEntries.Add(entry);
                else if (entry.IsProjectScene)
                    projectEntries.Add(entry);
                else if (showDemoScenes || hasSearch)
                    demoEntries.Add(entry);
            }

            int totalShown = favoriteEntries.Count + buildEntries.Count + projectEntries.Count + demoEntries.Count;

            if (favoriteEntries.Count > 0)
                AddSection("Favorites", favoriteEntries);

            if (buildEntries.Count > 0)
                AddSection("Build Scenes", buildEntries);

            if (projectEntries.Count > 0)
                AddSection("Project Scenes", projectEntries);

            if (demoEntries.Count > 0)
                AddSection("Other / Sample Scenes", demoEntries);

            if (totalShown == 0)
            {
                var emptyLabel = new Label(
                    hasSearch ? $"No scenes match \"{searchQuery}\"." : "No scenes found in Assets/."
                );
                emptyLabel.AddToClassList("qss-empty");
                listContainer.Add(emptyLabel);
            }

            if (footerLabel != null)
            {
                footerLabel.text =
                    $"{totalShown} scene{(totalShown == 1 ? string.Empty : "s")}  ·  ★ {favoriteOrder.Count} favorite{(favoriteOrder.Count == 1 ? string.Empty : "s")}  ·  Right-click for options";
            }
        }

        private bool MatchesSearch(SceneEntry entry)
        {
            if (string.IsNullOrEmpty(searchQuery))
                return true;

            return entry.Name.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Subfolder.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Path.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void AddSection(string title, List<SceneEntry> entries)
        {
            var header = new Label(title);
            header.AddToClassList("qss-section-header");
            listContainer.Add(header);

            for (int i = 0; i < entries.Count; i++)
            {
                SceneEntry entry = entries[i];
                if (firstVisibleScenePath == null)
                    firstVisibleScenePath = entry.Path;

                listContainer.Add(BuildSceneRow(entry));
            }
        }

        private VisualElement BuildSceneRow(SceneEntry entry)
        {
            bool isFavorite = favoriteGuids.Contains(entry.Guid);
            bool isOpen = openScenePaths.Contains(entry.Path);

            var row = new VisualElement();
            row.AddToClassList("qss-row");
            if (isOpen)
                row.AddToClassList("qss-row--open");

            var starButton = new Button(() => ToggleFavorite(entry.Guid))
            {
                text = isFavorite ? "\u2605" : "\u2606",
                tooltip = isFavorite ? "Remove from Favorites" : "Pin to Favorites",
                focusable = false,
            };
            starButton.AddToClassList("qss-star-btn");
            if (isFavorite)
                starButton.AddToClassList("qss-star-btn--active");
            row.Add(starButton);

            var openButton = new Button(() => OpenSceneSingle(entry.Path)) { tooltip = entry.Path, focusable = false };
            openButton.AddToClassList("qss-open-btn");
            openButton.SetEnabled(!EditorApplication.isPlaying);

            var textStack = new VisualElement();
            textStack.AddToClassList("qss-text-stack");

            var nameLabel = new Label(entry.Name);
            nameLabel.AddToClassList("qss-scene-name");
            textStack.Add(nameLabel);

            if (!string.IsNullOrEmpty(entry.Subfolder))
            {
                var pathLabel = new Label(entry.Subfolder);
                pathLabel.AddToClassList("qss-scene-path");
                textStack.Add(pathLabel);
            }

            openButton.Add(textStack);
            row.Add(openButton);

            if (isOpen)
            {
                var badge = new Label("Open");
                badge.AddToClassList("qss-open-badge");
                row.Add(badge);
            }

            var additiveButton = new Button(() => OpenSceneAdditive(entry.Path))
            {
                text = "+",
                tooltip = "Open scene additively",
                focusable = false,
            };
            additiveButton.AddToClassList("qss-action-btn");
            additiveButton.SetEnabled(!EditorApplication.isPlaying && !isOpen);
            row.Add(additiveButton);

            row.AddManipulator(
                new ContextualMenuManipulator(evt =>
                {
                    if (!EditorApplication.isPlaying)
                    {
                        evt.menu.AppendAction("Open Scene", _ => OpenSceneSingle(entry.Path));
                        evt.menu.AppendAction(
                            "Open Additive",
                            _ => OpenSceneAdditive(entry.Path),
                            isOpen ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal
                        );
                        evt.menu.AppendSeparator();
                    }

                    evt.menu.AppendAction(isFavorite ? "Remove from Favorites" : "Pin to Favorites", _ =>
                        ToggleFavorite(entry.Guid)
                    );
                    evt.menu.AppendAction("Ping in Project", _ => PingSceneAsset(entry.Path));
                })
            );

            return row;
        }

        private void ToggleFavorite(string guid)
        {
            if (favoriteGuids.Contains(guid))
            {
                favoriteGuids.Remove(guid);
                favoriteOrder.Remove(guid);
            }
            else
            {
                favoriteGuids.Add(guid);
                favoriteOrder.Add(guid);
            }

            SaveFavorites();
            RebuildList();
        }

        private void OpenSceneSingle(string path)
        {
            if (EditorApplication.isPlaying)
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Close();
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        private void OpenSceneAdditive(string path)
        {
            if (EditorApplication.isPlaying)
                return;

            Close();
            EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static void PingSceneAsset(string path)
        {
            SceneAsset asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (asset != null)
                EditorGUIUtility.PingObject(asset);
        }

        private void LoadFavorites()
        {
            favoriteGuids.Clear();
            favoriteOrder.Clear();

            string sourcePath =
                File.Exists(SettingsPath) ? SettingsPath
                : File.Exists("UserSettings/HierarchySceneSwitcher.json") ? "UserSettings/HierarchySceneSwitcher.json"
                : null;

            if (sourcePath != null)
            {
                try
                {
                    string json = File.ReadAllText(sourcePath);
                    FavoritesData data = JsonUtility.FromJson<FavoritesData>(json);
                    if (data != null && data.favoriteGuids != null)
                    {
                        for (int i = 0; i < data.favoriteGuids.Count; i++)
                        {
                            string guid = data.favoriteGuids[i];
                            if (
                                !string.IsNullOrEmpty(guid)
                                && !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid))
                                && favoriteGuids.Add(guid)
                            )
                            {
                                favoriteOrder.Add(guid);
                            }
                        }

                        return;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[HierarchySceneSwitcher] Failed to read {sourcePath}: {ex.Message}");
                }
            }

            // First-run seed from enabled Build Scenes so any project gets useful favorites automatically.
            EditorBuildSettingsScene[] buildScenes = GetActiveBuildScenes();
            for (int i = 0; i < buildScenes.Length; i++)
            {
                EditorBuildSettingsScene scene = buildScenes[i];
                if (scene == null || !scene.enabled || string.IsNullOrEmpty(scene.path))
                    continue;

                string guid = AssetDatabase.AssetPathToGUID(scene.path);
                if (!string.IsNullOrEmpty(guid) && favoriteGuids.Add(guid))
                    favoriteOrder.Add(guid);
            }

            SaveFavorites();
        }

        private void SaveFavorites()
        {
            try
            {
                string directory = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                var data = new FavoritesData { favoriteGuids = new List<string>(favoriteOrder) };
                File.WriteAllText(SettingsPath, JsonUtility.ToJson(data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HierarchySceneSwitcher] Failed to save {SettingsPath}: {ex.Message}");
            }
        }
    }
}
