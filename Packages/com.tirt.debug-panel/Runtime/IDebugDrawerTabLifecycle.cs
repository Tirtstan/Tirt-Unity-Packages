namespace Tirt.DebugPanel
{
    /// <summary>Optional hook for drawers that refresh state when their tab is selected.</summary>
    public interface IDebugDrawerTabLifecycle
    {
        void OnDebugTabOpened();
    }
}
