using System;
using System.Collections.Generic;
using Tirt.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tirt.SceneFlow
{
    /// <summary>
    /// Single owner for local asynchronous scene transitions with double-load rejection, unscaled-time fade overlays,
    /// presentation versioning (preventing stale hides), explicit-hide holds, and optional transition hooks.
    /// </summary>
    public sealed class SceneFlowService : PersistentSingleton<SceneFlowService>
    {
        [Header("Overlay")]
        [SerializeField]
        [Tooltip("Optional MonoBehaviour implementing ILoadingOverlay (such as UIToolkitFadeOverlay).")]
        private MonoBehaviour overlayBehaviour;

        [Header("Timings")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("Unscaled seconds held after load completion before fading the overlay out.")]
        private float hideDelaySeconds = 0.15f;

        private readonly List<ISceneTransitionHook> hooks = new();
        private ILoadingOverlay customOverlay;
        private bool isLoading;
        private bool awaitingExplicitHide;
        private int presentationVersion;

        public event Action<string> SceneLoadStarted;
        public event Action<string> SceneLoadCompleted;

        public bool IsLoading => isLoading;
        public ILoadingOverlay Overlay => customOverlay ?? overlayBehaviour as ILoadingOverlay;

        public void SetOverlay(ILoadingOverlay overlay) => customOverlay = overlay;

        public void RegisterHook(ISceneTransitionHook hook)
        {
            if (hook != null && !hooks.Contains(hook))
                hooks.Add(hook);
        }

        public void UnregisterHook(ISceneTransitionHook hook)
        {
            if (hook != null)
                hooks.Remove(hook);
        }

        public void LoadScene(string sceneName, bool autoHideOverlay = true, float? fadeInDuration = null) =>
            _ = TryLoadSceneAsync(sceneName, autoHideOverlay, fadeInDuration);

        public void ReloadCurrentScene(bool autoHideOverlay = true) =>
            LoadScene(SceneManager.GetActiveScene().name, autoHideOverlay);

        public async Awaitable<bool> TryLoadSceneAsync(
            string sceneName,
            bool autoHideOverlay = true,
            float? fadeInDuration = null
        )
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError($"[{nameof(SceneFlowService)}] Expected a non-empty scene name.", this);
                return false;
            }

            if (isLoading)
            {
                Debug.LogWarning(
                    $"[{nameof(SceneFlowService)}] Ignored load request for '{sceneName}' while another transition is in progress.",
                    this
                );
                return false;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError(
                    $"[{nameof(SceneFlowService)}] Expected scene '{sceneName}' in Build Settings; actual: not loadable.",
                    this
                );
                return false;
            }

            isLoading = true;
            awaitingExplicitHide = !autoHideOverlay;
            bool activated = false;

            try
            {
                SceneLoadStarted?.Invoke(sceneName);

                ILoadingOverlay activeOverlay = Overlay;
                if (activeOverlay != null)
                {
                    presentationVersion++;
                    await activeOverlay.ShowAsync(fadeInDuration);
                }

                for (int i = 0; i < hooks.Count; i++)
                {
                    Awaitable hookTask = hooks[i].OnBeforeSceneLoadAsync(sceneName);
                    if (hookTask != null)
                        await hookTask;
                }

                AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                if (loadOp == null)
                {
                    Debug.LogError(
                        $"[{nameof(SceneFlowService)}] LoadSceneAsync returned null for '{sceneName}'.",
                        this
                    );
                    return false;
                }

                loadOp.allowSceneActivation = false;
                while (loadOp.progress < 0.9f)
                    await Awaitable.NextFrameAsync(destroyCancellationToken);

                loadOp.allowSceneActivation = true;
                activated = true;
                while (!loadOp.isDone)
                    await Awaitable.NextFrameAsync(destroyCancellationToken);

                for (int i = 0; i < hooks.Count; i++)
                {
                    Awaitable hookTask = hooks[i].OnAfterSceneLoadedAsync(sceneName);
                    if (hookTask != null)
                        await hookTask;
                }

                SceneLoadCompleted?.Invoke(sceneName);

                if (!awaitingExplicitHide)
                    await HideOverlayAsync();

                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            finally
            {
                isLoading = false;
                if (!activated && this != null)
                    Overlay?.ForceHide();
            }
        }

        public void HideOverlay() => _ = HideOverlayAsync();

        public async Awaitable HideOverlayAsync()
        {
            int version = presentationVersion;
            awaitingExplicitHide = false;

            if (hideDelaySeconds > 0f)
            {
                float end = Time.unscaledTime + hideDelaySeconds;
                while (Time.unscaledTime < end)
                    await Awaitable.NextFrameAsync(destroyCancellationToken);
            }

            if (version != presentationVersion)
                return;

            ILoadingOverlay activeOverlay = Overlay;
            if (activeOverlay != null)
                await activeOverlay.HideAsync();
        }
    }
}
