using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tirt.GraphTrackpad
{
    /// <summary>Preferences page and menu shortcut for <see cref="GraphTrackpadSettings"/>.</summary>
    public sealed class GraphTrackpadSettingsProvider : SettingsProvider
    {
        public const string PreferencesPath = "Preferences/Tirt/Graph Trackpad Navigation";

        private SerializedObject serializedSettings;

        private GraphTrackpadSettingsProvider()
            : base(PreferencesPath, SettingsScope.User)
        {
            keywords = new[] { "trackpad", "shader", "graph", "pan", "pinch", "zoom", "gesture", "mac" };
        }

        [MenuItem("Tools/Tirt/Graph Trackpad Navigation")]
        private static void OpenPreferences() => SettingsService.OpenUserPreferences(PreferencesPath);

        [SettingsProvider]
        public static SettingsProvider Create() => new GraphTrackpadSettingsProvider();

        public override void OnActivate(string searchContext, VisualElement rootElement)
        {
            base.OnActivate(searchContext, rootElement);
            GraphTrackpadSettings settings = GraphTrackpadSettings.instance;
            settings.hideFlags &= ~HideFlags.NotEditable;
            serializedSettings = new SerializedObject(settings);
        }

        public override void OnDeactivate()
        {
            base.OnDeactivate();
            serializedSettings?.Dispose();
            serializedSettings = null;
        }

        public override void OnGUI(string searchContext)
        {
            GraphTrackpadSettings settings = GraphTrackpadSettings.instance;
            settings.hideFlags &= ~HideFlags.NotEditable;
            serializedSettings ??= new SerializedObject(settings);

            EditorGUILayout.HelpBox(
                "Replaces default GraphView scroll-to-zoom on trackpads with natural gestures:\n"
                    + "• Two-finger drag: Pan the graph\n"
                    + "• Pinch (macOS): Smooth zoom around the cursor without maximizing tabs\n"
                    + "• Cmd / Ctrl + scroll: Smooth zoom around the cursor\n"
                    + "• Physical mouse wheel (Auto mode): Keeps standard wheel zoom\n"
                    + "Scrollable panels (Blackboard, Graph Inspector, Main Preview) keep normal scrolling.",
                MessageType.Info
            );

            DrawStatusBox();

            serializedSettings.Update();

            EditorGUI.BeginChangeCheck();
            DrawProperty(serializedSettings, "enabled");

            using (new EditorGUI.DisabledScope(!settings.Enabled))
            {
                DrawProperty(serializedSettings, "targetScope");
                DrawProperty(serializedSettings, "scrollMode");
                DrawProperty(serializedSettings, "panSpeed");
                DrawProperty(serializedSettings, "invertPanDirection");
                DrawProperty(serializedSettings, "enablePinchZoom");
                DrawProperty(serializedSettings, "pinchZoomSensitivity");
                DrawProperty(serializedSettings, "enableModifierScrollZoom");
                DrawProperty(serializedSettings, "modifierZoomSensitivity");
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedSettings.ApplyModifiedPropertiesWithoutUndo();
                settings.SaveSettings();
                GraphTrackpadNavigation.RefreshConfiguration();
            }

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("Reset to Defaults", GUILayout.Width(150f)))
            {
                settings.ResetToDefaults();
                serializedSettings.Update();
                GraphTrackpadNavigation.RefreshConfiguration();
            }
        }

        private static void DrawStatusBox()
        {
            string nativeStatus;
            MessageType messageType = MessageType.None;

            if (!MacGraphTrackpadNative.IsSupportedOnPlatform)
                nativeStatus = "Native macOS pinch bridge: Not applicable on this OS (pan + Ctrl+scroll zoom active).";
            else if (MacGraphTrackpadNative.IsInstalled)
                nativeStatus = "Native macOS pinch & trackpad detection: Active";
            else if (!string.IsNullOrEmpty(MacGraphTrackpadNative.LoadError))
            {
                nativeStatus = $"Native macOS pinch bridge failed to load: {MacGraphTrackpadNative.LoadError}";
                messageType = MessageType.Warning;
            }
            else
                nativeStatus = "Native macOS pinch & trackpad detection: Inactive";

            EditorGUILayout.HelpBox(
                $"{nativeStatus}\nAttached GraphView windows: {GraphTrackpadNavigation.AttachedGraphViewCount}",
                messageType
            );
        }

        private static void DrawProperty(SerializedObject settingsObject, string propertyName)
        {
            SerializedProperty property = settingsObject.FindProperty(propertyName);
            if (property == null)
            {
                EditorGUILayout.HelpBox(
                    $"Expected serialized property '{propertyName}' on {nameof(GraphTrackpadSettings)}; actual: none.",
                    MessageType.Error
                );
                return;
            }

            EditorGUILayout.PropertyField(property);
        }
    }
}
