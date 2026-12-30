using UnityEditor;

namespace Tirt.SteamPipe
{
    /// <summary>
    /// Per-user SteamPipe preferences namespaced by <see cref="PlayerSettings.productGUID"/>. Credentials stay in
    /// SteamCMD's own local configuration.
    /// </summary>
    public static class SteamPipeUserSettings
    {
        private static string Prefix => $"Tirt.SteamPipe.{PlayerSettings.productGUID}.";

        public static string SteamCmdPath
        {
            get => EditorPrefs.GetString(Prefix + "SteamCmdPath", string.Empty);
            set => EditorPrefs.SetString(Prefix + "SteamCmdPath", value ?? string.Empty);
        }

        public static string Username
        {
            get => EditorPrefs.GetString(Prefix + "Username", string.Empty);
            set => EditorPrefs.SetString(Prefix + "Username", value ?? string.Empty);
        }

        public static bool AutoUploadAfterBuild
        {
            get => EditorPrefs.GetBool(Prefix + "AutoUploadAfterBuild", false);
            set => EditorPrefs.SetBool(Prefix + "AutoUploadAfterBuild", value);
        }

        public static bool PreviewUpload
        {
            get => EditorPrefs.GetBool(Prefix + "PreviewUpload", false);
            set => EditorPrefs.SetBool(Prefix + "PreviewUpload", value);
        }

        public static bool SkipUploadConfirmation
        {
            get => EditorPrefs.GetBool(Prefix + "SkipUploadConfirmation", false);
            set => EditorPrefs.SetBool(Prefix + "SkipUploadConfirmation", value);
        }

        public static string GetBranch(ISteamPipeTargetConfig config) =>
            EditorPrefs.GetString(GetConfigKey(config, "Branch"), string.Empty);

        public static void SetBranch(ISteamPipeTargetConfig config, string value) =>
            EditorPrefs.SetString(GetConfigKey(config, "Branch"), value ?? string.Empty);

        public static string GetDescriptionOverride(ISteamPipeTargetConfig config) =>
            EditorPrefs.GetString(GetConfigKey(config, "Description"), string.Empty);

        public static void SetDescriptionOverride(ISteamPipeTargetConfig config, string value) =>
            EditorPrefs.SetString(GetConfigKey(config, "Description"), value ?? string.Empty);

        private static string GetConfigKey(ISteamPipeTargetConfig config, string field)
        {
            string key = config != null && !string.IsNullOrWhiteSpace(config.ConfigKey) ? config.ConfigKey : "None";
            return Prefix + key + "." + field;
        }
    }
}
