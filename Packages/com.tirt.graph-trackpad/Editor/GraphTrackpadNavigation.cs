using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tirt.GraphTrackpad
{
    /// <summary>
    /// Automatically attaches natural trackpad navigation (two-finger pan, native macOS pinch-to-zoom, and
    /// Cmd/Ctrl+scroll zoom) to Shader Graph and other <see cref="GraphView"/> windows without breaking scrollable overlays.
    /// </summary>
    [InitializeOnLoad]
    [NoAutoStaticsCleanup]
    public static class GraphTrackpadNavigation
    {
        private const double ScrollDeviceMaxAgeSeconds = 0.25;
        private const double NonGraphWindowRecheckIntervalSeconds = 1.0;

        private static readonly Dictionary<GraphView, GraphViewAttachment> Attachments = new();
        private static readonly Dictionary<EntityId, WindowScanCache> ScannedWindows = new();
        private static readonly List<GraphView> StaleAttachments = new();
        private static readonly List<EntityId> StaleScannedWindows = new();

        private static EditorWindow lastHoverWindow;
        private static EditorWindow lastFocusedWindow;

        public static int AttachedGraphViewCount => Attachments.Count;

        static GraphTrackpadNavigation()
        {
            EditorApplication.update += OnEditorUpdate;
            EditorWindow.windowFocusChanged += OnWindowFocusChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.quitting += OnEditorQuitting;

            RefreshConfiguration();
        }

        /// <summary>Re-applies settings after edits in Preferences.</summary>
        public static void RefreshConfiguration()
        {
            GraphTrackpadSettings settings = GraphTrackpadSettings.instance;
            if (settings.Enabled)
            {
                MacGraphTrackpadNative.EnsureInstalled();
                ScanAllOpenWindows();
                UpdateMagnifyConsumption(settings, EditorWindow.mouseOverWindow);
            }
            else
            {
                MacGraphTrackpadNative.SetConsumeMagnify(false);
                MacGraphTrackpadNative.Uninstall();
            }
        }

        private static void OnBeforeAssemblyReload() => Cleanup();

        private static void OnEditorQuitting() => Cleanup();

        private static void Cleanup()
        {
            EditorApplication.update -= OnEditorUpdate;
            EditorWindow.windowFocusChanged -= OnWindowFocusChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            EditorApplication.quitting -= OnEditorQuitting;

            foreach (GraphViewAttachment attachment in Attachments.Values)
                attachment.Dispose();

            Attachments.Clear();
            ScannedWindows.Clear();
            MacGraphTrackpadNative.Uninstall();
        }

        private static void OnWindowFocusChanged()
        {
            GraphTrackpadSettings settings = GraphTrackpadSettings.instance;
            if (!settings.Enabled)
                return;

            EnsureWindowAttached(EditorWindow.focusedWindow, forceRescan: true);
            EnsureWindowAttached(EditorWindow.mouseOverWindow, forceRescan: true);
            UpdateMagnifyConsumption(settings, EditorWindow.mouseOverWindow);
        }

        private static void OnEditorUpdate()
        {
            GraphTrackpadSettings settings = GraphTrackpadSettings.instance;
            if (!settings.Enabled)
            {
                MacGraphTrackpadNative.SetConsumeMagnify(false);
                return;
            }

            EditorWindow hoverWindow = EditorWindow.mouseOverWindow;
            EditorWindow focusedWindow = EditorWindow.focusedWindow;

            bool hoverChanged = hoverWindow != lastHoverWindow;
            bool focusChanged = focusedWindow != lastFocusedWindow;
            lastHoverWindow = hoverWindow;
            lastFocusedWindow = focusedWindow;

            if (hoverWindow != null)
                EnsureWindowAttached(hoverWindow, forceRescan: hoverChanged);

            if (focusedWindow != null && focusedWindow != hoverWindow)
                EnsureWindowAttached(focusedWindow, forceRescan: focusChanged);

            PollNativePinch(settings, hoverWindow, focusedWindow);
        }

        private static void ScanAllOpenWindows()
        {
            EditorWindow[] windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            for (int i = 0; i < windows.Length; i++)
                EnsureWindowAttached(windows[i], forceRescan: true);
        }

        private static void EnsureWindowAttached(EditorWindow window, bool forceRescan)
        {
            if (window == null)
                return;

            VisualElement root = window.rootVisualElement;
            if (root == null)
                return;

            EntityId windowId = window.GetEntityId();
            int childCount = root.childCount;
            double now = EditorApplication.timeSinceStartup;

            if (!forceRescan && ScannedWindows.TryGetValue(windowId, out WindowScanCache cache))
            {
                if (cache.ChildCount == childCount && (cache.HasGraphView || now < cache.NextScanTime))
                    return;
            }

            bool foundGraphView = false;
            root.Query<GraphView>()
                .ForEach(graphView =>
                {
                    foundGraphView = true;
                    AttachGraphView(window, graphView);
                });

            ScannedWindows[windowId] = new WindowScanCache(
                window,
                childCount,
                foundGraphView,
                now + NonGraphWindowRecheckIntervalSeconds
            );
        }

        private static void AttachGraphView(EditorWindow window, GraphView graphView)
        {
            if (graphView == null)
                return;

            if (Attachments.TryGetValue(graphView, out GraphViewAttachment existing))
            {
                existing.Window = window;
                return;
            }

            var attachment = new GraphViewAttachment(window, graphView);
            Attachments.Add(graphView, attachment);
        }

        private static void UpdateMagnifyConsumption(GraphTrackpadSettings settings, EditorWindow hoverWindow)
        {
            if (!settings.Enabled || !settings.EnablePinchZoom || hoverWindow == null)
            {
                MacGraphTrackpadNative.SetConsumeMagnify(false);
                return;
            }

            bool shouldConsume = false;
            foreach (GraphViewAttachment attachment in Attachments.Values)
            {
                if (attachment.Window != hoverWindow)
                    continue;

                if (!MatchesTargetScope(attachment.GraphView, settings.TargetScope))
                    continue;

                if (attachment.IsPointerOverScrollableOverlay)
                    continue;

                if (attachment.IsPointerInside)
                {
                    shouldConsume = true;
                    break;
                }
            }

            MacGraphTrackpadNative.SetConsumeMagnify(shouldConsume);
        }

        private static void PollNativePinch(
            GraphTrackpadSettings settings,
            EditorWindow hoverWindow,
            EditorWindow focusedWindow
        )
        {
            if (!MacGraphTrackpadNative.TryPoll(out MacGraphTrackpadState state))
                return;

            if (!settings.EnablePinchZoom)
            {
                MacGraphTrackpadNative.SetConsumeMagnify(false);
                return;
            }

            GraphViewAttachment target = FindPinchTarget(
                settings,
                hoverWindow,
                focusedWindow,
                state,
                out Vector2 pivot
            );
            MacGraphTrackpadNative.SetConsumeMagnify(target != null && target.Window == hoverWindow);

            if (target == null || state.HasMagnify == 0 || Mathf.Approximately(state.PendingMagnification, 0f))
                return;

            float scaleFactor = Mathf.Exp(state.PendingMagnification * settings.PinchZoomSensitivity);
            ZoomAtLocalPoint(target.GraphView, pivot, scaleFactor);
            target.Window.Repaint();
        }

        private static GraphViewAttachment FindPinchTarget(
            GraphTrackpadSettings settings,
            EditorWindow hoverWindow,
            EditorWindow focusedWindow,
            MacGraphTrackpadState state,
            out Vector2 pivotLocal
        )
        {
            PruneStaleEntries();

            EditorWindow candidateWindow = hoverWindow != null ? hoverWindow : focusedWindow;
            if (candidateWindow == null)
            {
                pivotLocal = Vector2.zero;
                return null;
            }

            foreach (GraphViewAttachment attachment in Attachments.Values)
            {
                if (attachment.Window != candidateWindow)
                    continue;

                if (!MatchesTargetScope(attachment.GraphView, settings.TargetScope))
                    continue;

                if (attachment.IsPointerOverScrollableOverlay)
                    continue;

                if (attachment.IsPointerInside && attachment.HasLocalMousePosition)
                {
                    pivotLocal = attachment.LastLocalMousePosition;
                    return attachment;
                }

                if (TryComputeLocalPointFromScreen(attachment, state, out Vector2 computedLocal))
                {
                    pivotLocal = computedLocal;
                    return attachment;
                }
            }

            pivotLocal = Vector2.zero;
            return null;
        }

        private static bool TryComputeLocalPointFromScreen(
            GraphViewAttachment attachment,
            MacGraphTrackpadState state,
            out Vector2 graphLocalPoint
        )
        {
            if (state.PrimaryScreenHeight <= 0f || attachment.Window == null)
            {
                graphLocalPoint = Vector2.zero;
                return false;
            }

            Vector2 unityScreenPoint = new(state.PointerScreenX, state.PrimaryScreenHeight - state.PointerScreenY);
            Rect windowRect = attachment.Window.position;
            if (!windowRect.Contains(unityScreenPoint))
            {
                graphLocalPoint = Vector2.zero;
                return false;
            }

            Vector2 windowLocalPoint = unityScreenPoint - windowRect.position;
            Vector2 local = attachment.GraphView.WorldToLocal(windowLocalPoint);
            if (!attachment.GraphView.localBound.Contains(local))
            {
                graphLocalPoint = Vector2.zero;
                return false;
            }

            graphLocalPoint = local;
            return true;
        }

        private static void PruneStaleEntries()
        {
            StaleAttachments.Clear();
            foreach (KeyValuePair<GraphView, GraphViewAttachment> entry in Attachments)
            {
                if (entry.Value.Window == null || entry.Key.panel == null)
                    StaleAttachments.Add(entry.Key);
            }

            for (int i = 0; i < StaleAttachments.Count; i++)
            {
                GraphView stale = StaleAttachments[i];
                if (Attachments.Remove(stale, out GraphViewAttachment attachment))
                    attachment.Dispose();
            }

            StaleScannedWindows.Clear();
            foreach (KeyValuePair<EntityId, WindowScanCache> entry in ScannedWindows)
            {
                if (entry.Value.Window == null)
                    StaleScannedWindows.Add(entry.Key);
            }

            for (int i = 0; i < StaleScannedWindows.Count; i++)
                ScannedWindows.Remove(StaleScannedWindows[i]);
        }

        private static bool MatchesTargetScope(GraphView graphView, GraphTrackpadTargetScope scope)
        {
            if (scope == GraphTrackpadTargetScope.AllGraphViews)
                return true;

            string typeName = graphView.GetType().FullName;
            return typeName != null && typeName.Contains("ShaderGraph");
        }

        private static bool IsInsideScrollableOverlay(VisualElement element, GraphView graphView)
        {
            VisualElement current = element;
            while (current != null && current != graphView)
            {
                if (current is ScrollView or Blackboard or MiniMap or IMGUIContainer)
                    return true;

                string typeName = current.GetType().Name;
                if (
                    typeName == "GraphSubWindow"
                    || typeName == "MasterPreviewView"
                    || typeName == "SGBlackboard"
                    || typeName == "InspectorView"
                )
                    return true;

                current = current.parent;
            }

            return false;
        }

        private static void ZoomAtLocalPoint(GraphView graphView, Vector2 graphLocalPoint, float scaleFactor)
        {
            Vector3 position = graphView.contentViewContainer.resolvedStyle.translate;
            Vector3 scale = graphView.contentViewContainer.resolvedStyle.scale.value;

            float minScale = graphView.minScale > 0f ? graphView.minScale : ContentZoomer.DefaultMinScale;
            float maxScale = graphView.maxScale > minScale ? graphView.maxScale : ContentZoomer.DefaultMaxScale;

            float currentScale = scale.x > 0f ? scale.x : 1f;
            float targetScale = Mathf.Clamp(currentScale * scaleFactor, minScale, maxScale);
            if (Mathf.Approximately(targetScale, currentScale))
                return;

            Vector2 contentPoint = graphView.ChangeCoordinatesTo(graphView.contentViewContainer, graphLocalPoint);
            float pivotX = contentPoint.x + graphView.contentViewContainer.layout.x;
            float pivotY = contentPoint.y + graphView.contentViewContainer.layout.y;

            position.x += pivotX * scale.x;
            position.y += pivotY * scale.y;

            Vector3 newScale = new(targetScale, targetScale, 1f);
            position.x -= pivotX * newScale.x;
            position.y -= pivotY * newScale.y;

            graphView.UpdateViewTransform(position, newScale);
        }

        private readonly struct WindowScanCache
        {
            public readonly EditorWindow Window;
            public readonly int ChildCount;
            public readonly bool HasGraphView;
            public readonly double NextScanTime;

            public WindowScanCache(EditorWindow window, int childCount, bool hasGraphView, double nextScanTime)
            {
                Window = window;
                ChildCount = childCount;
                HasGraphView = hasGraphView;
                NextScanTime = nextScanTime;
            }
        }

        private sealed class GraphViewAttachment
        {
            public EditorWindow Window;
            public readonly GraphView GraphView;

            public Vector2 LastLocalMousePosition;
            public bool HasLocalMousePosition;
            public bool IsPointerInside;
            public bool IsPointerOverScrollableOverlay;

            private bool disposed;

            public GraphViewAttachment(EditorWindow window, GraphView graphView)
            {
                Window = window;
                GraphView = graphView;

                graphView.RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
                graphView.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
                graphView.RegisterCallback<PointerEnterEvent>(OnPointerEnter, TrickleDown.TrickleDown);
                graphView.RegisterCallback<PointerLeaveEvent>(OnPointerLeave, TrickleDown.TrickleDown);
                graphView.RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
            }

            public void Dispose()
            {
                if (disposed)
                    return;

                disposed = true;
                GraphView.UnregisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
                GraphView.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
                GraphView.UnregisterCallback<PointerEnterEvent>(OnPointerEnter, TrickleDown.TrickleDown);
                GraphView.UnregisterCallback<PointerLeaveEvent>(OnPointerLeave, TrickleDown.TrickleDown);
                GraphView.UnregisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
            }

            private void OnDetachFromPanel(DetachFromPanelEvent evt)
            {
                if (Window != null)
                    ScannedWindows.Remove(Window.GetEntityId());

                if (Attachments.Remove(GraphView))
                    Dispose();

                UpdateMagnifyConsumption(GraphTrackpadSettings.instance, EditorWindow.mouseOverWindow);
            }

            private void OnPointerEnter(PointerEnterEvent evt)
            {
                IsPointerInside = true;
                LastLocalMousePosition = evt.localPosition;
                HasLocalMousePosition = true;
                IsPointerOverScrollableOverlay = IsInsideScrollableOverlay(evt.target as VisualElement, GraphView);
                UpdateMagnifyConsumption(GraphTrackpadSettings.instance, Window);
            }

            private void OnPointerMove(PointerMoveEvent evt)
            {
                IsPointerInside = true;
                LastLocalMousePosition = evt.localPosition;
                HasLocalMousePosition = true;
                IsPointerOverScrollableOverlay = IsInsideScrollableOverlay(evt.target as VisualElement, GraphView);
                UpdateMagnifyConsumption(GraphTrackpadSettings.instance, Window);
            }

            private void OnPointerLeave(PointerLeaveEvent evt)
            {
                IsPointerInside = false;
                IsPointerOverScrollableOverlay = false;
                UpdateMagnifyConsumption(GraphTrackpadSettings.instance, EditorWindow.mouseOverWindow);
            }

            private void OnWheel(WheelEvent evt)
            {
                GraphTrackpadSettings settings = GraphTrackpadSettings.instance;
                if (!settings.Enabled || !MatchesTargetScope(GraphView, settings.TargetScope))
                    return;

                IsPointerInside = true;
                LastLocalMousePosition = evt.localMousePosition;
                HasLocalMousePosition = true;

                if (IsInsideScrollableOverlay(evt.target as VisualElement, GraphView))
                {
                    IsPointerOverScrollableOverlay = true;
                    UpdateMagnifyConsumption(settings, Window);
                    return;
                }

                IsPointerOverScrollableOverlay = false;
                UpdateMagnifyConsumption(settings, Window);

                if ((evt.actionKey || evt.ctrlKey) && settings.EnableModifierScrollZoom)
                {
                    float scaleFactor = Mathf.Exp(-evt.delta.y * settings.ModifierZoomSensitivity);
                    ZoomAtLocalPoint(GraphView, evt.localMousePosition, scaleFactor);
                    evt.StopImmediatePropagation();
                    return;
                }

                if (!ShouldPanForWheelEvent(settings, evt))
                    return;

                float direction = settings.InvertPanDirection ? 1f : -1f;
                Vector3 position = GraphView.contentViewContainer.resolvedStyle.translate;
                Vector3 scale = GraphView.contentViewContainer.resolvedStyle.scale.value;
                position.x += evt.delta.x * settings.PanSpeed * direction;
                position.y += evt.delta.y * settings.PanSpeed * direction;

                GraphView.UpdateViewTransform(position, scale);
                evt.StopImmediatePropagation();
            }

            private static bool ShouldPanForWheelEvent(GraphTrackpadSettings settings, WheelEvent evt)
            {
                if (settings.ScrollMode == GraphTrackpadScrollMode.AlwaysPan)
                    return true;

                GraphTrackpadScrollDevice device = MacGraphTrackpadNative.GetRecentScrollDevice(
                    ScrollDeviceMaxAgeSeconds
                );
                if (device == GraphTrackpadScrollDevice.Trackpad)
                    return true;

                if (device == GraphTrackpadScrollDevice.MouseWheel)
                    return false;

                bool hasHorizontalDelta = Mathf.Abs(evt.delta.x) > 0.001f;
                bool hasFractionalVerticalDelta = !Mathf.Approximately(evt.delta.y, Mathf.Round(evt.delta.y));
                return hasHorizontalDelta || hasFractionalVerticalDelta;
            }
        }
    }
}
