namespace Tirt.DebugPanel
{
    /// <summary>Contract for tools rendered as tabs inside <see cref="DebugPanelHost"/>.</summary>
    public interface IDebugDrawer
    {
        /// <summary>Title shown in the sidebar and content header.</summary>
        string DebugTabName { get; }

        /// <summary>Draws the Dear ImGui contents for this tab.</summary>
        void DrawDebugImGui();
    }
}
