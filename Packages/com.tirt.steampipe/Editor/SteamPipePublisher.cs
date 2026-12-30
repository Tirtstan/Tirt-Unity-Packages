using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Tirt.SteamPipe
{
#pragma warning disable UDR0001
    public enum SteamAuthenticationStatus
    {
        NotConfigured,
        NotChecked,
        Checking,
        Authenticating,
        Authenticated,
        Failed,
    }

    /// <summary>
    /// Uploads a completed local player build with SteamCMD against any <see cref="ISteamPipeTargetConfig"/>.
    /// Steam authentication remains owned by SteamCMD.
    /// </summary>
    [InitializeOnLoad]
    [NoAutoStaticsCleanup]
    public static class SteamPipePublisher
    {
        private const double AuthenticationCheckTimeoutSeconds = 60;
        private static readonly ConcurrentQueue<SteamPipeLogLine> PendingLogLines = new();
        private static readonly Regex PercentagePattern = new(@"(?<!\d)(\d{1,3}(?:\.\d+)?)%", RegexOptions.Compiled);
        private static readonly Regex ConsoleLogTimestampPattern = new(
            @"^(?:\[\d{4}-\d{2}-\d{2}[ T]\d{2}:\d{2}:\d{2}\]:?\s*)+",
            RegexOptions.Compiled
        );
        private static readonly List<string> UploadLogLines = new();

        private static Process uploadProcess;
        private static Process authenticationCheckProcess;
        private static Process interactiveAuthenticationProcess;
        private static SteamCmdOutputCapture outputCapture;
        private static string generatedBuildScriptPath;
        private static volatile bool uploadReportedError;
        private static bool activeUploadWasPreview;
        private static bool authenticationReportedSuccess;
        private static bool authenticationReportedError;
        private static double authenticationCheckStartedAt;
        private static string checkedAuthenticationConfiguration = string.Empty;
        private static bool authenticationCheckTimedOut;
        private static bool completedProcessExitCodeCaptured;
        private static bool redirectedStreamsClosed;
        private static int completedProcessExitCode;
        private static SteamPipeUploadStage uploadStage;
        private static bool uploadCancelRequested;
        private static string lastUploadErrorLine;
        private static bool statusDirty;

        static SteamPipePublisher()
        {
            AssemblyReloadEvents.beforeAssemblyReload += AbortActiveOperations;
            EditorApplication.quitting += AbortActiveOperations;
        }

        public static bool IsUploadRunning => uploadProcess != null;
        public static bool IsAuthenticationBusy =>
            authenticationCheckProcess != null || interactiveAuthenticationProcess != null;
        public static bool IsBusy => IsUploadRunning || IsAuthenticationBusy;
        public static SteamAuthenticationStatus AuthenticationStatus { get; private set; } =
            SteamAuthenticationStatus.NotChecked;
        public static string AuthenticationStatusMessage { get; private set; } = "Saved SteamCMD session not checked.";
        public static float UploadProgress01 { get; private set; }
        public static string UploadStatusMessage { get; private set; } = "No Steam upload has run this session.";
        public static bool HasUploadStatus { get; private set; }
        public static SteamPipeUploadStats UploadStats { get; private set; }
        public static IReadOnlyList<string> UploadLog => UploadLogLines;
        public static string UploadLogDirectory { get; private set; } = string.Empty;

        public static event Action StatusChanged;

        public static bool CanStartUploadWithDialogs(ISteamPipeTargetConfig target)
        {
            if (target == null)
            {
                Debug.LogError("[SteamPipe] No SteamPipe target configuration is selected.");
                return false;
            }

            if (IsBusy)
            {
                EditorUtility.DisplayDialog(
                    "SteamCMD Is Busy",
                    "Wait for the current Steam authentication check or upload to finish before starting another upload.",
                    "OK"
                );
                return false;
            }

            if (
                AuthenticationStatus == SteamAuthenticationStatus.Authenticated
                && checkedAuthenticationConfiguration == GetAuthenticationConfigurationKey()
            )
                return true;

            EditorUtility.DisplayDialog(
                "Steam Authentication Required",
                "Unity has not verified a saved SteamCMD session for this build account. Sign in if needed, then verify the session before uploading.",
                "OK"
            );
            return false;
        }

        public static void RequestUpload(ISteamPipeTargetConfig target, string outputPath)
        {
            if (!TryResolveUpload(target, outputPath, out SteamPipeUploadRequest request, out string error))
            {
                Debug.LogError("[SteamPipe] " + error);
                return;
            }

            SteamPipeSanitizeScan cleanupPreview = SteamPipeContentSanitizer.Scan(request.ContentRoot);

            if (!SteamPipeUserSettings.SkipUploadConfirmation && !ConfirmUpload(target, request, cleanupPreview))
            {
                UploadStatusMessage = "Steam upload cancelled before starting.";
                HasUploadStatus = true;
                NotifyStatusChanged();
                return;
            }

            if (!RunPreUploadCleanup(request.ContentRoot, out SteamPipeSanitizeResult cleanupResult))
                return;

            try
            {
                UploadLogDirectory = GetBuildOutputDirectory(request.AppId);
                string scriptDirectory = GetBuildScriptDirectory();
                generatedBuildScriptPath = SteamPipeVdfGenerator.WriteBuildScript(
                    request,
                    scriptDirectory,
                    UploadLogDirectory
                );
                string depotLogPath = Path.Combine(UploadLogDirectory, $"depot_build_{request.DepotId}.log");
                if (File.Exists(depotLogPath))
                    File.Delete(depotLogPath);

                uploadReportedError = false;
                uploadCancelRequested = false;
                lastUploadErrorLine = null;
                activeUploadWasPreview = request.Preview;
                completedProcessExitCodeCaptured = false;
                uploadStage = SteamPipeUploadStage.None;
                UploadStats = new SteamPipeUploadStats(DateTime.UtcNow);
                UploadLogLines.Clear();
                outputCapture = new SteamCmdOutputCapture(
                    request.SteamCmdPath,
                    SteamPipeLogSource.Upload,
                    depotLogPath
                );
                uploadProcess = CreateRedirectedSteamCmdProcess(
                    request.SteamCmdPath,
                    $"+login {QuoteCommandLineArgument(request.Username)} +run_app_build {QuoteCommandLineArgument(generatedBuildScriptPath)} +quit"
                );

                if (!uploadProcess.Start())
                    throw new InvalidOperationException("SteamCMD did not start.");

                outputCapture.Start(uploadProcess);
                UploadProgress01 = 0f;
                UploadStatusMessage = request.Preview ? "Starting SteamPipe preview…" : "Starting Steam upload…";
                HasUploadStatus = true;
                NotifyStatusChanged();
                EnsureProcessPolling();

                string branchSummary =
                    request.Preview ? "without uploading content or changing a live branch"
                    : string.IsNullOrWhiteSpace(request.Branch) ? "without changing a live branch"
                    : $"and set beta branch \"{request.Branch}\" live";
                string startedMessage =
                    $"Started {(request.Preview ? "preview " : string.Empty)}upload for app {request.AppId}, "
                    + $"depot {request.DepotId}, version \"{request.Description}\" {branchSummary}. "
                    + FormatCleanupSummary(cleanupResult);
                AppendUploadLog("[Unity] " + startedMessage);
                AppendUploadLog("[Unity] Content root: " + request.ContentRoot);
                Debug.Log("[SteamPipe] " + startedMessage);
            }
            catch (Exception e)
            {
                CleanupUploadProcess();
                UploadStatusMessage = $"SteamCMD could not start: {e.Message}";
                HasUploadStatus = true;
                NotifyStatusChanged();
                Debug.LogError($"[SteamPipe] Could not start upload: {e.Message}");
            }
        }

        public static void EnsureAuthenticationChecked()
        {
            string configuration = GetAuthenticationConfigurationKey();
            if (string.IsNullOrEmpty(configuration))
            {
                SetAuthenticationStatus(
                    SteamAuthenticationStatus.NotConfigured,
                    "Configure SteamCMD and a build-account username to check authentication."
                );
                return;
            }

            if (
                IsBusy
                || (
                    AuthenticationStatus != SteamAuthenticationStatus.NotChecked
                    && configuration == checkedAuthenticationConfiguration
                )
            )
                return;

            CheckAuthentication();
        }

        public static void InvalidateAuthentication()
        {
            checkedAuthenticationConfiguration = string.Empty;
            if (!IsAuthenticationBusy)
                SetAuthenticationStatus(SteamAuthenticationStatus.NotChecked, "Saved SteamCMD session not checked.");
        }

        public static void CheckAuthentication()
        {
            if (IsBusy)
            {
                Debug.LogWarning(
                    "[SteamPipe] Wait for the current SteamCMD operation to finish before checking authentication."
                );
                return;
            }

            if (!TryGetSteamCmdConfiguration(out string steamCmdPath, out string username, out string error))
            {
                SetAuthenticationStatus(SteamAuthenticationStatus.NotConfigured, error);
                return;
            }

            try
            {
                authenticationReportedSuccess = false;
                authenticationReportedError = false;
                checkedAuthenticationConfiguration = GetAuthenticationConfigurationKey();
                authenticationCheckTimedOut = false;
                completedProcessExitCodeCaptured = false;
                outputCapture = new SteamCmdOutputCapture(steamCmdPath, SteamPipeLogSource.Authentication);
                authenticationCheckProcess = CreateRedirectedSteamCmdProcess(
                    steamCmdPath,
                    $"+login {QuoteCommandLineArgument(username)} +info +quit"
                );
                if (!authenticationCheckProcess.Start())
                    throw new InvalidOperationException("SteamCMD did not start.");

                outputCapture.Start(authenticationCheckProcess);
                authenticationCheckStartedAt = EditorApplication.timeSinceStartup;
                SetAuthenticationStatus(SteamAuthenticationStatus.Checking, "Checking the saved SteamCMD session…");
                EnsureProcessPolling();
            }
            catch (Exception e)
            {
                CleanupAuthenticationCheckProcess();
                SetAuthenticationStatus(SteamAuthenticationStatus.Failed, $"Authentication check failed: {e.Message}");
            }
        }

        public static void Authenticate()
        {
            if (IsBusy)
            {
                Debug.LogWarning(
                    "[SteamPipe] Wait for the current SteamCMD operation to finish before authenticating."
                );
                return;
            }

            if (!TryGetSteamCmdConfiguration(out string steamCmdPath, out string username, out string error))
            {
                SetAuthenticationStatus(SteamAuthenticationStatus.NotConfigured, error);
                Debug.LogError("[SteamPipe] " + error);
                return;
            }

            try
            {
                interactiveAuthenticationProcess = Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = steamCmdPath,
                        Arguments = $"+login {QuoteCommandLineArgument(username)}",
                        WorkingDirectory = Path.GetDirectoryName(steamCmdPath) ?? string.Empty,
                        UseShellExecute = true,
                    }
                );
                if (interactiveAuthenticationProcess == null)
                    throw new InvalidOperationException("SteamCMD did not start.");

                checkedAuthenticationConfiguration = string.Empty;
                SetAuthenticationStatus(
                    SteamAuthenticationStatus.Authenticating,
                    "Complete sign-in in the SteamCMD terminal, then type quit. Unity will verify the saved session."
                );
                EnsureProcessPolling();
            }
            catch (Exception e)
            {
                CleanupInteractiveAuthenticationProcess();
                SetAuthenticationStatus(SteamAuthenticationStatus.Failed, $"Could not open SteamCMD: {e.Message}");
                Debug.LogError($"[SteamPipe] Could not open SteamCMD authentication: {e.Message}");
            }
        }

        public static void CancelUpload()
        {
            if (uploadProcess == null)
                return;

            if (
                !EditorUtility.DisplayDialog(
                    "Cancel Steam Upload?",
                    "SteamCMD will stop now. An upload that has not finished is not committed, so no build is created and no branch changes.",
                    "Cancel Upload",
                    "Keep Uploading"
                )
            )
                return;

            if (uploadProcess == null)
                return;

            uploadCancelRequested = true;
            AppendUploadLog("[Unity] Upload cancelled.");
            UploadStatusMessage = "Cancelling Steam upload…";
            NotifyStatusChanged();
            KillHiddenProcess(uploadProcess);
        }

        private static bool TryGetSteamCmdConfiguration(out string steamCmdPath, out string username, out string error)
        {
            steamCmdPath = SteamPipeUserSettings.SteamCmdPath.Trim();
            username = SteamPipeUserSettings.Username.Trim();
            error = null;

            if (!File.Exists(steamCmdPath))
            {
                error = $"SteamCMD was not found at \"{steamCmdPath}\". Configure it in Steam settings.";
                return false;
            }

            if (string.IsNullOrEmpty(username))
            {
                error = "Enter a Steam build-account username in Steam settings.";
                return false;
            }

            return true;
        }

        private static string GetAuthenticationConfigurationKey()
        {
            string steamCmdPath = SteamPipeUserSettings.SteamCmdPath.Trim();
            string username = SteamPipeUserSettings.Username.Trim();
            return File.Exists(steamCmdPath) && !string.IsNullOrEmpty(username)
                ? steamCmdPath + "|" + username
                : string.Empty;
        }

        private static Process CreateRedirectedSteamCmdProcess(string steamCmdPath, string arguments)
        {
            return new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = steamCmdPath,
                    Arguments = arguments,
                    WorkingDirectory = Path.GetDirectoryName(steamCmdPath) ?? string.Empty,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                },
                EnableRaisingEvents = false,
            };
        }

        private static bool ConfirmUpload(
            ISteamPipeTargetConfig target,
            SteamPipeUploadRequest request,
            SteamPipeSanitizeScan cleanupPreview
        )
        {
            string branch =
                request.Preview ? "No branch change (preview only)"
                : string.IsNullOrWhiteSpace(request.Branch) ? "Upload only — no live branch change"
                : $"{request.Branch} — will be set live";
            string message =
                $"Target: {target.DisplayName}\n"
                + $"Account: {request.Username}\n"
                + $"App / Depot: {request.AppId} / {request.DepotId}\n"
                + $"Branch: {branch}\n"
                + $"Description: {request.Description}\n"
                + $"Content: {request.ContentRoot}\n"
                + $"Pre-upload cleanup: {FormatCleanupPreview(cleanupPreview)}\n\n"
                + (
                    request.Preview
                        ? "This validates the SteamPipe manifest without uploading content."
                        : "SteamCMD will upload this folder now."
                );
            return EditorUtility.DisplayDialog(
                request.Preview ? "Confirm SteamPipe Preview" : "Confirm Steam Upload",
                message,
                request.Preview ? "Run Preview" : "Upload",
                "Cancel"
            );
        }

        private static bool RunPreUploadCleanup(string contentRoot, out SteamPipeSanitizeResult result)
        {
            result = SteamPipeContentSanitizer.Sanitize(contentRoot);

            foreach (string removed in result.RemovedDirectories)
                Debug.Log($"[SteamPipe] Pre-upload cleanup removed DoNotShip folder: {removed}");
            foreach (string removed in result.RemovedFiles)
                Debug.Log($"[SteamPipe] Pre-upload cleanup removed .ini file: {removed}");

            if (!result.Succeeded)
            {
                string details = string.Join("\n", result.Failures);
                UploadStatusMessage = $"Pre-upload cleanup failed, upload aborted.\n{details}";
                HasUploadStatus = true;
                NotifyStatusChanged();
                Debug.LogError($"[SteamPipe] Pre-upload cleanup failed, upload aborted.\n{details}");
                EditorUtility.DisplayDialog(
                    "Pre-Upload Cleanup Failed",
                    $"The Steam upload was aborted because dev-only files could not be removed:\n\n{details}\n\nRemove them manually and try again.",
                    "OK"
                );
                return false;
            }

            if (result.RemovedCount > 0)
            {
                string summary = FormatCleanupSummary(result);
                UploadStatusMessage = $"Pre-upload cleanup succeeded: {summary}";
                HasUploadStatus = true;
                NotifyStatusChanged();
                Debug.Log($"[SteamPipe] Pre-upload cleanup succeeded: {summary}");
            }
            else
            {
                Debug.Log("[SteamPipe] Pre-upload cleanup: no DoNotShip folders or root .ini files found.");
            }

            return true;
        }

        private static string FormatCleanupPreview(SteamPipeSanitizeScan scan)
        {
            if (!scan.HasWork)
                return "no DoNotShip folders or root .ini files found, nothing to remove.";

            var parts = new List<string>();
            if (scan.DoNotShipDirectories.Count > 0)
                parts.Add($"{scan.DoNotShipDirectories.Count} DoNotShip folder(s)");
            if (scan.IniFiles.Count > 0)
                parts.Add($"{scan.IniFiles.Count} root .ini file(s)");

            return $"{string.Join(" and ", parts)} will be removed before upload.";
        }

        private static string FormatCleanupSummary(SteamPipeSanitizeResult result)
        {
            if (result.RemovedCount == 0)
                return "no DoNotShip folders or root .ini files found.";

            return $"removed {result.RemovedDirectories.Count} DoNotShip folder(s) and {result.RemovedFiles.Count} root .ini file(s).";
        }

        private static bool TryResolveUpload(
            ISteamPipeTargetConfig target,
            string outputPath,
            out SteamPipeUploadRequest request,
            out string error
        )
        {
            request = default;
            error = null;

            if (target == null)
            {
                error = "No SteamPipe target configuration is selected.";
                return false;
            }

            if (!TryGetSteamCmdConfiguration(out string steamCmdPath, out string username, out error))
                return false;

            uint appId = target.ResolveSteamAppId();
            if (appId == 0)
            {
                error = $"Target \"{target.DisplayName}\" resolves Steam app id 0.";
                return false;
            }

            BuildProfile unityProfile = BuildProfile.GetActiveBuildProfile();
            if (unityProfile == null)
            {
                error = "No Unity Build Profile target is active.";
                return false;
            }

            BuildTarget buildTarget = BuildProfileEditorUtility.GetBuildTarget(unityProfile);
            uint depotId = target.GetSteamDepotId(buildTarget);
            if (depotId == 0)
            {
                error = $"Target \"{target.DisplayName}\" has no Steam depot configured for {buildTarget}.";
                return false;
            }

            if (!TryResolveBuildContent(buildTarget, outputPath, out string contentRoot, out error))
                return false;

            string branch = SteamPipeUserSettings.GetBranch(target).Trim();
            string descriptionOverride = SteamPipeUserSettings.GetDescriptionOverride(target).Trim();
            string description = string.IsNullOrEmpty(descriptionOverride)
                ? target.ComputeDefaultBuildDescription()
                : descriptionOverride;

            if (!SteamPipeVdfGenerator.ValidateBranchAndDescription(branch, description, out error))
                return false;

            request = new SteamPipeUploadRequest(
                steamCmdPath,
                username,
                appId,
                depotId,
                contentRoot,
                description,
                branch,
                SteamPipeUserSettings.PreviewUpload
            );
            return true;
        }

        private static bool TryResolveBuildContent(
            BuildTarget buildTarget,
            string outputPath,
            out string contentRoot,
            out string error
        )
        {
            contentRoot = string.Empty;
            error = null;

            if (string.IsNullOrWhiteSpace(outputPath))
            {
                error = "No player build path is configured.";
                return false;
            }

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            string resolvedPath = Path.IsPathRooted(outputPath)
                ? Path.GetFullPath(outputPath)
                : Path.GetFullPath(Path.Combine(projectRoot ?? string.Empty, outputPath));
            bool isMacBundle = buildTarget == BuildTarget.StandaloneOSX;
            if (isMacBundle ? !Directory.Exists(resolvedPath) : !File.Exists(resolvedPath))
            {
                error = $"Player build was not found at \"{resolvedPath}\".";
                return false;
            }

            if (buildTarget == BuildTarget.StandaloneWindows64)
            {
                if (!string.Equals(Path.GetExtension(resolvedPath), ".exe", StringComparison.OrdinalIgnoreCase))
                {
                    error = $"The Windows Steam build must be an .exe, but the configured path is \"{resolvedPath}\".";
                    return false;
                }

                string dataFolder = Path.Combine(
                    Path.GetDirectoryName(resolvedPath) ?? string.Empty,
                    Path.GetFileNameWithoutExtension(resolvedPath) + "_Data"
                );
                if (!Directory.Exists(dataFolder))
                {
                    error = $"Player data folder was not found at \"{dataFolder}\".";
                    return false;
                }
            }
            else if (
                isMacBundle
                && !string.Equals(Path.GetExtension(resolvedPath), ".app", StringComparison.OrdinalIgnoreCase)
            )
            {
                error = $"The macOS Steam build must be an .app bundle, but the configured path is \"{resolvedPath}\".";
                return false;
            }

            contentRoot = Path.GetDirectoryName(resolvedPath) ?? string.Empty;
            return true;
        }

        private static string GetProjectFolderName()
        {
            string raw = string.IsNullOrWhiteSpace(Application.productName)
                ? PlayerSettings.productGUID.ToString("N")
                : Application.productName;
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
                sb.Append(char.IsLetterOrDigit(raw[i]) ? raw[i] : '_');

            string clean = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(clean) ? "UnityProject" : clean;
        }

        private static string GetBuildOutputDirectory(uint appId) =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                GetProjectFolderName(),
                "SteamPipe",
                appId.ToString(),
                "Output"
            );

        private static string GetBuildScriptDirectory() =>
            Path.Combine(Path.GetTempPath(), GetProjectFolderName(), "SteamPipe", "Scripts");

        private static string QuoteCommandLineArgument(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

        private static void QueueLog(string message, SteamCmdChannel channel, SteamPipeLogSource source)
        {
            message = CleanConsoleLogLine(message);
            if (string.IsNullOrWhiteSpace(message) || message == ".")
                return;

            bool suppressDuplicateStdout =
                channel == SteamCmdChannel.StandardOutput
                && source == SteamPipeLogSource.Upload
                && outputCapture != null
                && outputCapture.HasConsoleLogOutput;
            if (suppressDuplicateStdout)
                return;

            PendingLogLines.Enqueue(new SteamPipeLogLine(message, channel, source));
        }

        private static string CleanConsoleLogLine(string message) =>
            string.IsNullOrWhiteSpace(message)
                ? string.Empty
                : ConsoleLogTimestampPattern.Replace(message.Trim(), string.Empty).Trim();

        private static void EnsureProcessPolling()
        {
            EditorApplication.update -= PollProcesses;
            EditorApplication.update += PollProcesses;
        }

        private static void PollProcesses()
        {
            DrainLogs();
            PollInteractiveAuthentication();
            PollAuthenticationCheck();
            PollUploadProcess();

            if (!IsBusy)
                EditorApplication.update -= PollProcesses;
        }

        private static void PollInteractiveAuthentication()
        {
            if (interactiveAuthenticationProcess == null || !interactiveAuthenticationProcess.HasExited)
                return;

            interactiveAuthenticationProcess.WaitForExit();
            CleanupInteractiveAuthenticationProcess();
            CheckAuthentication();
        }

        private static bool TryFinishRedirectedProcess(Process process)
        {
            if (process == null || !process.HasExited)
                return false;

            process.WaitForExit();
            if (!completedProcessExitCodeCaptured)
            {
                completedProcessExitCode = process.ExitCode;
                completedProcessExitCodeCaptured = true;
                redirectedStreamsClosed = false;
                if (outputCapture != null)
                    outputCapture.NotifyProcessExited();
            }

            if (outputCapture != null && outputCapture.IsRunning)
            {
                if (!redirectedStreamsClosed)
                {
                    CloseRedirectedStreams(process);
                    redirectedStreamsClosed = true;
                }

                return false;
            }

            DrainLogs();
            return true;
        }

        private static void CloseRedirectedStreams(Process process)
        {
            try
            {
                process.StandardOutput.Close();
            }
            catch (Exception) { }

            try
            {
                process.StandardError.Close();
            }
            catch (Exception) { }
        }

        private static void PollAuthenticationCheck()
        {
            if (authenticationCheckProcess == null)
                return;

            if (
                !authenticationCheckProcess.HasExited
                && EditorApplication.timeSinceStartup - authenticationCheckStartedAt < AuthenticationCheckTimeoutSeconds
            )
                return;

            if (!authenticationCheckProcess.HasExited)
            {
                authenticationCheckTimedOut = true;
                KillHiddenProcess(authenticationCheckProcess);
            }

            if (!TryFinishRedirectedProcess(authenticationCheckProcess))
                return;

            int exitCode = completedProcessExitCode;
            bool authenticated =
                !authenticationCheckTimedOut
                && exitCode == 0
                && authenticationReportedSuccess
                && !authenticationReportedError;
            CleanupAuthenticationCheckProcess();

            if (authenticated)
            {
                SetAuthenticationStatus(
                    SteamAuthenticationStatus.Authenticated,
                    $"Authenticated as {SteamPipeUserSettings.Username.Trim()}."
                );
                return;
            }

            string message = authenticationCheckTimedOut
                ? "Authentication check timed out. Complete sign-in through Authenticate, then check again."
                : "SteamCMD did not accept the saved session. Use Authenticate, complete Steam Guard, then check again.";
            SetAuthenticationStatus(SteamAuthenticationStatus.Failed, message);
        }

        private static void PollUploadProcess()
        {
            if (uploadProcess == null || !uploadProcess.HasExited)
                return;

            if (!TryFinishRedirectedProcess(uploadProcess))
                return;

            int exitCode = completedProcessExitCode;
            bool reportedError = uploadReportedError;
            bool cancelled = uploadCancelRequested;
            CleanupUploadProcess();
            UploadStats?.MarkFinished(DateTime.UtcNow);
            if (cancelled)
            {
                UploadStatusMessage = "Steam upload cancelled.";
                Debug.LogWarning("[SteamPipe] " + UploadStatusMessage);
            }
            else if (exitCode == 0 && !reportedError)
            {
                UploadProgress01 = 1f;
                UploadStatusMessage = activeUploadWasPreview
                    ? "SteamPipe preview completed successfully."
                    : "Steam upload completed successfully.";
                Debug.Log("[SteamPipe] " + UploadStatusMessage);
            }
            else
            {
                string lastError = string.IsNullOrEmpty(lastUploadErrorLine)
                    ? "SteamCMD reported no error line."
                    : $"Last error: {lastUploadErrorLine}";
                UploadStatusMessage =
                    $"SteamCMD failed with exit code {exitCode}. {lastError} See the full log for details.";
                Debug.LogError("[SteamPipe] " + UploadStatusMessage);
            }

            AppendUploadLog("[Unity] " + UploadStatusMessage);
            HasUploadStatus = true;
            NotifyStatusChanged();
        }

        private static void DrainLogs()
        {
            while (PendingLogLines.TryDequeue(out SteamPipeLogLine line))
            {
                if (line.Source == SteamPipeLogSource.Authentication)
                {
                    ParseAuthenticationLine(line.Message);
                    continue;
                }

                AppendUploadLog(
                    line.Channel switch
                    {
                        SteamCmdChannel.DepotLog => "[depot] " + line.Message,
                        SteamCmdChannel.StandardError => "[stderr] " + line.Message,
                        _ => line.Message,
                    }
                );

                bool isErrorLine =
                    line.Message.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.Message.IndexOf("FAILED", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isErrorLine)
                    lastUploadErrorLine = line.Message;

                if (line.Channel == SteamCmdChannel.DepotLog)
                {
                    ReportDepotLogLine(line.Message, isErrorLine);
                    continue;
                }

                UploadStats?.ApplyConsoleLine(line.Message);
                if (ParseUploadProgress(line.Message))
                    continue;

                if (line.Channel == SteamCmdChannel.StandardError)
                    Debug.LogWarning("[SteamPipe] " + line.Message);
                else
                    Debug.Log("[SteamPipe] " + line.Message);
            }

            if (!statusDirty)
                return;

            statusDirty = false;
            NotifyStatusChanged();
        }

        private static void ReportDepotLogLine(string message, bool isErrorLine)
        {
            SteamPipeDepotLogLineKind kind = UploadStats?.ApplyDepotLogLine(message)
                ?? SteamPipeDepotLogLineKind.Detail;
            if (isErrorLine)
            {
                Debug.LogWarning("[SteamPipe] " + message);
                return;
            }

            switch (kind)
            {
                case SteamPipeDepotLogLineKind.Milestone:
                    Debug.Log("[SteamPipe] " + message);
                    break;
                case SteamPipeDepotLogLineKind.ChunkRetry when UploadStats.ChunkRetries == 1:
                    Debug.LogWarning(
                        "[SteamPipe] Steam timed out or rejected a chunk and SteamCMD is retrying. " + message
                    );
                    break;
            }
        }

        private static void AppendUploadLog(string line)
        {
            UploadLogLines.Add(line);
            statusDirty = true;
        }

        private static void ParseAuthenticationLine(string message)
        {
            if (
                message.IndexOf("Logged in OK", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("Waiting for user info...OK", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("Account:", StringComparison.OrdinalIgnoreCase) >= 0
            )
                authenticationReportedSuccess = true;

            if (
                message.IndexOf("ERROR!", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("FAILED", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("Invalid Password", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("Steam Guard", StringComparison.OrdinalIgnoreCase) >= 0
            )
                authenticationReportedError = true;
        }

        private static bool ParseUploadProgress(string message)
        {
            if (message.IndexOf("ERROR!", StringComparison.OrdinalIgnoreCase) >= 0)
                uploadReportedError = true;

            Match percentage = PercentagePattern.Match(message);
            float percent = 0f;
            bool hasPercentage =
                percentage.Success
                && float.TryParse(
                    percentage.Groups[1].Value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out percent
                );
            SteamPipeUploadStage stage = ResolveUploadStage(message);
            if (!hasPercentage && stage == SteamPipeUploadStage.None)
                return false;

            if (stage != SteamPipeUploadStage.None)
                uploadStage = stage;

            if (hasPercentage && stage == SteamPipeUploadStage.None && uploadStage == SteamPipeUploadStage.Uploading)
                UploadStats?.ApplyUploadMeter(message, DateTime.UtcNow);

            string stageLabel = GetUploadStageLabel(uploadStage);
            if (hasPercentage)
            {
                UploadProgress01 = Mathf.Clamp01(percent / 100f);
                UploadStatusMessage = string.IsNullOrEmpty(stageLabel)
                    ? $"{Mathf.RoundToInt(percent)}%"
                    : $"{stageLabel} {Mathf.RoundToInt(percent)}%";
            }
            else
                UploadStatusMessage = stageLabel;

            HasUploadStatus = true;
            statusDirty = true;
            return hasPercentage && stage == SteamPipeUploadStage.None;
        }

        private static SteamPipeUploadStage ResolveUploadStage(string message)
        {
            if (message.IndexOf("file mapping", StringComparison.OrdinalIgnoreCase) >= 0)
                return SteamPipeUploadStage.FileMapping;
            if (message.IndexOf("scanning", StringComparison.OrdinalIgnoreCase) >= 0)
                return SteamPipeUploadStage.Scanning;
            if (message.IndexOf("building depot", StringComparison.OrdinalIgnoreCase) >= 0)
                return SteamPipeUploadStage.BuildingDepot;
            if (message.IndexOf("upload", StringComparison.OrdinalIgnoreCase) >= 0)
                return SteamPipeUploadStage.Uploading;
            if (message.IndexOf("commit", StringComparison.OrdinalIgnoreCase) >= 0)
                return SteamPipeUploadStage.Committing;
            if (message.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0)
                return SteamPipeUploadStage.Succeeded;

            return SteamPipeUploadStage.None;
        }

        private static string GetUploadStageLabel(SteamPipeUploadStage stage) =>
            stage switch
            {
                SteamPipeUploadStage.FileMapping => "Building file mapping…",
                SteamPipeUploadStage.Scanning => "Scanning build content…",
                SteamPipeUploadStage.BuildingDepot => "Building depot manifest…",
                SteamPipeUploadStage.Uploading => "Uploading changed content…",
                SteamPipeUploadStage.Committing => "Committing Steam build…",
                SteamPipeUploadStage.Succeeded => "SteamPipe reported success.",
                _ => string.Empty,
            };

        private static void SetAuthenticationStatus(SteamAuthenticationStatus status, string message)
        {
            AuthenticationStatus = status;
            AuthenticationStatusMessage = message;
            NotifyStatusChanged();
        }

        private static void NotifyStatusChanged() => StatusChanged?.Invoke();

        private static void AbortActiveOperations()
        {
            EditorApplication.update -= PollProcesses;

            bool abortingUpload = uploadProcess != null;
            KillHiddenProcess(uploadProcess);
            KillHiddenProcess(authenticationCheckProcess);

            if (outputCapture != null)
            {
                outputCapture.Dispose();
                outputCapture = null;
            }

            DrainLogs();
            DisposeProcess(ref uploadProcess);
            DisposeProcess(ref authenticationCheckProcess);
            CleanupInteractiveAuthenticationProcess();
            DeleteGeneratedBuildScript();
            completedProcessExitCodeCaptured = false;

            if (!abortingUpload)
                return;

            UploadStats?.MarkFinished(DateTime.UtcNow);
            UploadStatusMessage = "Steam upload aborted because the Unity Editor is reloading or quitting.";
            HasUploadStatus = true;
            NotifyStatusChanged();
        }

        private static void KillHiddenProcess(Process process)
        {
            if (process == null)
                return;

            try
            {
                if (!process.HasExited)
                    process.Kill();
                process.WaitForExit(1000);
            }
            catch (Exception) { }
        }

        private static void DisposeProcess(ref Process process)
        {
            if (process == null)
                return;

            try
            {
                process.Dispose();
            }
            catch (Exception) { }

            process = null;
        }

        private static void DeleteGeneratedBuildScript()
        {
            try
            {
                if (!string.IsNullOrEmpty(generatedBuildScriptPath) && File.Exists(generatedBuildScriptPath))
                    File.Delete(generatedBuildScriptPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SteamPipe] Could not delete temporary build script: {e.Message}");
            }

            generatedBuildScriptPath = null;
        }

        private static void CleanupUploadProcess()
        {
            DrainLogs();
            if (outputCapture != null)
            {
                outputCapture.Dispose();
                outputCapture = null;
            }

            DisposeProcess(ref uploadProcess);
            DeleteGeneratedBuildScript();
            uploadReportedError = false;
            uploadCancelRequested = false;
            completedProcessExitCodeCaptured = false;
        }

        private static void CleanupAuthenticationCheckProcess()
        {
            DrainLogs();
            if (outputCapture != null)
            {
                outputCapture.Dispose();
                outputCapture = null;
            }

            DisposeProcess(ref authenticationCheckProcess);
            authenticationReportedSuccess = false;
            authenticationReportedError = false;
            completedProcessExitCodeCaptured = false;
        }

        private static void CleanupInteractiveAuthenticationProcess() =>
            DisposeProcess(ref interactiveAuthenticationProcess);

        private sealed class SteamCmdOutputCapture : IDisposable
        {
            private const int IdleFlushMilliseconds = 250;
            private const int AbortJoinTimeoutMilliseconds = 500;

            private readonly string consoleLogPath;
            private readonly long consoleLogStartOffset;
            private readonly string depotLogPath;
            private readonly SteamPipeLogSource source;
            private readonly CancellationTokenSource cancellation = new();
            private Thread consoleLogTailThread;
            private Thread depotLogTailThread;
            private Thread stdoutDrainThread;
            private Thread stderrDrainThread;
            private volatile bool processHasExited;
            private volatile bool consoleLogReceivedOutput;
            private bool started;
            private bool disposed;

            public SteamCmdOutputCapture(string steamCmdPath, SteamPipeLogSource source, string depotLogPath = null)
            {
                this.source = source;
                this.depotLogPath = depotLogPath;
                consoleLogPath = GetConsoleLogPath(steamCmdPath);
                consoleLogStartOffset = TryGetFileLength(consoleLogPath);
            }

            public bool IsRunning =>
                IsAlive(consoleLogTailThread)
                || IsAlive(depotLogTailThread)
                || IsAlive(stdoutDrainThread)
                || IsAlive(stderrDrainThread);

            public bool HasConsoleLogOutput => consoleLogReceivedOutput;

            public void Start(Process process)
            {
                if (disposed)
                    throw new ObjectDisposedException(nameof(SteamCmdOutputCapture));
                if (started)
                    throw new InvalidOperationException("SteamCMD output capture was already started.");

                started = true;
                CancellationToken token = cancellation.Token;
                consoleLogTailThread = StartThread("SteamCMD console_log tail", () =>
                    TailFile(consoleLogPath, consoleLogStartOffset, SteamCmdChannel.ConsoleLog, token)
                );
                if (!string.IsNullOrEmpty(depotLogPath))
                {
                    depotLogTailThread = StartThread("SteamCMD depot log tail", () =>
                        TailFile(depotLogPath, 0, SteamCmdChannel.DepotLog, token)
                    );
                }

                stdoutDrainThread = StartThread("SteamCMD stdout drain", () =>
                    DrainProcessStream(process, SteamCmdChannel.StandardOutput, token)
                );
                stderrDrainThread = StartThread("SteamCMD stderr drain", () =>
                    DrainProcessStream(process, SteamCmdChannel.StandardError, token)
                );
            }

            public void NotifyProcessExited() => processHasExited = true;

            public void Dispose()
            {
                if (disposed)
                    return;

                disposed = true;
                processHasExited = true;
                try
                {
                    cancellation.Cancel();
                }
                catch (ObjectDisposedException) { }

                JoinThread(consoleLogTailThread, AbortJoinTimeoutMilliseconds);
                JoinThread(depotLogTailThread, AbortJoinTimeoutMilliseconds);
                JoinThread(stdoutDrainThread, AbortJoinTimeoutMilliseconds);
                JoinThread(stderrDrainThread, AbortJoinTimeoutMilliseconds);
                cancellation.Dispose();
                consoleLogTailThread = null;
                depotLogTailThread = null;
                stdoutDrainThread = null;
                stderrDrainThread = null;
            }

            private void TailFile(string path, long startOffset, SteamCmdChannel channel, CancellationToken token)
            {
                while (!token.IsCancellationRequested && !File.Exists(path))
                {
                    if (processHasExited)
                        return;

                    Thread.Sleep(50);
                }

                if (!File.Exists(path))
                    return;

                try
                {
                    using var stream = new FileStream(
                        path,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete
                    );
                    stream.Seek(stream.Length < startOffset ? 0 : startOffset, SeekOrigin.Begin);
                    ReadTerminalStream(stream, token, channel);
                }
                catch (IOException e)
                {
                    QueueLog(
                        $"Could not read SteamCMD log \"{path}\": {e.Message}",
                        SteamCmdChannel.StandardError,
                        source
                    );
                }
            }

            private void DrainProcessStream(Process process, SteamCmdChannel channel, CancellationToken token)
            {
                try
                {
                    Stream stream =
                        channel == SteamCmdChannel.StandardError
                            ? process.StandardError.BaseStream
                            : process.StandardOutput.BaseStream;
                    ReadTerminalStream(stream, token, channel);
                }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
                catch (IOException) { }
            }

            private void ReadTerminalStream(Stream stream, CancellationToken token, SteamCmdChannel channel)
            {
                bool isTailedFile = channel is SteamCmdChannel.ConsoleLog or SteamCmdChannel.DepotLog;
                var line = new StringBuilder();
                var buffer = new byte[1024];
                string lastPartial = string.Empty;
                int idleMilliseconds = 0;

                while (true)
                {
                    int read;
                    try
                    {
                        read = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                    catch (IOException)
                    {
                        break;
                    }

                    if (read > 0)
                    {
                        idleMilliseconds = 0;
                        if (channel == SteamCmdChannel.ConsoleLog)
                            consoleLogReceivedOutput = true;

                        string chunk = Encoding.UTF8.GetString(buffer, 0, read);
                        for (int index = 0; index < chunk.Length; index++)
                        {
                            char character = chunk[index];
                            if (character == '\r' || character == '\n')
                            {
                                QueueCapturedLine(line, channel);
                                lastPartial = string.Empty;
                                continue;
                            }

                            line.Append(character);
                        }

                        continue;
                    }

                    if (isTailedFile && stream.CanSeek && stream.Length < stream.Position)
                    {
                        stream.Seek(0, SeekOrigin.Begin);
                        line.Clear();
                        lastPartial = string.Empty;
                        continue;
                    }

                    string pending = line.ToString();
                    if (
                        pending.Length > 0
                        && pending.IndexOf('%') >= 0
                        && !string.Equals(pending, lastPartial, StringComparison.Ordinal)
                    )
                    {
                        lastPartial = pending;
                        QueueLog(pending, channel, source);
                    }

                    bool shouldStop = token.IsCancellationRequested || processHasExited;
                    if (shouldStop)
                    {
                        idleMilliseconds += 50;
                        if (idleMilliseconds >= IdleFlushMilliseconds)
                            break;
                    }

                    Thread.Sleep(50);
                }

                QueueCapturedLine(line, channel);
            }

            private void QueueCapturedLine(StringBuilder line, SteamCmdChannel channel)
            {
                if (line.Length == 0)
                    return;

                QueueLog(line.ToString(), channel, source);
                line.Clear();
            }

            private static string GetConsoleLogPath(string steamCmdPath)
            {
                string steamCmdDirectory = Path.GetDirectoryName(steamCmdPath) ?? string.Empty;
                return Path.Combine(steamCmdDirectory, "logs", "console_log.txt");
            }

            private static long TryGetFileLength(string path)
            {
                try
                {
                    return File.Exists(path) ? new FileInfo(path).Length : 0;
                }
                catch (IOException)
                {
                    return 0;
                }
            }

            private static Thread StartThread(string name, ThreadStart start)
            {
                var thread = new Thread(start) { IsBackground = true, Name = name };
                thread.Start();
                return thread;
            }

            private static bool IsAlive(Thread thread) => thread != null && thread.IsAlive;

            private static void JoinThread(Thread thread, int timeoutMilliseconds)
            {
                if (thread != null && thread.IsAlive)
                    thread.Join(timeoutMilliseconds);
            }
        }

        private readonly struct SteamPipeLogLine
        {
            public string Message { get; }
            public SteamCmdChannel Channel { get; }
            public SteamPipeLogSource Source { get; }

            public SteamPipeLogLine(string message, SteamCmdChannel channel, SteamPipeLogSource source)
            {
                Message = message;
                Channel = channel;
                Source = source;
            }
        }

        private enum SteamPipeLogSource
        {
            Upload,
            Authentication,
        }

        private enum SteamCmdChannel
        {
            StandardOutput,
            StandardError,
            ConsoleLog,
            DepotLog,
        }

        private enum SteamPipeUploadStage
        {
            None,
            FileMapping,
            Scanning,
            BuildingDepot,
            Uploading,
            Committing,
            Succeeded,
        }
    }
#pragma warning restore UDR0001
}
