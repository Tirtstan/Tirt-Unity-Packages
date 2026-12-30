using Unity.Hierarchy;
using Unity.Hierarchy.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Tirt.HierarchyTools
{
    [InitializeOnLoad]
    [NoAutoStaticsCleanup]
    public static class HierarchySceneSwitcher
    {
        private const string ButtonName = "tirt-scene-switcher-btn";

        static HierarchySceneSwitcher()
        {
            HierarchyWindow.BindViewItem -= OnBindViewItem;
            HierarchyWindow.BindViewItem += OnBindViewItem;
            HierarchyWindow.UnbindViewItem -= OnUnbindViewItem;
            HierarchyWindow.UnbindViewItem += OnUnbindViewItem;

            EditorApplication.delayCall += RefreshAllOpenWindows;
        }

        private static void OnBindViewItem(HierarchyWindow window, HierarchyView view, HierarchyViewItem item) =>
            UpdateItem(window, item);

        private static void OnUnbindViewItem(HierarchyWindow window, HierarchyView view, HierarchyViewItem item) =>
            RemoveButton(item);

        private static void RefreshAllOpenWindows()
        {
            HierarchyWindow[] windows = Resources.FindObjectsOfTypeAll<HierarchyWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                HierarchyWindow window = windows[i];
                if (window == null || window.View == null)
                    continue;

                window.View.Query<HierarchyViewItem>().ForEach(item => UpdateItem(window, item));
            }
        }

        private static void UpdateItem(HierarchyWindow window, HierarchyViewItem item)
        {
            if (item == null || item.LeftCustomContainer == null)
                return;

            if (item.Handler is not HierarchySceneHandler sceneHandler)
            {
                RemoveButton(item);
                return;
            }

            HierarchyNode node = item.Node;
            Scene scene = sceneHandler.GetScene(in node);
            if (!scene.IsValid() || scene.name == "DontDestroyOnLoad")
            {
                RemoveButton(item);
                return;
            }

            Button button = item.LeftCustomContainer.Q<Button>(ButtonName);
            if (button == null)
            {
                button = CreateSwitcherButton();
                item.LeftCustomContainer.Add(button);
            }

            button.userData = window;
        }

        private static void RemoveButton(HierarchyViewItem item)
        {
            if (item == null || item.LeftCustomContainer == null)
                return;

            Button button = item.LeftCustomContainer.Q<Button>(ButtonName);
            if (button != null)
                button.RemoveFromHierarchy();
        }

        private static Button CreateSwitcherButton()
        {
            var button = new Button
            {
                name = ButtonName,
                text = "\u25BE",
                tooltip = "Quick Scene Switcher — click to switch scenes or pin favorites",
                focusable = false,
            };

            button.style.height = 15f;
            button.style.minWidth = 18f;
            button.style.paddingLeft = 4f;
            button.style.paddingRight = 4f;
            button.style.paddingTop = 0f;
            button.style.paddingBottom = 0f;
            button.style.marginLeft = 5f;
            button.style.marginRight = 2f;
            button.style.marginTop = 0f;
            button.style.marginBottom = 0f;
            button.style.fontSize = 10f;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.style.borderTopLeftRadius = 3f;
            button.style.borderTopRightRadius = 3f;
            button.style.borderBottomLeftRadius = 3f;
            button.style.borderBottomRightRadius = 3f;
            button.style.borderTopWidth = 1f;
            button.style.borderRightWidth = 1f;
            button.style.borderBottomWidth = 1f;
            button.style.borderLeftWidth = 1f;
            ApplyButtonColors(button, false);

            button.RegisterCallback<PointerEnterEvent>(_ => ApplyButtonColors(button, true));
            button.RegisterCallback<PointerLeaveEvent>(_ => ApplyButtonColors(button, false));
            button.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button == 0)
                    evt.StopPropagation();
            });
            button.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.button == 0)
                    evt.StopPropagation();
            });

            button.clicked += () =>
            {
                Rect worldBound = button.worldBound;
                Vector2 screenPos =
                    button.userData is HierarchyWindow window && window != null
                        ? window.position.position + worldBound.position
                        : GUIUtility.GUIToScreenPoint(worldBound.position);
                var screenRect = new Rect(screenPos, worldBound.size);
                HierarchySceneSwitcherPopup.Show(screenRect);
            };

            return button;
        }

        private static void ApplyButtonColors(Button button, bool hovered)
        {
            if (EditorGUIUtility.isProSkin)
            {
                button.style.backgroundColor = hovered ? new Color(1f, 1f, 1f, 0.14f) : new Color(1f, 1f, 1f, 0.05f);
                button.style.borderTopColor = hovered ? new Color(1f, 1f, 1f, 0.28f) : new Color(1f, 1f, 1f, 0.12f);
                button.style.borderRightColor = button.style.borderTopColor;
                button.style.borderBottomColor = button.style.borderTopColor;
                button.style.borderLeftColor = button.style.borderTopColor;
                button.style.color = hovered
                    ? new Color(0.95f, 0.96f, 0.98f, 1f)
                    : new Color(0.75f, 0.78f, 0.84f, 0.9f);
            }
            else
            {
                button.style.backgroundColor = hovered ? new Color(0f, 0f, 0f, 0.12f) : new Color(0f, 0f, 0f, 0.04f);
                button.style.borderTopColor = hovered ? new Color(0f, 0f, 0f, 0.28f) : new Color(0f, 0f, 0f, 0.14f);
                button.style.borderRightColor = button.style.borderTopColor;
                button.style.borderBottomColor = button.style.borderTopColor;
                button.style.borderLeftColor = button.style.borderTopColor;
                button.style.color = hovered
                    ? new Color(0.10f, 0.12f, 0.16f, 1f)
                    : new Color(0.28f, 0.30f, 0.34f, 0.9f);
            }
        }
    }
}
