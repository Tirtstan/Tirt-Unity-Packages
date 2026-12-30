# Tirt User Reporting (`com.tirt.user-reporting`)

An in-game bug and feedback reporting backend that posts player reports — complete with screenshots, console logs, system info, and crash/unclean-exit summaries — straight to a Discord Forum channel.

## Why Use It

- **Built for real playtests:** Automatically collects a HiDPI JPEG screenshot, grouped console errors/exceptions, device specs, and whether the previous session crashed (`SessionExitTracker`), while safely sanitizing `@everyone` / `@here` / role pings and staying within Discord's strict embed limits.
- **Survives bad Wi-Fi:** If a player is offline or Discord rate-limits a request, `ReportOutbox` saves the report to disk and retries it automatically on the next successful session.
- **Anti-spam built in:** Escalating submission cooldowns stop accidental double-posts or spam.
- **Never spam your live Discord while testing:** Editor submissions automatically route to a separate git-ignored webhook configured in **Preferences › Tirt › Report Dev Forum** (stripped from player builds).
- **Bring your own UI:** Works with any UGUI or UI Toolkit modal, and lets your game attach custom diagnostic context (`IReportContextProvider`) or extra files (`ReportFileNames.CustomAttachment`).

**Skip it if:** You already use Unity Cloud Diagnostics, Sentry, Backtrace, or another feedback/crash portal.

## Install

Add `com.tirt.core`, `com.unity.nuget.newtonsoft-json`, and `com.tirt.user-reporting` to `Packages/manifest.json`:

```json
"com.tirt.core": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.core#core-v1.0.1",
"com.unity.nuget.newtonsoft-json": "3.2.1",
"com.tirt.user-reporting": "https://github.com/Tirtstan/Tirt-Unity-Packages.git?path=/Packages/com.tirt.user-reporting#user-reporting-v1.0.1"
```

## Quick Start

1. Create a config asset via **Create › Tirt › User Reporting › Report Config** and set your production Discord Forum webhook URL (or relay URL) and forum tag IDs.
2. Set a separate development webhook in **Preferences › Tirt › Report Dev Forum** so Editor tests never hit production.
3. Capture a screenshot before opening your bug modal, then submit:

```csharp
using Tirt.UserReporting;

byte[] screenshot = await UserReportingService.TakeScreenshotJpgAsync(reportConfig);

var report = new UserReport(
    summary: "Stuck behind bridge railing",
    description: "Jumped over the corner post and couldn't walk back out.",
    category: UserReportCategory.Bug,
    frequency: UserReportFrequency.EveryTime
);

ReportSubmitResult result = await UserReportingService.SendReportAsync(reportConfig, report, screenshot);
if (result is ReportSubmitResult.Sent or ReportSubmitResult.SavedForRetry)
    UserReportingService.RecordSubmission(reportConfig);
```

## License

[MIT](LICENSE.md) © Tirt
