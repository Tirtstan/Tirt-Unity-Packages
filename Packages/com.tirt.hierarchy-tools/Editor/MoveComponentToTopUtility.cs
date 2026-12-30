using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Tirt.HierarchyTools
{
    /// <summary>
    /// Adds a "Move to Top" option to the component context menu, moving the component directly beneath Transform.
    /// </summary>
    public static class MoveComponentToTopUtility
    {
        private const string MenuPath = "CONTEXT/Component/Move to Top";

        [MenuItem(MenuPath, priority = 501)]
        private static void MoveToTop(MenuCommand command)
        {
            if (command.context is not Component component || component is Transform)
                return;

            MoveComponentToTop(component);
        }

        [MenuItem(MenuPath, validate = true)]
        private static bool MoveToTopValidate(MenuCommand command)
        {
            if (command.context is Transform)
                return false;

            if (command.context is Component component)
            {
                Component[] components = component.gameObject.GetComponents<Component>();
                for (int i = 0; i < components.Length; i++)
                {
                    if (components[i] == component)
                        return i > 1;
                }
            }

            return true;
        }

        public static void MoveComponentToTop(Component component)
        {
            if (component == null)
                return;

            Undo.SetCurrentGroupName("Move Component To Top");
            int undoGroup = Undo.GetCurrentGroup();

            while (ComponentUtility.MoveComponentUp(component)) { }

            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.SetDirty(component.gameObject);
        }
    }
}
