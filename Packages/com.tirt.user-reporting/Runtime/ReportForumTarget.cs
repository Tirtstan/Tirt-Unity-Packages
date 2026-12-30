using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tirt.UserReporting
{
    /// <summary>
    /// A Discord Forum channel that receives reports: the endpoint URL (relay or dev webhook) and that channel's tag IDs.
    /// </summary>
    [Serializable]
    public class ReportForumTarget
    {
        [Tooltip(
            "Where reports are posted. Either a report relay (e.g. Cloudflare Worker holding the production webhook) "
                + "or, for the editor-only development forum, the forum's webhook URL directly."
        )]
        public string Url = string.Empty;

        [Tooltip("Forum tag ID applied to each report category's post.")]
        public List<ReportCategoryForumTag> CategoryTags = new();

        [Tooltip("Forum tag ID for reports from demo builds. Untyped full builds carry no build tag.")]
        public ulong DemoTagId;

        [Tooltip("Forum tag ID for reports from playtest builds. Untyped full builds carry no build tag.")]
        public ulong PlaytestTagId;

        [Tooltip("Optional custom build-flavor tag IDs keyed by build tag string (e.g. 'Beta', 'Arcade').")]
        public List<ReportNamedForumTag> CustomBuildTags = new();

        [Tooltip("Forum tag ID added when the game logged errors before the player sent the report.")]
        public ulong HasErrorsTagId;

        [Tooltip("Forum tag ID added to crash/unclean-exit reports about an earlier session.")]
        public ulong CrashTagId;

        public bool HasUrl => !string.IsNullOrWhiteSpace(Url);

        public bool TryGetCategoryTagId(UserReportCategory category, out ulong tagId)
        {
            if (CategoryTags != null)
            {
                for (int i = 0; i < CategoryTags.Count; i++)
                {
                    if (CategoryTags[i].Category == category && CategoryTags[i].TagId != 0)
                    {
                        tagId = CategoryTags[i].TagId;
                        return true;
                    }
                }
            }

            tagId = 0;
            return false;
        }

        public bool TryGetBuildTagId(string buildTag, out ulong tagId)
        {
            tagId = 0;
            if (string.IsNullOrWhiteSpace(buildTag))
                return false;

            if (CustomBuildTags != null)
            {
                for (int i = 0; i < CustomBuildTags.Count; i++)
                {
                    if (
                        string.Equals(CustomBuildTags[i].Name, buildTag, StringComparison.OrdinalIgnoreCase)
                        && CustomBuildTags[i].TagId != 0
                    )
                    {
                        tagId = CustomBuildTags[i].TagId;
                        return true;
                    }
                }
            }

            if (string.Equals(buildTag, "Demo", StringComparison.OrdinalIgnoreCase) && DemoTagId != 0)
            {
                tagId = DemoTagId;
                return true;
            }

            if (string.Equals(buildTag, "Playtest", StringComparison.OrdinalIgnoreCase) && PlaytestTagId != 0)
            {
                tagId = PlaytestTagId;
                return true;
            }

            return false;
        }
    }

    [Serializable]
    public struct ReportCategoryForumTag
    {
        public UserReportCategory Category;

        [Tooltip("Discord forum tag ID (snowflake ulong).")]
        public ulong TagId;
    }

    [Serializable]
    public struct ReportNamedForumTag
    {
        public string Name;

        [Tooltip("Discord forum tag ID (snowflake ulong).")]
        public ulong TagId;
    }
}
