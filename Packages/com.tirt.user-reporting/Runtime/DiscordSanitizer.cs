using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Sanitizes user-submitted strings before posting to Discord so players cannot ping <c>@everyone</c>,
    /// <c>@here</c>, users, or roles via mention syntax.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class DiscordSanitizer
    {
        private static readonly Regex MentionRegex = new(
            @"<@([!&]?\d+)>|@everyone|@here",
            RegexOptions.Compiled | RegexOptions.IgnoreCase
        );

        public static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return MentionRegex.Replace(text, match => match.Value.Replace("@", "@\u200b"));
        }
    }
}
