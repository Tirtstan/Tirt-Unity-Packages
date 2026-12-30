using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tirt.HierarchyTools
{
    /// <summary>Editor utilities for finding and removing missing script references in prefabs and scenes.</summary>
    public static class PrefabValidator
    {
        [MenuItem("Tools/Tirt/Validation/Validate Prefabs")]
        public static void Validate()
        {
            Debug.Log("--- Prefab Validation Start ---");

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            int missingCount = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                    continue;

                Component[] components = prefab.GetComponentsInChildren<Component>(true);
                foreach (Component c in components)
                {
                    if (c == null)
                    {
                        Debug.LogError($"Prefab '{prefab.name}' at '{path}' has a MISSING script component!", prefab);
                        missingCount++;
                        break;
                    }
                }
            }

            Debug.Log(
                $"--- Prefab Validation End. Scanned {guids.Length} prefabs. Found {missingCount} with missing scripts. ---"
            );
        }

        [MenuItem("Tools/Tirt/Validation/Inspect Missing Scripts Details")]
        public static void InspectDetails()
        {
            Debug.Log("--- Missing Scripts Detailed Inspection Start ---");

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                    continue;

                bool printedHeader = false;
                Transform[] transforms = prefab.GetComponentsInChildren<Transform>(true);
                foreach (Transform t in transforms)
                {
                    Component[] components = t.GetComponents<Component>();
                    for (int i = 0; i < components.Length; i++)
                    {
                        if (components[i] == null)
                        {
                            if (!printedHeader)
                            {
                                Debug.LogWarning($"\nDetail for prefab: '{prefab.name}' at '{path}'", prefab);
                                printedHeader = true;
                            }

                            Debug.LogError(
                                $"  MISSING component at index {i} on GameObject '{GetHierarchyPath(t)}'",
                                prefab
                            );
                        }
                    }
                }
            }

            Debug.Log("--- Detailed Inspection End ---");
        }

        [MenuItem("Tools/Tirt/Validation/Remove Missing Scripts From All Prefabs")]
        public static void RemoveMissingScriptsFromPrefabs()
        {
            Debug.Log("--- Removing Missing Scripts From All Prefabs Start ---");

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            int totalRemoved = 0;
            int modifiedPrefabsCount = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefabRoot = PrefabUtility.LoadPrefabContents(path);
                if (prefabRoot == null)
                    continue;

                int removed = 0;
                Transform[] allTransforms = prefabRoot.GetComponentsInChildren<Transform>(true);
                foreach (Transform t in allTransforms)
                {
                    if (t != null)
                        removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                }

                if (removed > 0)
                {
                    Debug.Log($"Removed {removed} missing script(s) from prefab '{prefabRoot.name}' at '{path}'");
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, path);
                    totalRemoved += removed;
                    modifiedPrefabsCount++;
                }

                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            if (totalRemoved > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log(
                $"--- Completed. Removed {totalRemoved} missing scripts across {modifiedPrefabsCount} prefabs. ---"
            );
        }

        [MenuItem("Tools/Tirt/Validation/Remove Missing Scripts From Active Scene")]
        public static void RemoveMissingScriptsFromActiveScene()
        {
            Debug.Log("--- Removing Missing Scripts From Active Scene Start ---");
            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] rootObjects = activeScene.GetRootGameObjects();
            int totalRemoved = 0;

            foreach (GameObject root in rootObjects)
            {
                int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
                if (removed > 0)
                {
                    Debug.Log(
                        $"Removed {removed} missing script(s) from GameObject '{root.name}' or its children in the scene."
                    );
                    totalRemoved += removed;
                }
            }

            if (totalRemoved > 0)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                Debug.Log($"--- Completed. Removed {totalRemoved} missing scripts from active scene. ---");
            }
            else
            {
                Debug.Log("--- Completed. No missing scripts found in active scene. ---");
            }
        }

        [MenuItem("Tools/Tirt/Validation/Validate Scene Scripts")]
        public static void ValidateScene()
        {
            Debug.Log("--- Scene Validation Start ---");
            GameObject[] rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();
            int missingCount = 0;

            foreach (GameObject root in rootObjects)
            {
                Component[] components = root.GetComponentsInChildren<Component>(true);
                foreach (Component c in components)
                {
                    if (c == null)
                    {
                        Debug.LogError(
                            $"Scene GameObject '{root.name}' or one of its children has a MISSING script component!",
                            root
                        );
                        missingCount++;
                    }
                }
            }

            Debug.Log($"--- Scene Validation End. Found {missingCount} missing script references. ---");
        }

        private static string GetHierarchyPath(Transform t) =>
            t.parent == null ? t.name : GetHierarchyPath(t.parent) + "/" + t.name;
    }
}
