using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;

namespace Tirt.SteamPipe.Tests
{
    public sealed class SteamPipeTests
    {
        [Test]
        public void ContentSanitizer_RemovesDoNotShipFoldersAndRootIniWhileKeepingNestedData()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "TirtSteamPipeTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                string doNotShip = Path.Combine(tempDir, "Game_BurstDebugInformation_DoNotShip");
                string nestedData = Path.Combine(tempDir, "Game_Data");
                Directory.CreateDirectory(doNotShip);
                Directory.CreateDirectory(nestedData);
                File.WriteAllText(Path.Combine(doNotShip, "debug.pdb"), "pdb");
                File.WriteAllText(Path.Combine(tempDir, "imgui.ini"), "[Window]");
                File.WriteAllText(Path.Combine(tempDir, "Game.exe"), "exe");
                File.WriteAllText(Path.Combine(nestedData, "keep.ini"), "keep");

                SteamPipeSanitizeScan scan = SteamPipeContentSanitizer.Scan(tempDir);
                Assert.That(scan.DoNotShipDirectories.Count, Is.EqualTo(1));
                Assert.That(scan.IniFiles.Count, Is.EqualTo(1));

                SteamPipeSanitizeResult result = SteamPipeContentSanitizer.Sanitize(tempDir);
                Assert.That(result.Succeeded, Is.True);
                Assert.That(Directory.Exists(doNotShip), Is.False);
                Assert.That(File.Exists(Path.Combine(tempDir, "imgui.ini")), Is.False);
                Assert.That(File.Exists(Path.Combine(tempDir, "Game.exe")), Is.True);
                Assert.That(File.Exists(Path.Combine(nestedData, "keep.ini")), Is.True);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void VdfGenerator_RejectsDefaultBranchAndFormatsPreviewVsBeta()
        {
            Assert.That(SteamPipeVdfGenerator.ValidateBranchAndDescription("default", "1.0.0", out _), Is.False);
            Assert.That(SteamPipeVdfGenerator.ValidateBranchAndDescription("beta", "1.0.0", out _), Is.True);

            var previewRequest = new SteamPipeUploadRequest(
                "/steamcmd",
                "builder",
                123456,
                123457,
                @"C:\Builds\Game",
                "1.0.0+abc",
                "beta",
                preview: true
            );
            string previewVdf = SteamPipeVdfGenerator.BuildVdfContent(previewRequest, @"C:\Out");
            Assert.That(previewVdf, Does.Contain("\"AppID\" \"123456\""));
            Assert.That(previewVdf, Does.Contain("\"Preview\" \"1\""));
            Assert.That(previewVdf, Does.Not.Contain("\"SetLive\""));
            Assert.That(previewVdf, Does.Contain("\"ContentRoot\" \"C:/Builds/Game\""));

            var liveRequest = new SteamPipeUploadRequest(
                "/steamcmd",
                "builder",
                123456,
                123457,
                "/builds/game",
                "1.0.0+abc",
                "beta",
                preview: false
            );
            string liveVdf = SteamPipeVdfGenerator.BuildVdfContent(liveRequest, "/out");
            Assert.That(liveVdf, Does.Contain("\"SetLive\" \"beta\""));
            Assert.That(liveVdf, Does.Not.Contain("\"Preview\""));
        }

        [Test]
        public void UploadStats_ParsesDepotAndConsoleLines()
        {
            var stats = new SteamPipeUploadStats(DateTime.UtcNow);
            Assert.That(
                stats.ApplyDepotLogLine("Found 120 files (250.5 MB) for depot 123457"),
                Is.EqualTo(SteamPipeDepotLogLineKind.Milestone)
            );
            Assert.That(stats.ContentFiles, Is.EqualTo(120));
            Assert.That(stats.ContentBytes, Is.GreaterThan(250_000_000L));

            Assert.That(
                stats.ApplyDepotLogLine("Retrying chunk upload after HTTP 503"),
                Is.EqualTo(SteamPipeDepotLogLineKind.ChunkRetry)
            );
            Assert.That(stats.ChunkRetries, Is.EqualTo(1));
            Assert.That(stats.LastRetryHttpStatus, Is.EqualTo(503));

            stats.ApplyConsoleLine("Build successfully committed (BuildID 99887766)");
            Assert.That(stats.BuildId, Is.EqualTo("99887766"));
        }

        [Test]
        public void BuildVersionStamper_BeginAndEndSessionRestoresExactVersion()
        {
            string original = PlayerSettings.bundleVersion;
            try
            {
                BuildVersionStamper.BeginSession("9.9.9-test+12345678", "UnitTest");
                Assert.That(BuildVersionStamper.IsSessionActive, Is.True);
                Assert.That(PlayerSettings.bundleVersion, Is.EqualTo("9.9.9-test+12345678"));
            }
            finally
            {
                BuildVersionStamper.EndSession();
            }

            Assert.That(BuildVersionStamper.IsSessionActive, Is.False);
            Assert.That(PlayerSettings.bundleVersion, Is.EqualTo(original));
        }
    }
}
