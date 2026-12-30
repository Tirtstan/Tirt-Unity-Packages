using UnityEditor;
using UnityEngine;

namespace Tirt.UserReporting.Editor
{
    /// <summary>Preferences page for <see cref="ReportDevForumSettings"/>.</summary>
    public static class ReportDevForumSettingsProvider
    {
        public const string PreferencesPath = "Preferences/Tirt/Report Dev Forum";
        private const string TargetPropertyName = "target";

        [SettingsProvider]
        public static SettingsProvider Create() =>
            new(PreferencesPath, SettingsScope.User)
            {
                guiHandler = _ => DrawSettings(),
                keywords = new[] { "report", "bug", "discord", "webhook", "forum", "tirt" },
            };

        private static void DrawSettings()
        {
            ReportDevForumSettings settings = ReportDevForumSettings.instance;
            settings.hideFlags &= ~HideFlags.NotEditable;

            EditorGUILayout.HelpBox(
                "Reports sent from the Unity Editor post here instead of production. Paste a separate development "
                    + "Discord Forum webhook URL and tag IDs. Saved in UserSettings/ (git-ignored) and stripped from builds.",
                MessageType.Info
            );

            using var serializedSettings = new SerializedObject(settings);
            SerializedProperty target = serializedSettings.FindProperty(TargetPropertyName);
            if (target == null)
            {
                EditorGUILayout.HelpBox(
                    $"Expected serialized '{TargetPropertyName}' field on {nameof(ReportDevForumSettings)}; actual: none.",
                    MessageType.Error
                );
                return;
            }

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(target, includeChildren: true);
            if (!EditorGUI.EndChangeCheck())
                return;

            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
            settings.SaveSettings();
        }
    }
}
