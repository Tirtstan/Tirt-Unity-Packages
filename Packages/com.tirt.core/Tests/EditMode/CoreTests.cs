using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Tirt.Core.Tests
{
    public sealed class CoreTests
    {
        private enum TestStream
        {
            Alpha = 1,
            Beta = 2,
        }

        [ExecuteAlways]
        private sealed class SubclassSingleton : Singleton<SubclassSingleton>
        {
            public bool DestroyHookRan;

            protected override void OnDestroy()
            {
                DestroyHookRan = true;
                base.OnDestroy();
            }
        }

        [TearDown]
        public void TearDown()
        {
            if (SubclassSingleton.Instance != null)
                UnityEngine.Object.DestroyImmediate(SubclassSingleton.Instance.gameObject);
        }

        [Test]
        public void Singleton_VirtualOnDestroy_ClearsInstanceWhenSubclassOverrides()
        {
            var go = new GameObject("SingletonA");
            SubclassSingleton instance = go.AddComponent<SubclassSingleton>();

            Assert.That(SubclassSingleton.Instance, Is.SameAs(instance));

            UnityEngine.Object.DestroyImmediate(go);

            Assert.That(instance.DestroyHookRan, Is.True);
            Assert.That(SubclassSingleton.Instance, Is.Null);
        }

        [Test]
        public void SeededRandomRegistry_ProducesDeterministicIndependentStreams()
        {
            var registryA = new SeededRandomRegistry<TestStream>();
            var registryB = new SeededRandomRegistry<TestStream>();

            registryA.Begin(123456);
            registryB.Begin(123456);

            IRandomSource alphaA = registryA.Get(TestStream.Alpha);
            IRandomSource betaA = registryA.Get(TestStream.Beta);
            IRandomSource alphaB = registryB.Get(TestStream.Alpha);

            int firstAlpha = alphaA.Range(0, 100000);
            int firstBeta = betaA.Range(0, 100000);

            Assert.That(alphaB.Range(0, 100000), Is.EqualTo(firstAlpha));
            Assert.That(firstAlpha, Is.Not.EqualTo(firstBeta));

            Vector2 circle = alphaA.InsideUnitCircle();
            Vector3 sphere = alphaA.InsideUnitSphere();
            Assert.That(circle.sqrMagnitude, Is.LessThanOrEqualTo(1f + 0.0001f));
            Assert.That(sphere.sqrMagnitude, Is.LessThanOrEqualTo(1f + 0.0001f));
        }

        [Test]
        public void SeededRandomRegistry_RejectsZeroSeedAndUninitializedAccess()
        {
            var registry = new SeededRandomRegistry<TestStream>();
            Assert.Throws<InvalidOperationException>(() => registry.Get(TestStream.Alpha));
            Assert.Throws<ArgumentOutOfRangeException>(() => registry.Begin(0));
        }

        [Test]
        public void SeededRandomSource_ShufflePermutesDeterministically()
        {
            var listA = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 };
            var listB = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 };

            new SeededRandomSource(99).Shuffle(listA);
            new SeededRandomSource(99).Shuffle(listB);

            Assert.That(listA, Is.EqualTo(listB));
            Assert.That(listA, Is.EquivalentTo(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
        }

        [Test]
        public void ColorExtensions_ContrastAndPushReachMinimumRatio()
        {
            Assert.That(Color.white.PrefersDarkText(), Is.True);
            Assert.That(Color.black.PrefersDarkText(), Is.False);
            Assert.That(Color.black.ContrastRatio(Color.white), Is.EqualTo(21f).Within(0.1f));

            Color adjusted = new Color(0.5f, 0.5f, 0.5f, 0.8f).PushUntilContrast(Color.black, 4.5f);
            Assert.That(adjusted.ContrastRatio(Color.black), Is.GreaterThanOrEqualTo(4.4f));
            Assert.That(adjusted.a, Is.EqualTo(0.8f).Within(0.001f));

            Color darkened = new Color(0.9f, 0.9f, 0.2f, 1f).DarkenUntilContrast(Color.white, 4.5f);
            Assert.That(darkened.ContrastRatio(Color.white), Is.GreaterThanOrEqualTo(4.4f));
        }

        [Test]
        public void Vector3Extensions_ComponentAndDistanceHelpersWork()
        {
            Vector3 v = new Vector3(1f, -4f, 2f);
            Assert.That(v.WithX(9f), Is.EqualTo(new Vector3(9f, -4f, 2f)));
            Assert.That(v.WithY(5f), Is.EqualTo(new Vector3(1f, 5f, 2f)));
            Assert.That(v.WithZ(7f), Is.EqualTo(new Vector3(1f, -4f, 7f)));
            Assert.That(v.MaxComponent(), Is.EqualTo(2f));
            Assert.That(v.MaxAbsComponent(), Is.EqualTo(4f));
            Assert.That(v.MinAbsComponent(), Is.EqualTo(1f));
            Assert.That(Vector3.zero.SqrDistanceTo(new Vector3(3f, 4f, 0f)), Is.EqualTo(25f));
        }

        [Test]
        public void BuildVersionUtility_StripsMetadataAndSuffixes()
        {
            Assert.That(BuildVersionUtility.StripBuildMetadata("1.2.3-demo+abc1234"), Is.EqualTo("1.2.3-demo"));
            Assert.That(BuildVersionUtility.GetCleanBaseVersion("1.2.3-demo+abc1234"), Is.EqualTo("1.2.3"));
            Assert.That(
                BuildVersionUtility.GetCleanBaseVersion("2.0.0-beta+deadbeef", new[] { "-beta" }),
                Is.EqualTo("2.0.0")
            );
            Assert.That(BuildVersionUtility.GetCleanBaseVersion(""), Is.EqualTo("0.0.0"));
        }

        [Test]
        public void UiTextFormatter_FormatsSmartStringPlurals()
        {
            Assert.That(UiTextFormatter.Format("{0:plural:{} bot|{} bots}", 1), Is.EqualTo("1 bot"));
            Assert.That(UiTextFormatter.Format("{0:plural:{} bot|{} bots}", 3), Is.EqualTo("3 bots"));
        }
    }
}
