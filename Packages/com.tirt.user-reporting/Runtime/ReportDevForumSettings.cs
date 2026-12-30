#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Editor-only development forum saved per user in git-ignored <c>UserSettings/</c>. Compiled out of player builds
    /// so raw Discord webhook URLs are never committed or shipped.
    /// </summary>
    [FilePath("UserSettings/ReportDevForumSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    public class ReportDevForumSettings : ScriptableSingleton<ReportDevForumSettings>
    {
        [Header("Development Forum")]
        [SerializeField]
        [Tooltip(
            "Webhook URL of a separate development Discord Forum channel plus its tag IDs. Reports sent from the "
                + "Unity Editor post here instead of production."
        )]
        private ReportForumTarget target = new();

        public ReportForumTarget Target => target;

        public void SaveSettings() => Save(true);
    }
}
#endif
