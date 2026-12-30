using UnityEngine;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Standalone ScriptableObject configuration for in-game user reporting. Ships with a blank forum URL by default
    /// so new games cleanly hide/disable reporting until a real relay or dev webhook is configured.
    /// </summary>
    [CreateAssetMenu(fileName = "ReportConfig", menuName = "Tirt/User Reporting/Report Config")]
    public sealed class ReportConfigSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField]
        private string idPrefix = UserReport.DefaultIdPrefix;

        [Header("Mode")]
        [SerializeField]
        [Tooltip("When enabled in Development builds/Editor, simulates sending and writes local payload previews.")]
        private bool debugMode;

        [Header("Cooldown")]
        [SerializeField]
        private int[] cooldownStepsSeconds = { 15, 30, 60, 120, 300 };

        [SerializeField, Min(0f)]
        private float cooldownResetMinutes = 10f;

        [Header("Production Forum Target")]
        [SerializeField]
        private ReportForumTarget forumTarget = new();

        [Header("Screenshot")]
        [SerializeField, Min(320)]
        private int screenshotMaxWidth = 1920;

        [SerializeField, Min(180)]
        private int screenshotMaxHeight = 1080;

        [SerializeField, Range(10, 100)]
        private int screenshotJpegQuality = 85;

        public string IdPrefix => string.IsNullOrWhiteSpace(idPrefix) ? UserReport.DefaultIdPrefix : idPrefix;
        public bool DebugMode => debugMode && Debug.isDebugBuild;
        public int[] CooldownStepsSeconds => cooldownStepsSeconds;
        public float CooldownResetMinutes => cooldownResetMinutes;
        public ReportForumTarget ForumTarget => forumTarget;
        public int ScreenshotMaxWidth => screenshotMaxWidth;
        public int ScreenshotMaxHeight => screenshotMaxHeight;
        public int ScreenshotJpegQuality => screenshotJpegQuality;
    }
}
