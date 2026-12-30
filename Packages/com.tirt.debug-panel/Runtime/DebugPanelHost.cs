using System;
using System.Collections.Generic;
using ImGuiNET;
using Tirt.Core;
using UImGui;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tirt.DebugPanel
{
    /// <summary>
    /// Reusable Dear ImGui (UImGui) runtime debug panel host. Owns window layout, DPI-safe scaling (avoiding
    /// ImGui 1.92 font-atlas thrashing), scroll-wheel amplification, fuzzy search, categorized sidebar, and drawer
    /// discovery from both scene MonoBehaviours and <see cref="DebugPanelRegistry"/>.
    /// </summary>
    public class DebugPanelHost : Singleton<DebugPanelHost>
    {
        private const float AdditionalMouseWheelScale = 49f / 120f;
        private const float MinPanelScale = 0.5f;
        private const float MaxPanelScale = 2.5f;
        private const float DefaultPanelScale = 1.2f;
        private const string SettingsPopupId = "TirtDebugPanelSettings";

        [Header("Window")]
        [SerializeField]
        private string windowTitle = "Debug Panel";

        [SerializeField]
        private Key toggleKey = Key.F8;

        [SerializeField]
        [Tooltip("Prefix used for PlayerPrefs keys storing panel scale and selected tab.")]
        private string prefsPrefix = "TirtDebugPanel_";

        [Header("Built-In Drawers")]
        [SerializeField]
        private bool includeLogViewer = true;

        [SerializeField]
        private bool includePerformanceStats = true;

        [SerializeField]
        private bool includeSceneSwitcher = true;

        [SerializeField]
        [Tooltip("Automatically discover MonoBehaviours implementing IDebugDrawer in loaded scenes.")]
        private bool discoverSceneDrawers = true;

        private readonly List<DebugDrawerRegistration> activeDrawers = new();
        private LogViewerDrawer builtInLogDrawer;
        private PerformanceStatsDrawer builtInPerformanceDrawer;
        private BuiltInSceneSwitcherDrawer builtInSceneDrawer;

        private bool isVisible;
        private float debugPanelScale = DefaultPanelScale;
        private float sliderScaleVal = DefaultPanelScale;
        private float lastActiveScale = -1f;
        private float appliedFontScaleMain = 1f;
        private bool isFirstLayout = true;

        private int selectedDrawerIndex = -1;
        private int lastNotifiedDrawerIndex = -1;
        private string selectedDrawerName = string.Empty;
        private string drawerSearch = string.Empty;

        private string cachedDisplayVersion = string.Empty;
        private float nextVersionRefreshRealtime;

        public bool IsVisible => isVisible;
        public string WindowTitle
        {
            get => windowTitle;
            set => windowTitle = string.IsNullOrWhiteSpace(value) ? "Debug Panel" : value;
        }

        private string ScalePreferenceKey => prefsPrefix + "ScaleMultiplier";
        private string SelectedDrawerPreferenceKey => prefsPrefix + "SelectedDrawer";

        private float ActiveScale => Mathf.Clamp(debugPanelScale * (Screen.height / 1080f), 0.4f, 4.0f);

        protected override void Awake()
        {
            base.Awake();
            if (Instance != this)
                return;

            DebugLogBuffer.EnsureSubscribed();
            debugPanelScale = PlayerPrefs.GetFloat(ScalePreferenceKey, DefaultPanelScale);
            sliderScaleVal = debugPanelScale;
            selectedDrawerName = PlayerPrefs.GetString(SelectedDrawerPreferenceKey, string.Empty);

            if (includeLogViewer)
                builtInLogDrawer = new LogViewerDrawer();
            if (includePerformanceStats)
                builtInPerformanceDrawer = new PerformanceStatsDrawer();
            if (includeSceneSwitcher)
                builtInSceneDrawer = new BuiltInSceneSwitcherDrawer();
        }

        protected virtual void OnEnable()
        {
            UImGuiUtility.Layout += OnLayout;
            DebugPanelRegistry.Changed += OnRegistryChanged;
        }

        protected virtual void OnDisable()
        {
            UImGuiUtility.Layout -= OnLayout;
            DebugPanelRegistry.Changed -= OnRegistryChanged;
        }

        protected override void OnDestroy()
        {
            UImGuiUtility.Layout -= OnLayout;
            DebugPanelRegistry.Changed -= OnRegistryChanged;
            base.OnDestroy();
        }

        protected virtual void Update()
        {
            if (isVisible)
                QueueAdditionalMouseWheelInput();

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (toggleKey != Key.None && keyboard[toggleKey].wasPressedThisFrame)
                SetPanelVisibility(!isVisible);

            IReadOnlyList<DebugHotkeyRegistration> hotkeys = DebugPanelRegistry.RegisteredHotkeys;
            for (int i = 0; i < hotkeys.Count; i++)
            {
                DebugHotkeyRegistration hk = hotkeys[i];
                if (hk.Key == Key.None)
                    continue;

                if (hk.RequireCtrl && !keyboard.ctrlKey.isPressed)
                    continue;

                if (!keyboard[hk.Key].wasPressedThisFrame)
                    continue;

                if (hk.CanRun == null || hk.CanRun())
                    hk.Action?.Invoke();
            }
        }

        public void SetPanelVisibility(bool visible)
        {
            if (isVisible == visible)
                return;

            isVisible = visible;
            if (isVisible)
            {
                isFirstLayout = true;
                lastActiveScale = -1f;
                RefreshDrawers();
            }
        }

        public void SelectDrawerByName(string tabName)
        {
            int index = FindDrawerIndex(tabName);
            if (index >= 0)
                SelectDrawer(index);
        }

        public void RefreshDrawers()
        {
            string preferredName = selectedDrawerName;
            activeDrawers.Clear();

            if (discoverSceneDrawers)
            {
                MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>();
                for (int i = 0; i < behaviours.Length; i++)
                {
                    if (behaviours[i] is IDebugDrawer sceneDrawer)
                        AddUniqueDrawer(sceneDrawer);
                }
            }

            IReadOnlyList<DebugDrawerRegistration> registered = DebugPanelRegistry.RegisteredDrawers;
            for (int i = 0; i < registered.Count; i++)
                AddUniqueRegistration(registered[i]);

            if (builtInLogDrawer != null && FindDrawerByNameInActive(builtInLogDrawer.DebugTabName) < 0)
                AddUniqueDrawer(builtInLogDrawer);
            if (builtInPerformanceDrawer != null && FindDrawerByNameInActive(builtInPerformanceDrawer.DebugTabName) < 0)
                AddUniqueDrawer(builtInPerformanceDrawer);
            if (builtInSceneDrawer != null && FindDrawerByNameInActive(builtInSceneDrawer.DebugTabName) < 0)
                AddUniqueDrawer(builtInSceneDrawer);

            activeDrawers.Sort(CompareRegistrations);
            lastNotifiedDrawerIndex = -1;

            selectedDrawerIndex = FindDrawerIndex(preferredName);
            if (selectedDrawerIndex < 0)
                selectedDrawerIndex = activeDrawers.Count > 0 ? 0 : -1;
            if (selectedDrawerIndex >= 0)
                selectedDrawerName = activeDrawers[selectedDrawerIndex].Drawer.DebugTabName;
        }

        private void OnRegistryChanged()
        {
            if (isVisible)
                RefreshDrawers();
        }

        private void AddUniqueDrawer(IDebugDrawer drawer)
        {
            if (drawer == null)
                return;

            for (int i = 0; i < activeDrawers.Count; i++)
            {
                if (ReferenceEquals(activeDrawers[i].Drawer, drawer))
                    return;
            }

            (string category, int order, string description) = DebugPanelRegistry.ResolveMetadata(drawer);
            activeDrawers.Add(new DebugDrawerRegistration(drawer, category, order, description));
        }

        private void AddUniqueRegistration(DebugDrawerRegistration registration)
        {
            if (registration.Drawer == null)
                return;

            for (int i = 0; i < activeDrawers.Count; i++)
            {
                if (ReferenceEquals(activeDrawers[i].Drawer, registration.Drawer))
                    return;
            }

            activeDrawers.Add(registration);
        }

        private int FindDrawerByNameInActive(string tabName)
        {
            for (int i = 0; i < activeDrawers.Count; i++)
            {
                if (string.Equals(activeDrawers[i].Drawer.DebugTabName, tabName, StringComparison.Ordinal))
                    return i;
            }

            return -1;
        }

        private static int CompareRegistrations(DebugDrawerRegistration a, DebugDrawerRegistration b)
        {
            int catOrderA = DebugPanelRegistry.GetCategoryOrder(a.Category);
            int catOrderB = DebugPanelRegistry.GetCategoryOrder(b.Category);
            if (catOrderA != catOrderB)
                return catOrderA.CompareTo(catOrderB);

            int catNameCmp = string.Compare(a.Category, b.Category, StringComparison.OrdinalIgnoreCase);
            if (catNameCmp != 0)
                return catNameCmp;

            if (a.Order != b.Order)
                return a.Order.CompareTo(b.Order);

            return string.Compare(a.Drawer.DebugTabName, b.Drawer.DebugTabName, StringComparison.Ordinal);
        }

        private static void QueueAdditionalMouseWheelInput()
        {
            if (Mouse.current == null || UImGuiUtility.Context == null)
                return;

            Vector2 scroll = Mouse.current.scroll.ReadValue() * AdditionalMouseWheelScale;
            if (scroll == Vector2.zero)
                return;

            UImGuiUtility.SetCurrentContext(UImGuiUtility.Context);
            ImGui.GetIO().AddMouseWheelEvent(scroll.x, scroll.y);
        }

        private void OnLayout(UImGui.UImGui _)
        {
            if (!isVisible)
            {
                RestoreDefaultFontScaleIfNeeded();
                return;
            }

            float activeScale = ActiveScale;
            bool scaleChanged = isFirstLayout || Mathf.Abs(activeScale - lastActiveScale) > 0.01f;
            if (scaleChanged)
            {
                ImGui.GetStyle().FontScaleMain = activeScale;
                appliedFontScaleMain = activeScale;
                ImGui.SetNextWindowSize(
                    new System.Numerics.Vector2(760f * activeScale, 520f * activeScale),
                    isFirstLayout ? ImGuiCond.Appearing : ImGuiCond.Always
                );
                lastActiveScale = activeScale;
                isFirstLayout = false;
            }

            bool isOpen = isVisible;
            if (ImGui.Begin(windowTitle, ref isOpen))
                DrawPanelContent(activeScale);
            ImGui.End();

            if (!isOpen)
                SetPanelVisibility(false);
        }

        private void RestoreDefaultFontScaleIfNeeded()
        {
            if (Mathf.Abs(appliedFontScaleMain - 1f) < 0.001f)
                return;

            ImGui.GetStyle().FontScaleMain = 1f;
            appliedFontScaleMain = 1f;
            lastActiveScale = -1f;
        }

        private void DrawPanelContent(float activeScale)
        {
            DrawHeader(activeScale);

            Func<bool> quickBar = DebugPanelRegistry.QuickBarDrawer;
            if (quickBar != null && quickBar() && !string.IsNullOrEmpty(DebugPanelRegistry.QuickBarJumpTab))
                SelectDrawerByName(DebugPanelRegistry.QuickBarJumpTab);

            ImGui.Separator();

            DrawDrawerList(activeScale);
            ImGui.SameLine();
            DrawSelectedDrawer();
        }

        private void DrawHeader(float activeScale)
        {
            if (Time.realtimeSinceStartup >= nextVersionRefreshRealtime)
            {
                Func<string> versionProv = DebugPanelRegistry.VersionProvider;
                cachedDisplayVersion = versionProv != null ? versionProv() : Application.version;
                nextVersionRefreshRealtime = Time.realtimeSinceStartup + 1f;
            }

            Func<(string Text, System.Numerics.Vector4 Color)> badgeProvider = DebugPanelRegistry.HeaderBadgeProvider;
            if (badgeProvider != null)
            {
                (string badgeText, System.Numerics.Vector4 badgeColor) = badgeProvider();
                ImGui.TextColored(badgeColor, badgeText);
                ImGui.SameLine();
            }

            ImGui.TextDisabled($"v{cachedDisplayVersion}   {toggleKey} closes the panel");

            ImGui.SameLine();
            if (ImGui.SmallButton("Settings"))
                ImGui.OpenPopup(SettingsPopupId);

            if (ImGui.BeginPopup(SettingsPopupId))
            {
                DrawSettings(activeScale);
                ImGui.EndPopup();
            }
        }

        private void DrawSettings(float activeScale)
        {
            ImGui.TextColored(DebugPanelUi.Accent, "Panel");

            ImGui.Text("Scale");
            ImGui.SameLine();
            if (ImGui.Button("-"))
                SavePanelScale(debugPanelScale - 0.1f);

            ImGui.SameLine();
            ImGui.SetNextItemWidth(100f * activeScale);
            if (ImGui.SliderFloat("##ScaleSlider", ref sliderScaleVal, MinPanelScale, MaxPanelScale, "%.2f"))
                debugPanelScale = sliderScaleVal;

            if (ImGui.IsItemDeactivatedAfterEdit())
                SavePanelScale(sliderScaleVal);

            ImGui.SameLine();
            if (ImGui.Button("+"))
                SavePanelScale(debugPanelScale + 0.1f);

            IReadOnlyList<Action> customSections = DebugPanelRegistry.RegisteredSettingsSections;
            for (int i = 0; i < customSections.Count; i++)
                customSections[i]?.Invoke();
        }

        private void SavePanelScale(float scale)
        {
            debugPanelScale = Mathf.Clamp(scale, MinPanelScale, MaxPanelScale);
            sliderScaleVal = debugPanelScale;
            PlayerPrefs.SetFloat(ScalePreferenceKey, debugPanelScale);
            PlayerPrefs.Save();
        }

        private void DrawDrawerList(float activeScale)
        {
            float listWidth = 210f * activeScale;
            if (ImGui.BeginChild("ListChild", new System.Numerics.Vector2(listWidth, 0f), ImGuiChildFlags.Borders))
            {
                ImGui.SetNextItemWidth(-1f);
                ImGui.InputTextWithHint("##DrawerSearch", "Find a tool...", ref drawerSearch, 64);

                if (ImGui.Button("Refresh tools"))
                    RefreshDrawers();

                ImGui.Separator();

                string previousCategory = null;
                bool foundAny = false;
                for (int i = 0; i < activeDrawers.Count; i++)
                {
                    DebugDrawerRegistration reg = activeDrawers[i];
                    if (!MatchesSearch(reg, drawerSearch))
                        continue;

                    foundAny = true;
                    if (!string.Equals(reg.Category, previousCategory, StringComparison.OrdinalIgnoreCase))
                    {
                        if (previousCategory != null)
                            ImGui.Spacing();

                        ImGui.TextDisabled(reg.Category.ToUpperInvariant());
                        previousCategory = reg.Category;
                    }

                    ImGui.PushID(i);
                    if (ImGui.Selectable(reg.Drawer.DebugTabName, i == selectedDrawerIndex))
                        SelectDrawer(i);
                    ImGui.PopID();
                }

                if (!foundAny)
                    ImGui.TextDisabled("No matching tools.");
            }

            ImGui.EndChild();
        }

        private void DrawSelectedDrawer()
        {
            if (ImGui.BeginChild("ContentChild", new System.Numerics.Vector2(0f, 0f), ImGuiChildFlags.Borders))
            {
                if (selectedDrawerIndex >= 0 && selectedDrawerIndex < activeDrawers.Count)
                {
                    DebugDrawerRegistration reg = activeDrawers[selectedDrawerIndex];
                    if (selectedDrawerIndex != lastNotifiedDrawerIndex)
                    {
                        lastNotifiedDrawerIndex = selectedDrawerIndex;
                        if (reg.Drawer is IDebugDrawerTabLifecycle lifecycle)
                            lifecycle.OnDebugTabOpened();
                    }

                    ImGui.TextColored(DebugPanelUi.Accent, reg.Drawer.DebugTabName);
                    if (!string.IsNullOrWhiteSpace(reg.Description))
                        ImGui.TextDisabled(reg.Description);
                    ImGui.Separator();
                    reg.Drawer.DrawDebugImGui();
                }
            }

            ImGui.EndChild();
        }

        private void SelectDrawer(int index)
        {
            if (index < 0 || index >= activeDrawers.Count)
                return;

            selectedDrawerIndex = index;
            selectedDrawerName = activeDrawers[index].Drawer.DebugTabName;
            PlayerPrefs.SetString(SelectedDrawerPreferenceKey, selectedDrawerName);
            PlayerPrefs.Save();
        }

        private int FindDrawerIndex(string drawerName)
        {
            if (string.IsNullOrEmpty(drawerName))
                return -1;

            for (int i = 0; i < activeDrawers.Count; i++)
            {
                if (string.Equals(activeDrawers[i].Drawer.DebugTabName, drawerName, StringComparison.Ordinal))
                    return i;
            }

            return -1;
        }

        private static bool MatchesSearch(DebugDrawerRegistration reg, string search)
        {
            if (string.IsNullOrWhiteSpace(search))
                return true;

            string filter = search.Trim();
            return reg.Drawer.DebugTabName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || reg.Category.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || reg.Description.Contains(filter, StringComparison.OrdinalIgnoreCase);
        }
    }
}
