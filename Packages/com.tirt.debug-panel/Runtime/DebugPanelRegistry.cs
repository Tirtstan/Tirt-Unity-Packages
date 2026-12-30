using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tirt.DebugPanel
{
    /// <summary>Registration entry describing one debug drawer tab inside <see cref="DebugPanelHost"/>.</summary>
    public readonly struct DebugDrawerRegistration
    {
        public readonly IDebugDrawer Drawer;
        public readonly string Category;
        public readonly int Order;
        public readonly string Description;

        public DebugDrawerRegistration(IDebugDrawer drawer, string category, int order, string description)
        {
            Drawer = drawer;
            Category = string.IsNullOrWhiteSpace(category) ? "Tools" : category.Trim();
            Order = order;
            Description = description ?? string.Empty;
        }
    }

    /// <summary>Custom keyboard shortcut handled while <see cref="DebugPanelHost"/> is active.</summary>
    public readonly struct DebugHotkeyRegistration
    {
        public readonly Key Key;
        public readonly bool RequireCtrl;
        public readonly Func<bool> CanRun;
        public readonly Action Action;

        public DebugHotkeyRegistration(Key key, bool requireCtrl, Func<bool> canRun, Action action)
        {
            Key = key;
            RequireCtrl = requireCtrl;
            CanRun = canRun;
            Action = action;
        }
    }

    /// <summary>
    /// Central zero-coupling registry for runtime debug tabs, header badges, quick-bars, settings sections, and
    /// hotkeys. Automatically resets between Play Mode runs when Domain Reload is disabled.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class DebugPanelRegistry
    {
        private static readonly List<DebugDrawerRegistration> Drawers = new();
        private static readonly Dictionary<string, int> CategoryOrder = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<Action> SettingsSections = new();
        private static readonly List<DebugHotkeyRegistration> Hotkeys = new();

        private static Func<(string Text, System.Numerics.Vector4 Color)> headerBadgeProvider;
        private static Func<string> versionProvider;
        private static Func<bool> quickBarDrawer;
        private static string quickBarJumpTab;
        private static Func<IDebugDrawer, (string Category, int Order, string Description)?> metadataResolver;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Clear();
        }

        public static void Clear()
        {
            Drawers.Clear();
            CategoryOrder.Clear();
            SettingsSections.Clear();
            Hotkeys.Clear();
            headerBadgeProvider = null;
            versionProvider = null;
            quickBarDrawer = null;
            quickBarJumpTab = null;
            metadataResolver = null;
            Changed = null;
        }

        public static void SetCategoryOrder(params string[] categoriesInOrder)
        {
            CategoryOrder.Clear();
            if (categoriesInOrder == null)
                return;

            for (int i = 0; i < categoriesInOrder.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(categoriesInOrder[i]))
                    CategoryOrder[categoriesInOrder[i].Trim()] = i;
            }

            Changed?.Invoke();
        }

        public static int GetCategoryOrder(string category)
        {
            if (string.IsNullOrWhiteSpace(category))
                return int.MaxValue;

            return CategoryOrder.TryGetValue(category.Trim(), out int order) ? order : int.MaxValue - 1;
        }

        public static void Register(
            IDebugDrawer drawer,
            string category = null,
            int? order = null,
            string description = null
        )
        {
            if (drawer == null)
                return;

            for (int i = 0; i < Drawers.Count; i++)
            {
                if (ReferenceEquals(Drawers[i].Drawer, drawer))
                    return;
            }

            (string resolvedCat, int resolvedOrder, string resolvedDesc) = ResolveMetadata(drawer);
            Drawers.Add(
                new DebugDrawerRegistration(
                    drawer,
                    string.IsNullOrWhiteSpace(category) ? resolvedCat : category,
                    order ?? resolvedOrder,
                    description ?? resolvedDesc
                )
            );
            Changed?.Invoke();
        }

        public static void Unregister(IDebugDrawer drawer)
        {
            if (drawer == null)
                return;

            for (int i = Drawers.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(Drawers[i].Drawer, drawer))
                {
                    Drawers.RemoveAt(i);
                    Changed?.Invoke();
                }
            }
        }

        public static void SetMetadataResolver(
            Func<IDebugDrawer, (string Category, int Order, string Description)?> resolver
        )
        {
            metadataResolver = resolver;
            Changed?.Invoke();
        }

        public static void SetHeaderBadgeProvider(Func<(string Text, System.Numerics.Vector4 Color)> provider) =>
            headerBadgeProvider = provider;

        public static void SetVersionProvider(Func<string> provider) => versionProvider = provider;

        public static void SetQuickBar(Func<bool> drawQuickBar, string jumpToTabName)
        {
            quickBarDrawer = drawQuickBar;
            quickBarJumpTab = jumpToTabName;
        }

        public static void RegisterSettingsSection(Action drawSection)
        {
            if (drawSection == null || SettingsSections.Contains(drawSection))
                return;

            SettingsSections.Add(drawSection);
        }

        public static void UnregisterSettingsSection(Action drawSection)
        {
            if (drawSection != null)
                SettingsSections.Remove(drawSection);
        }

        public static void RegisterHotkey(Key key, Func<bool> canRun, Action action, bool requireCtrl = false)
        {
            if (action == null)
                return;

            Hotkeys.Add(new DebugHotkeyRegistration(key, requireCtrl, canRun, action));
        }

        public static void ClearHotkeys() => Hotkeys.Clear();

        public static (string Category, int Order, string Description) ResolveMetadata(IDebugDrawer drawer)
        {
            if (drawer == null)
                return ("Tools", 0, string.Empty);

            if (metadataResolver != null)
            {
                (string Category, int Order, string Description)? custom = metadataResolver(drawer);
                if (custom.HasValue)
                    return custom.Value;
            }

            object[] attrs = drawer.GetType().GetCustomAttributes(typeof(DebugDrawerAttribute), inherit: true);
            if (attrs.Length > 0 && attrs[0] is DebugDrawerAttribute attr)
                return (attr.Category, attr.Order, attr.Description);

            return ("Tools", 0, string.Empty);
        }

        internal static IReadOnlyList<DebugDrawerRegistration> RegisteredDrawers => Drawers;
        internal static IReadOnlyList<Action> RegisteredSettingsSections => SettingsSections;
        internal static IReadOnlyList<DebugHotkeyRegistration> RegisteredHotkeys => Hotkeys;
        internal static Func<(string Text, System.Numerics.Vector4 Color)> HeaderBadgeProvider => headerBadgeProvider;
        internal static Func<string> VersionProvider => versionProvider;
        internal static Func<bool> QuickBarDrawer => quickBarDrawer;
        internal static string QuickBarJumpTab => quickBarJumpTab;
    }
}
