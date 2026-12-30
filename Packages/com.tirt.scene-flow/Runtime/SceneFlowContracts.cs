using UnityEngine;

namespace Tirt.SceneFlow
{
    /// <summary>Pluggable loading screen / fade presentation controlled by <see cref="SceneFlowService"/>.</summary>
    public interface ILoadingOverlay
    {
        float DefaultFadeInDuration { get; }
        Awaitable ShowAsync(float? durationOverride = null);
        Awaitable HideAsync();
        void ForceHide();
    }

    /// <summary>
    /// Optional lifecycle hook invoked around local scene loads (e.g. shutting down gameplay systems or tearing down a
    /// network session before returning to an offline menu).
    /// </summary>
    public interface ISceneTransitionHook
    {
        Awaitable OnBeforeSceneLoadAsync(string targetSceneName);
        Awaitable OnAfterSceneLoadedAsync(string loadedSceneName);
    }
}
