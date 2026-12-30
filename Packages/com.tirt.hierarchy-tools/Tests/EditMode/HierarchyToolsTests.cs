using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tirt.HierarchyTools.Tests
{
    public sealed class HierarchyToolsTests
    {
        [Test]
        public void SceneSwitcherStyleSheet_LoadsFromPackagePath()
        {
            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(HierarchySceneSwitcherPopup.StyleSheetPath);
            Assert.That(sheet, Is.Not.Null, $"Expected stylesheet at '{HierarchySceneSwitcherPopup.StyleSheetPath}'.");
        }

        [Test]
        public void PrefabIcons_DefaultFiltersExcludeTransformAndMeshFilter()
        {
            Assert.That(HierarchyPrefabIcons.Settings, Is.Not.Null);
            Assert.That(HierarchyPrefabIcons.IsExcludedType(typeof(Transform)), Is.True);
            Assert.That(HierarchyPrefabIcons.IsExcludedType(typeof(MeshFilter)), Is.True);
        }

        [Test]
        public void MoveComponentToTop_MovesTargetDirectlyUnderTransform()
        {
            var go = new GameObject("MoveTest");
            try
            {
                go.AddComponent<BoxCollider>();
                Rigidbody rb = go.AddComponent<Rigidbody>();

                MoveComponentToTopUtility.MoveComponentToTop(rb);

                Component[] components = go.GetComponents<Component>();
                Assert.That(components[0], Is.InstanceOf<Transform>());
                Assert.That(components[1], Is.SameAs(rb));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
