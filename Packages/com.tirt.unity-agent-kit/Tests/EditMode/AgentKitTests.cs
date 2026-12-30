using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Tirt.AgentKit.Editor;
using Tirt.AgentKit.Performance;
using UnityEngine;

namespace Tirt.AgentKit.Tests
{
    public sealed class AgentKitTests
    {
        [Test]
        public void PerformanceCaptureSettings_RejectsInvalidDurationsAndEmptyDir()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new PerformanceCaptureSettings(-1f, 5f, "lbl", "/tmp", PerformanceProfilerLog.Off)
            );
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new PerformanceCaptureSettings(0f, 0f, "lbl", "/tmp", PerformanceProfilerLog.Off)
            );
            Assert.Throws<ArgumentException>(() =>
                new PerformanceCaptureSettings(0f, 5f, "lbl", "  ", PerformanceProfilerLog.Off)
            );
        }

        [Test]
        public void PerformanceCaptureReports_WriteCreatesDirectoryAndSerializesCamelCase()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "TirtPerfTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var settings = new PerformanceCaptureSettings(
                    1f,
                    2f,
                    "smoke test",
                    tempDir,
                    PerformanceProfilerLog.Off
                );
                PerformanceCaptureReport report = PerformanceCaptureReports.Create(
                    PerformanceCaptureSource.Editor,
                    settings,
                    null
                );
                report.Status = PerformanceCaptureStatus.Completed;
                string stem = PerformanceCaptureReports.CreatePathStem(PerformanceCaptureSource.Editor, settings);

                string writtenPath = PerformanceCaptureReports.Write(report, stem);
                Assert.That(writtenPath, Is.Not.Null);
                Assert.That(File.Exists(writtenPath), Is.True);

                string json = File.ReadAllText(writtenPath);
                Assert.That(json, Does.Contain("\"schemaVersion\": 1"));
                Assert.That(json, Does.Contain("\"status\": \"Completed\""));
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void ContractValidator_DetectsLegacyRpcNullFallbackAndUnassignedMixerGroup()
        {
            var issues = new List<string>();
            ProjectContractValidator.ValidateSourceText(
                "[ServerRpc] void Bad() { if (x == null) x = gameObject.AddComponent<AudioSource>(); }",
                "Assets/Scripts/Bad.cs",
                issues
            );
            Assert.That(issues.Count, Is.EqualTo(2));

            var go = new GameObject("DebugOnly_TestAudio");
            try
            {
                go.AddComponent<AudioSource>();
                var sceneIssues = new List<string>();
                ProjectContractValidator.ValidateHierarchy(
                    go,
                    "TestScene",
                    sceneIssues,
                    new ContractValidationOptions { IsReleaseBuild = true }
                );
                Assert.That(sceneIssues.Count, Is.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SceneClassifier_RecognizesStandardSceneNames()
        {
            Assert.That(
                AgentPrefabAuditUtility.ClassifySceneByConventions("Assets/Scenes/MainMenu.unity", "MainMenu"),
                Is.EqualTo("main_menu")
            );
            Assert.That(
                AgentPrefabAuditUtility.ClassifySceneByConventions("Assets/Scenes/Gameplay.unity", "Gameplay"),
                Is.EqualTo("gameplay")
            );
        }
    }
}
