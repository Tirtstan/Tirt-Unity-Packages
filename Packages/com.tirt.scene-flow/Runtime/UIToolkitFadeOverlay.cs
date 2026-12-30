using UnityEngine;
using UnityEngine.UIElements;

namespace Tirt.SceneFlow
{
    /// <summary>
    /// Unity 6.7+ UI Toolkit fade-to-black overlay using <see cref="PanelRenderer"/> and unscaled time so transitions
    /// stay smooth even when triggered from a paused menu (<c>Time.timeScale == 0</c>).
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    public sealed class UIToolkitFadeOverlay : MonoBehaviour, ILoadingOverlay
    {
        [Header("Fade Settings")]
        [SerializeField]
        [Min(0.01f)]
        private float fadeInDuration = 0.25f;

        [SerializeField]
        [Min(0.01f)]
        private float fadeOutDuration = 0.25f;

        [SerializeField]
        private Color fadeColor = Color.black;

        private PanelRenderer panelRenderer;
        private VisualElement panelRoot;
        private VisualElement scrim;
        private int lastReloadVersion = -1;
        private float currentAlpha;

        public float DefaultFadeInDuration => fadeInDuration;

        private void Awake()
        {
            panelRenderer = GetComponent<PanelRenderer>();
            if (panelRenderer != null)
                panelRenderer.RegisterUIReloadCallback(OnPanelReloaded);

            ApplyAlpha(0f);
        }

        private void OnDestroy()
        {
            if (panelRenderer != null)
                panelRenderer.UnregisterUIReloadCallback(OnPanelReloaded);
        }

        private void OnPanelReloaded(PanelRenderer renderer, VisualElement root, int version)
        {
            if (lastReloadVersion == version && ReferenceEquals(panelRoot, root))
                return;

            lastReloadVersion = version;
            panelRoot = root;
            scrim = null;
            EnsureScrim();
            ApplyAlpha(currentAlpha);
        }

        public async Awaitable ShowAsync(float? durationOverride = null)
        {
            EnsureScrim();
            float duration = Mathf.Max(0f, durationOverride ?? fadeInDuration);
            await FadeToAsync(1f, duration);
        }

        public async Awaitable HideAsync()
        {
            EnsureScrim();
            await FadeToAsync(0f, Mathf.Max(0f, fadeOutDuration));
        }

        public void ForceHide()
        {
            EnsureScrim();
            ApplyAlpha(0f);
        }

        private async Awaitable FadeToAsync(float targetAlpha, float duration)
        {
            float startAlpha = currentAlpha;
            if (duration <= 0.001f)
            {
                ApplyAlpha(targetAlpha);
                return;
            }

            float start = Time.unscaledTime;
            while (true)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - start) / duration);
                ApplyAlpha(Mathf.Lerp(startAlpha, targetAlpha, t));
                if (t >= 1f)
                    return;

                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }
        }

        private void EnsureScrim()
        {
            if (scrim != null || panelRoot == null)
                return;

            scrim = panelRoot.Q<VisualElement>("scene-fade-scrim");
            if (scrim == null)
            {
                scrim = new VisualElement { name = "scene-fade-scrim" };
                scrim.style.position = Position.Absolute;
                scrim.style.left = 0f;
                scrim.style.right = 0f;
                scrim.style.top = 0f;
                scrim.style.bottom = 0f;
                scrim.style.backgroundColor = fadeColor;
                scrim.pickingMode = PickingMode.Ignore;
                panelRoot.Add(scrim);
            }
        }

        private void ApplyAlpha(float alpha)
        {
            currentAlpha = Mathf.Clamp01(alpha);
            if (scrim == null)
                return;

            scrim.style.opacity = currentAlpha;
            scrim.style.display = currentAlpha > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            scrim.pickingMode = currentAlpha > 0.001f ? PickingMode.Position : PickingMode.Ignore;
        }
    }
}
