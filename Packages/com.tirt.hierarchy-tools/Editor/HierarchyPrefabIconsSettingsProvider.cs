using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tirt.HierarchyTools
{
    [NoAutoStaticsCleanup]
    internal sealed class HierarchyPrefabIconsSettingsProvider : SettingsProvider
    {
        public const string SettingsPath = "Project/Tirt/Hierarchy Icons";

        private static readonly string[] QuickSuggestions =
        {
            "CanvasRenderer",
            "CanvasScaler",
            "GraphicRaycaster",
            "MeshFilter",
            "NetworkObject",
            "AudioListener",
            "UniversalAdditionalCameraData",
            "Collider",
            "Rigidbody",
        };

        private VisualElement excludedListContainer;
        private TextField addField;

        private HierarchyPrefabIconsSettingsProvider()
            : base(SettingsPath, SettingsScope.Project)
        {
            label = "Hierarchy Icons";
            keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Hierarchy",
                "Prefab",
                "Icon",
                "Filter",
                "Exclude",
                "CanvasRenderer",
                "Component",
            };
        }

        [SettingsProvider]
        public static SettingsProvider CreateProvider() => new HierarchyPrefabIconsSettingsProvider();

        public override void OnActivate(string searchContext, VisualElement rootElement)
        {
            rootElement.style.paddingTop = 10f;
            rootElement.style.paddingBottom = 12f;
            rootElement.style.paddingLeft = 12f;
            rootElement.style.paddingRight = 12f;

            var title = new Label("Hierarchy V2 Component Icons");
            title.style.fontSize = 18f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 4f;
            rootElement.Add(title);

            var subtitle = new Label(
                "Choose which components are skipped when resolving the main component icon in Hierarchy V2 "
                    + "(for connected prefab instances, normal scene objects, and Prefab Stage). "
                    + "Matches by component type name, full type name, or base class (e.g. excluding Collider skips all colliders)."
            );
            subtitle.style.whiteSpace = WhiteSpace.Normal;
            subtitle.style.marginBottom = 12f;
            subtitle.style.opacity = 0.78f;
            rootElement.Add(subtitle);

            HierarchyPrefabIconSettings settings = HierarchyPrefabIcons.Settings;

            var enabledToggle = new Toggle("Enable Component Icons") { value = HierarchyPrefabIcons.IsEnabled };
            enabledToggle.RegisterValueChangedCallback(evt => HierarchyPrefabIcons.IsEnabled = evt.newValue);
            rootElement.Add(enabledToggle);

            var applyPrefabsToggle = new Toggle("Apply to Connected Prefab Instances")
            {
                value = settings.applyToPrefabs,
                tooltip = "Replace the generic prefab cube with the prefab's filtered main component icon.",
            };
            applyPrefabsToggle.RegisterValueChangedCallback(evt =>
            {
                settings.applyToPrefabs = evt.newValue;
                HierarchyPrefabIcons.SaveSettings();
            });
            rootElement.Add(applyPrefabsToggle);

            var applyNonPrefabsToggle = new Toggle("Apply to Normal Objects & Prefab Stage")
            {
                value = settings.applyToNonPrefabs,
                tooltip =
                    "Apply the same component filters to non-prefab GameObjects and children inside Prefab Stage.",
            };
            applyNonPrefabsToggle.RegisterValueChangedCallback(evt =>
            {
                settings.applyToNonPrefabs = evt.newValue;
                HierarchyPrefabIcons.SaveSettings();
            });
            rootElement.Add(applyNonPrefabsToggle);

            var preferDistinctToggle = new Toggle("Prefer Distinct Icons Over Generic Scripts")
            {
                value = settings.preferDistinctIcons,
                tooltip =
                    "If the first component uses Unity's generic C# script icon, keep scanning for a component with a distinct icon.",
            };
            preferDistinctToggle.RegisterValueChangedCallback(evt =>
            {
                settings.preferDistinctIcons = evt.newValue;
                HierarchyPrefabIcons.SaveSettings();
            });
            rootElement.Add(preferDistinctToggle);

            var ignoreGenericToggle = new Toggle("Ignore Generic C# Script Icons (Keep Prefab Cube)")
            {
                value = settings.ignoreGenericScriptIcons,
                tooltip =
                    "Skip components that only have Unity's generic C# script icon so script-only prefabs keep the default blue prefab cube.",
            };
            ignoreGenericToggle.RegisterValueChangedCallback(evt =>
            {
                settings.ignoreGenericScriptIcons = evt.newValue;
                HierarchyPrefabIcons.SaveSettings();
            });
            rootElement.Add(ignoreGenericToggle);

            var sectionTitle = new Label("Excluded Component Types");
            sectionTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            sectionTitle.style.marginTop = 14f;
            sectionTitle.style.marginBottom = 6f;
            rootElement.Add(sectionTitle);

            var addRow = new VisualElement();
            addRow.style.flexDirection = FlexDirection.Row;
            addRow.style.alignItems = Align.Center;
            addRow.style.marginBottom = 6f;

            addField = new TextField { value = string.Empty };
            addField.style.flexGrow = 1f;
            addField.style.marginLeft = 0f;
            addField.style.marginRight = 4f;
            addField.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                {
                    evt.StopPropagation();
                    AddExcludedType(addField.value);
                }
            });
            addRow.Add(addField);

            var addButton = new Button(() => AddExcludedType(addField.value)) { text = "Add" };
            addButton.style.minWidth = 60f;
            addRow.Add(addButton);

            var pickButton = new Button(ShowComponentPickerMenu)
            {
                text = "Pick Component\u25BE",
                tooltip = "Toggle loaded Component types in the project",
            };
            addRow.Add(pickButton);
            rootElement.Add(addRow);

            var suggestionsRow = new VisualElement();
            suggestionsRow.style.flexDirection = FlexDirection.Row;
            suggestionsRow.style.flexWrap = Wrap.Wrap;
            suggestionsRow.style.alignItems = Align.Center;
            suggestionsRow.style.marginBottom = 8f;

            var suggestionsLabel = new Label("Quick add:");
            suggestionsLabel.style.fontSize = 11f;
            suggestionsLabel.style.opacity = 0.72f;
            suggestionsLabel.style.marginRight = 6f;
            suggestionsRow.Add(suggestionsLabel);

            for (int i = 0; i < QuickSuggestions.Length; i++)
            {
                string typeName = QuickSuggestions[i];
                var chip = new Button(() => AddExcludedType(typeName)) { text = $"+ {typeName}" };
                chip.style.fontSize = 10f;
                chip.style.height = 18f;
                chip.style.paddingLeft = 6f;
                chip.style.paddingRight = 6f;
                chip.style.marginRight = 4f;
                chip.style.marginBottom = 4f;
                suggestionsRow.Add(chip);
            }

            rootElement.Add(suggestionsRow);

            excludedListContainer = new VisualElement();
            excludedListContainer.style.marginBottom = 10f;
            rootElement.Add(excludedListContainer);

            var footerRow = new VisualElement();
            footerRow.style.flexDirection = FlexDirection.Row;
            footerRow.style.alignItems = Align.Center;
            footerRow.style.marginTop = 4f;

            var resetButton = new Button(() =>
            {
                HierarchyPrefabIcons.ResetToDefaults();
                applyPrefabsToggle.SetValueWithoutNotify(HierarchyPrefabIcons.Settings.applyToPrefabs);
                applyNonPrefabsToggle.SetValueWithoutNotify(HierarchyPrefabIcons.Settings.applyToNonPrefabs);
                preferDistinctToggle.SetValueWithoutNotify(HierarchyPrefabIcons.Settings.preferDistinctIcons);
                ignoreGenericToggle.SetValueWithoutNotify(HierarchyPrefabIcons.Settings.ignoreGenericScriptIcons);
                RebuildExcludedList();
            })
            {
                text = "Reset to Defaults",
            };
            footerRow.Add(resetButton);

            var pathNote = new Label($"Saved to {HierarchyPrefabIcons.SettingsAssetPath}");
            pathNote.style.fontSize = 11f;
            pathNote.style.opacity = 0.65f;
            pathNote.style.marginLeft = 10f;
            footerRow.Add(pathNote);
            rootElement.Add(footerRow);

            RebuildExcludedList();
        }

        private void AddExcludedType(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return;

            string trimmed = rawName.Trim();
            List<string> list = HierarchyPrefabIcons.Settings.excludedComponents;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    if (addField != null)
                        addField.value = string.Empty;
                    return;
                }
            }

            list.Add(trimmed);
            if (addField != null)
                addField.value = string.Empty;

            HierarchyPrefabIcons.SaveSettings();
            RebuildExcludedList();
        }

        private void ToggleExcludedType(string typeName)
        {
            List<string> list = HierarchyPrefabIcons.Settings.excludedComponents;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], typeName, StringComparison.OrdinalIgnoreCase))
                {
                    RemoveExcludedTypeAt(i);
                    return;
                }
            }

            AddExcludedType(typeName);
        }

        private void RemoveExcludedTypeAt(int index)
        {
            List<string> list = HierarchyPrefabIcons.Settings.excludedComponents;
            if (index < 0 || index >= list.Count)
                return;

            list.RemoveAt(index);
            HierarchyPrefabIcons.SaveSettings();
            RebuildExcludedList();
        }

        private void ShowComponentPickerMenu()
        {
            var menu = new GenericMenu();
            TypeCache.TypeCollection types = TypeCache.GetTypesDerivedFrom<Component>();
            var grouped = new SortedDictionary<string, List<Type>>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < types.Count; i++)
            {
                Type type = types[i];
                if (type.IsGenericTypeDefinition || !type.IsPublic)
                    continue;

                string group = string.IsNullOrEmpty(type.Namespace) ? "Project" : type.Namespace;
                if (!grouped.TryGetValue(group, out List<Type> bucket))
                {
                    bucket = new List<Type>();
                    grouped[group] = bucket;
                }

                bucket.Add(type);
            }

            foreach (KeyValuePair<string, List<Type>> pair in grouped)
            {
                pair.Value.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    string typeName = pair.Value[i].Name;
                    string menuPath = $"{pair.Key.Replace('.', '/')}/{typeName}";
                    bool alreadyExcluded = IsAlreadyExcluded(typeName);
                    menu.AddItem(new GUIContent(menuPath), alreadyExcluded, () => ToggleExcludedType(typeName));
                }
            }

            menu.ShowAsContext();
        }

        private static bool IsAlreadyExcluded(string typeName)
        {
            List<string> list = HierarchyPrefabIcons.Settings.excludedComponents;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], typeName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private void RebuildExcludedList()
        {
            if (excludedListContainer == null)
                return;

            excludedListContainer.Clear();
            List<string> list = HierarchyPrefabIcons.Settings.excludedComponents;
            if (list.Count == 0)
            {
                var empty = new Label("No component types excluded.");
                empty.style.opacity = 0.65f;
                empty.style.marginTop = 4f;
                excludedListContainer.Add(empty);
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                int index = i;
                string entry = list[i];

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.paddingTop = 3f;
                row.style.paddingBottom = 3f;
                row.style.paddingLeft = 8f;
                row.style.paddingRight = 6f;
                row.style.marginBottom = 3f;
                row.style.borderTopLeftRadius = 3f;
                row.style.borderTopRightRadius = 3f;
                row.style.borderBottomLeftRadius = 3f;
                row.style.borderBottomRightRadius = 3f;
                row.style.backgroundColor = EditorGUIUtility.isProSkin
                    ? new Color(1f, 1f, 1f, 0.05f)
                    : new Color(0f, 0f, 0f, 0.05f);

                var nameLabel = new Label(entry);
                nameLabel.style.flexGrow = 1f;
                row.Add(nameLabel);

                var removeButton = new Button(() => RemoveExcludedTypeAt(index))
                {
                    text = "\u00D7",
                    tooltip = $"Remove {entry}",
                };
                removeButton.style.width = 22f;
                removeButton.style.height = 18f;
                removeButton.style.paddingLeft = 0f;
                removeButton.style.paddingRight = 0f;
                row.Add(removeButton);

                excludedListContainer.Add(row);
            }
        }
    }
}
