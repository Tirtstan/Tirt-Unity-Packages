using UnityEditor;
using UnityEngine;

namespace Tirt.GraphTrackpad
{
    /// <summary>Which <see cref="UnityEditor.Experimental.GraphView.GraphView"/> windows receive trackpad navigation.</summary>
    public enum GraphTrackpadTargetScope
    {
        AllGraphViews = 0,
        ShaderGraphOnly = 1,
    }

    /// <summary>How scroll events are routed between panning and zooming in graph windows.</summary>
    public enum GraphTrackpadScrollMode
    {
        AutoTrackpadPanMouseZoom = 0,
        AlwaysPan = 1,
    }

    /// <summary>
    /// Per-user settings for trackpad panning and pinch-to-zoom in Shader Graph and other GraphView windows.
    /// Saved under <c>UserSettings/</c> so individual preferences never dirty version control.
    /// </summary>
    [FilePath("UserSettings/TirtGraphTrackpadSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class GraphTrackpadSettings : ScriptableSingleton<GraphTrackpadSettings>
    {
        [Header("General")]
        [SerializeField]
        [Tooltip("Enable natural trackpad panning and pinch-to-zoom in GraphView windows such as Shader Graph.")]
        private bool enabled = true;

        [SerializeField]
        [Tooltip("Apply trackpad navigation to all GraphView windows or only Shader Graph windows.")]
        private GraphTrackpadTargetScope targetScope = GraphTrackpadTargetScope.AllGraphViews;

        [Header("Two-Finger Pan")]
        [SerializeField]
        [Tooltip(
            "Auto detects macOS trackpad vs physical mouse wheel (trackpad pans, mouse wheel zooms). "
                + "Always Pan treats all unmodified scroll events as panning."
        )]
        private GraphTrackpadScrollMode scrollMode = GraphTrackpadScrollMode.AutoTrackpadPanMouseZoom;

        [SerializeField]
        [Range(2f, 60f)]
        [Tooltip("Pixels panned per unit of UIElements scroll delta.")]
        private float panSpeed = 16f;

        [SerializeField]
        [Tooltip("Flip two-finger pan direction if you prefer non-natural scrolling in graph views.")]
        private bool invertPanDirection;

        [Header("Zoom")]
        [SerializeField]
        [Tooltip("Enable native macOS two-finger pinch-to-zoom centered on the cursor.")]
        private bool enablePinchZoom = true;

        [SerializeField]
        [Range(0.2f, 4f)]
        [Tooltip("Multiplier applied to macOS trackpad pinch magnification gestures.")]
        private float pinchZoomSensitivity = 1f;

        [SerializeField]
        [Tooltip("Allow holding Cmd (macOS) or Ctrl while scrolling to zoom smoothly around the cursor.")]
        private bool enableModifierScrollZoom = true;

        [SerializeField]
        [Range(0.01f, 0.3f)]
        [Tooltip("Zoom sensitivity when holding Cmd or Ctrl while scrolling.")]
        private float modifierZoomSensitivity = 0.06f;

        public bool Enabled => enabled;
        public GraphTrackpadTargetScope TargetScope => targetScope;
        public GraphTrackpadScrollMode ScrollMode => scrollMode;
        public float PanSpeed => panSpeed;
        public bool InvertPanDirection => invertPanDirection;
        public bool EnablePinchZoom => enablePinchZoom;
        public float PinchZoomSensitivity => pinchZoomSensitivity;
        public bool EnableModifierScrollZoom => enableModifierScrollZoom;
        public float ModifierZoomSensitivity => modifierZoomSensitivity;

        public void ResetToDefaults()
        {
            enabled = true;
            targetScope = GraphTrackpadTargetScope.AllGraphViews;
            scrollMode = GraphTrackpadScrollMode.AutoTrackpadPanMouseZoom;
            panSpeed = 16f;
            invertPanDirection = false;
            enablePinchZoom = true;
            pinchZoomSensitivity = 1f;
            enableModifierScrollZoom = true;
            modifierZoomSensitivity = 0.06f;
            SaveSettings();
        }

        public void SaveSettings() => Save(true);
    }
}
