using System;

namespace Tirt.DebugPanel
{
    /// <summary>Optional metadata controlling sidebar category, ordering, and subtitle description for an <see cref="IDebugDrawer"/>.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
    public sealed class DebugDrawerAttribute : Attribute
    {
        public string Category { get; }
        public int Order { get; set; }
        public string Description { get; set; } = string.Empty;

        public DebugDrawerAttribute(string category = "Tools")
        {
            Category = string.IsNullOrWhiteSpace(category) ? "Tools" : category.Trim();
        }
    }
}
