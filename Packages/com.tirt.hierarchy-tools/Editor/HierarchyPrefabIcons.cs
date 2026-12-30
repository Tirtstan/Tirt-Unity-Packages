using System;
using System.Collections.Generic;
using System.IO;
using Unity.Hierarchy;
using Unity.Hierarchy.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tirt.HierarchyTools
{
    [Serializable]
    public sealed class HierarchyPrefabIconSettings
    {
        public bool applyToPrefabs = true;
        public bool applyToNonPrefabs = true;
        public bool preferDistinctIcons = true;
        public bool ignoreGenericScriptIcons;
        public List<string> excludedComponents = new();
    }

    [InitializeOnLoad]
    [NoAutoStaticsCleanup]
    public static class HierarchyPrefabIcons
    {
        public const string SettingsAssetPath = "ProjectSettings/HierarchyPrefabIcons.json";

        private const string EnabledPrefKey = "Tirt.HierarchyTools.PrefabIcons.Enabled";
        private const string ToggleMenuPath = "Tools/Tirt/Hierarchy/Component Icons";
        private const string ConfigureMenuPath = "Tools/Tirt/Hierarchy/Configure Component Icon Filters...";
        private const string CustomIconClass = "tirt-prefab-custom-icon";

        private static readonly string[] DefaultExcludedComponents =
        {
            "Transform",
            "RectTransform",
            "CanvasRenderer",
            "MeshFilter",
            "NetworkObject",
        };

        private static readonly HashSet<string> GenericScriptIconNames = new(StringComparer.Ordinal)
        {
            "cs Script Icon",
            "d_cs Script Icon",
            "ScriptableObject Icon",
            "d_ScriptableObject Icon",
        };

        private static bool isEnabled;
        private static bool refreshScheduled;
        private static HierarchyPrefabIconSettings settings;
        private static readonly HashSet<string> excludedLookup = new(StringComparer.OrdinalIgnoreCase);

        public static bool IsEnabled
        {
            get => isEnabled;
            set
            {
                if (isEnabled == value)
                    return;

                isEnabled = value;
                EditorPrefs.SetBool(EnabledPrefKey, isEnabled);
                RefreshAllOpenWindows();
            }
        }

        public static HierarchyPrefabIconSettings Settings
        {
            get
            {
                if (settings == null)
                    LoadSettings();

                return settings;
            }
        }

        static HierarchyPrefabIcons()
        {
            isEnabled = EditorPrefs.GetBool(EnabledPrefKey, true);
            LoadSettings();

            HierarchyWindow.BindViewItem -= OnBindViewItem;
            HierarchyWindow.BindViewItem += OnBindViewItem;
            HierarchyWindow.UnbindViewItem -= OnUnbindViewItem;
            HierarchyWindow.UnbindViewItem += OnUnbindViewItem;

            ObjectChangeEvents.changesPublished -= OnObjectChangesPublished;
            ObjectChangeEvents.changesPublished += OnObjectChangesPublished;

            ScheduleRefresh();
        }

        [MenuItem(ToggleMenuPath, false, 200)]
        private static void ToggleEnabled() => IsEnabled = !IsEnabled;

        [MenuItem(ToggleMenuPath, true)]
        private static bool ValidateToggleEnabled()
        {
            Menu.SetChecked(ToggleMenuPath, isEnabled);
            return true;
        }

        [MenuItem(ConfigureMenuPath, false, 201)]
        private static void OpenFiltersSettings() =>
            SettingsService.OpenProjectSettings(HierarchyPrefabIconsSettingsProvider.SettingsPath);

        public static void LoadSettings()
        {
            if (File.Exists(SettingsAssetPath))
            {
                try
                {
                    string json = File.ReadAllText(SettingsAssetPath);
                    HierarchyPrefabIconSettings loaded = JsonUtility.FromJson<HierarchyPrefabIconSettings>(json);
                    if (loaded != null)
                    {
                        loaded.excludedComponents ??= new List<string>();
                        settings = loaded;
                        RebuildExcludedLookup();
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[HierarchyPrefabIcons] Failed to read {SettingsAssetPath}: {ex.Message}");
                }
            }

            settings = CreateDefaultSettings();
            RebuildExcludedLookup();
        }

        public static void SaveSettings()
        {
            if (settings == null)
                settings = CreateDefaultSettings();

            RebuildExcludedLookup();

            try
            {
                string directory = Path.GetDirectoryName(SettingsAssetPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(SettingsAssetPath, JsonUtility.ToJson(settings, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HierarchyPrefabIcons] Failed to save {SettingsAssetPath}: {ex.Message}");
            }

            RefreshAllOpenWindows();
        }

        public static void ResetToDefaults()
        {
            settings = CreateDefaultSettings();
            SaveSettings();
        }

        public static bool IsExcludedType(Type componentType)
        {
            if (settings == null)
                LoadSettings();

            for (Type type = componentType; type != null && type != typeof(Component); type = type.BaseType)
            {
                if (excludedLookup.Contains(type.Name))
                    return true;

                if (!string.IsNullOrEmpty(type.FullName) && excludedLookup.Contains(type.FullName))
                    return true;
            }

            return false;
        }

        public static void RefreshAllOpenWindows()
        {
            refreshScheduled = false;
            HierarchyWindow[] windows = Resources.FindObjectsOfTypeAll<HierarchyWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                HierarchyWindow window = windows[i];
                if (window == null || window.View == null)
                    continue;

                window.View.Query<HierarchyViewItem>().ForEach(ApplyOrReset);
            }
        }

        private static void ScheduleRefresh()
        {
            if (refreshScheduled)
                return;

            refreshScheduled = true;
            EditorApplication.delayCall += RefreshAllOpenWindows;
        }

        private static HierarchyPrefabIconSettings CreateDefaultSettings() =>
            new()
            {
                applyToPrefabs = true,
                applyToNonPrefabs = true,
                preferDistinctIcons = true,
                ignoreGenericScriptIcons = false,
                excludedComponents = new List<string>(DefaultExcludedComponents),
            };

        private static void RebuildExcludedLookup()
        {
            excludedLookup.Clear();
            if (settings == null || settings.excludedComponents == null)
                return;

            for (int i = 0; i < settings.excludedComponents.Count; i++)
            {
                string entry = settings.excludedComponents[i];
                if (!string.IsNullOrWhiteSpace(entry))
                    excludedLookup.Add(entry.Trim());
            }
        }

        private static void OnBindViewItem(HierarchyWindow window, HierarchyView view, HierarchyViewItem item) =>
            ApplyOrReset(item);

        private static void OnUnbindViewItem(HierarchyWindow window, HierarchyView view, HierarchyViewItem item) =>
            ResetIcon(item);

        private static void OnObjectChangesPublished(ref ObjectChangeEventStream stream)
        {
            if (!isEnabled)
                return;

            bool needsRefresh = false;
            for (int i = 0; i < stream.length; i++)
            {
                ObjectChangeKind kind = stream.GetEventType(i);
                if (
                    kind == ObjectChangeKind.ChangeGameObjectStructure
                    || kind == ObjectChangeKind.ChangeGameObjectStructureHierarchy
                    || kind == ObjectChangeKind.CreateGameObjectHierarchy
                    || kind == ObjectChangeKind.UpdatePrefabInstances
                )
                {
                    needsRefresh = true;
                    break;
                }
            }

            if (needsRefresh)
                ScheduleRefresh();
        }

        private static void ApplyOrReset(HierarchyViewItem item)
        {
            if (item == null || item.Icon == null)
                return;

            if (!isEnabled)
            {
                ResetIcon(item);
                return;
            }

            if (item.Handler is not HierarchyGameObjectHandler gameObjectHandler)
            {
                ResetIcon(item);
                return;
            }

            HierarchyNode node = item.Node;
            GameObject gameObject = gameObjectHandler.GetGameObject(in node);
            if (gameObject == null)
            {
                ResetIcon(item);
                return;
            }

            PrefabInstanceStatus prefabStatus = PrefabUtility.GetPrefabInstanceStatus(gameObject);
            if (prefabStatus != PrefabInstanceStatus.Connected && prefabStatus != PrefabInstanceStatus.NotAPrefab)
            {
                ResetIcon(item);
                return;
            }

            HierarchyPrefabIconSettings activeSettings = Settings;
            bool isConnectedPrefab = prefabStatus == PrefabInstanceStatus.Connected;
            if (isConnectedPrefab && !activeSettings.applyToPrefabs)
            {
                ResetIcon(item);
                return;
            }

            if (!isConnectedPrefab && !activeSettings.applyToNonPrefabs)
            {
                ResetIcon(item);
                return;
            }

            Texture2D icon = FindMainComponentIcon(gameObject, isConnectedPrefab);
            if (icon == null)
            {
                ResetIcon(item);
                return;
            }

            item.Icon.style.backgroundImage = new StyleBackground(icon);
            item.Icon.style.unityBackgroundImageTintColor = StyleKeyword.Null;
            item.Icon.AddToClassList(CustomIconClass);
        }

        private static void ResetIcon(HierarchyViewItem item)
        {
            if (item == null || item.Icon == null)
                return;

            if (!item.Icon.ClassListContains(CustomIconClass))
                return;

            item.Icon.style.backgroundImage = StyleKeyword.Null;
            item.Icon.style.unityBackgroundImageTintColor = StyleKeyword.Null;
            item.Icon.RemoveFromClassList(CustomIconClass);
        }

        private static Texture2D FindMainComponentIcon(GameObject gameObject, bool isConnectedPrefab)
        {
            HierarchyPrefabIconSettings activeSettings = Settings;
            Component[] components = gameObject.GetComponents<Component>();
            Texture2D fallbackGenericIcon = null;
            bool skippedNonTransformComponent = false;

            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null)
                    continue;

                if (IsExcludedType(component.GetType()))
                {
                    if (component is not Transform)
                        skippedNonTransformComponent = true;

                    continue;
                }

                Texture2D icon = GetComponentIcon(component);
                if (icon == null)
                    continue;

                bool isGeneric = IsGenericScriptIcon(icon);
                if (isGeneric)
                {
                    if (activeSettings.ignoreGenericScriptIcons)
                    {
                        skippedNonTransformComponent = true;
                        continue;
                    }

                    if (activeSettings.preferDistinctIcons)
                    {
                        if (fallbackGenericIcon == null)
                            fallbackGenericIcon = icon;

                        continue;
                    }
                }

                return icon;
            }

            if (fallbackGenericIcon != null)
                return fallbackGenericIcon;

            if (!isConnectedPrefab && skippedNonTransformComponent)
                return GetComponentIcon(gameObject.transform);

            return null;
        }

        private static bool IsGenericScriptIcon(Texture2D icon) =>
            icon != null && GenericScriptIconNames.Contains(icon.name);

        private static Texture2D GetComponentIcon(Component component)
        {
            Type type = component.GetType();
            GUIContent content = EditorGUIUtility.ObjectContent(component, type);
            if (content != null && content.image is Texture2D contentTexture)
                return contentTexture;

            return AssetPreview.GetMiniThumbnail(component);
        }
    }
}
