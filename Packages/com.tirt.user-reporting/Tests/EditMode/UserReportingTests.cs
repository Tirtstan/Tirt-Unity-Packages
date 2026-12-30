using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Tirt.UserReporting.Tests
{
    public sealed class UserReportingTests
    {
        [Test]
        public void DiscordSanitizer_BreaksCaseInsensitiveMentionsOnce()
        {
            string input = "Ping @EVERYONE, @Here, <@123456>, and <@&789012>!";
            string output = DiscordSanitizer.Sanitize(input);

            Assert.That(output, Does.Not.Contain("@EVERYONE"));
            Assert.That(output, Does.Not.Contain("@Here"));
            Assert.That(output, Does.Not.Contain("<@123456>"));
            Assert.That(output, Does.Not.Contain("<@&789012>"));
            Assert.That(output, Does.Contain("@\u200bEVERYONE"));
            Assert.That(output, Does.Contain("@\u200bHere"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(10)]
        [TestCase(40)]
        [TestCase(100)]
        public void Truncate_NeverExceedsLimitEvenWhenSmallerThanSuffix(int limit)
        {
            string longText = new string('x', 500);
            string truncated = ReportForumSender.Truncate(longText, limit);
            Assert.That(truncated.Length, Is.LessThanOrEqualTo(limit));
        }

        [Test]
        public void SimulateSend_CompletesImmediatelyWhenTimeScaleIsZero()
        {
            float previousScale = Time.timeScale;
            Time.timeScale = 0f;
            try
            {
                var report = new UserReport(
                    "Paused test",
                    "Testing simulated send under zero timeScale",
                    UserReportCategory.Bug,
                    UserReportFrequency.Once
                );
                var evidence = new ReportEvidence(null, null, new List<ConsoleErrorGroup>(), string.Empty);
                float lastProgress = 0f;

                Awaitable<ReportSendResult> task = ReportForumSender.SendReportAsync(
                    new ReportForumTarget(),
                    report,
                    evidence,
                    simulate: true,
                    onProgress: p => lastProgress = p
                );

                ReportSendResult result = task.GetAwaiter().GetResult();
                Assert.That(result.Outcome, Is.EqualTo(ReportPostOutcome.Accepted));
                Assert.That(lastProgress, Is.EqualTo(1f).Within(0.001f));
                Assert.That(result.Submission.PayloadJson, Does.Contain(report.Id));
            }
            finally
            {
                Time.timeScale = previousScale;
            }
        }

        [Test]
        public void ReportOutbox_SkipsTrimWhileRetryingThenTrimsWhenIdle()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "TirtOutboxTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            try
            {
                ReportOutbox.SetTestRootFolder(tempRoot);
                ReportOutbox.SetRetryingStateForTests(true);

                for (int i = 0; i < ReportOutbox.MaxQueuedReports + 2; i++)
                {
                    var sub = new ReportSubmission(
                        $"RPT-T{i:0000}",
                        "{\"content\":\"hi\"}",
                        Array.Empty<ReportAttachment>()
                    );
                    Assert.That(ReportOutbox.TryEnqueue(sub, ReportDestination.DevelopmentForum), Is.True);
                }

                // While retrying, TrimToLimit must not delete any folders.
                Assert.That(Directory.GetDirectories(tempRoot).Length, Is.EqualTo(ReportOutbox.MaxQueuedReports + 2));

                // Once idle, trimming enforces MaxQueuedReports cleanly.
                ReportOutbox.SetRetryingStateForTests(false);
                ReportOutbox.TrimToLimit(ReportDestination.DevelopmentForum);
                Assert.That(Directory.GetDirectories(tempRoot).Length, Is.EqualTo(ReportOutbox.MaxQueuedReports));
            }
            finally
            {
                ReportOutbox.SetRetryingStateForTests(false);
                ReportOutbox.SetTestRootFolder(null);
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
        }
    }
}
