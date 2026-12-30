using System;
using System.IO;
using System.Text;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Tracks active player-build sessions via an OS-locked marker file so an unclean exit (crash, freeze, power loss)
    /// can be detected on the next launch and offered as a crash report with <c>Player-prev.log</c>.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class SessionExitTracker
    {
        private const string MarkerFolderName = "Sessions";
        private const string MarkerExtension = ".session";
        private const string PreviousLogFileName = "Player-prev.log";

        private static FileStream markerStream;
        private static string markerPath;
        private static SessionMarker currentMarker;
        private static PreviousSessionExit pendingExit;
        private static PreviousSessionExit unreportedExit;
        private static bool initialSceneLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            markerStream = null;
            markerPath = null;
            currentMarker = null;
            pendingExit = null;
            unreportedExit = null;
            initialSceneLoaded = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (Application.isEditor)
                return;

            string folder = Path.Combine(Application.persistentDataPath, MarkerFolderName);
            try
            {
                Directory.CreateDirectory(folder);
                pendingExit = FindUncleanExit(folder);
                unreportedExit = pendingExit;
                StartMarker(folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError(
                    $"[SessionExitTracker] Expected to read and write session markers in {folder}; actual: "
                        + $"{exception.GetType().Name}: {exception.Message}. Crash reports on next launch are off this session."
                );
                CloseMarker(deleteFile: true);
                return;
            }

            Application.quitting += HandleQuitting;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        public static PreviousSessionExit UnreportedExit => unreportedExit;

        public static PreviousSessionExit ConsumePendingExit()
        {
            PreviousSessionExit exit = pendingExit;
            pendingExit = null;
            return exit;
        }

        public static void MarkExitReported() => unreportedExit = null;

        private static PreviousSessionExit FindUncleanExit(string folder)
        {
            SessionMarker latest = null;
            foreach (string path in Directory.GetFiles(folder, "*" + MarkerExtension))
            {
                if (!TryClaimAbandonedMarker(path, out SessionMarker marker))
                    continue;

                if (latest == null || string.CompareOrdinal(marker.StartedUtc, latest.StartedUtc) > 0)
                    latest = marker;
            }

            string logPath = Path.Combine(
                Path.GetDirectoryName(Application.consoleLogPath) ?? string.Empty,
                PreviousLogFileName
            );
            if (latest != null)
                return PreviousSessionExit.Read(latest, logPath);

            PreviousSessionExit logOnlyExit = PreviousSessionExit.Read(new SessionMarker(), logPath);
            return logOnlyExit.HasCrashTrace ? logOnlyExit : null;
        }

        private static bool TryClaimAbandonedMarker(string path, out SessionMarker marker)
        {
            string json;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    json = reader.ReadToEnd();

                File.Delete(path);
            }
            catch (IOException)
            {
                marker = null;
                return false;
            }

            marker = ParseMarker(json);
            if (marker == null)
            {
                Debug.LogWarning(
                    $"[SessionExitTracker] Session marker {path} was empty or unreadable; reporting unclean exit without metadata."
                );
                marker = new SessionMarker();
            }

            return true;
        }

        private static SessionMarker ParseMarker(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                return JsonUtility.FromJson<SessionMarker>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static void StartMarker(string folder)
        {
            markerPath = Path.Combine(folder, Guid.NewGuid().ToString("N") + MarkerExtension);
            markerStream = new FileStream(markerPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read);
            currentMarker = new SessionMarker
            {
                Version = ReportContextRegistry.Current.DisplayVersion,
                StartedUtc = DateTime.UtcNow.ToString("o"),
            };
            WriteMarker();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
                return;

            if (initialSceneLoaded)
                unreportedExit = null;
            else
                initialSceneLoaded = true;

            if (markerStream == null)
                return;

            currentMarker.LastScene = scene.name;
            try
            {
                WriteMarker();
            }
            catch (IOException exception)
            {
                Debug.LogError(
                    $"[SessionExitTracker] Failed to update session marker {markerPath}: {exception.Message}"
                );
            }
        }

        private static void WriteMarker()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(currentMarker));
            markerStream.SetLength(0);
            markerStream.Write(bytes, 0, bytes.Length);
            markerStream.Flush(true);
        }

        private static void HandleQuitting()
        {
            Application.quitting -= HandleQuitting;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            CloseMarker(deleteFile: true);
        }

        private static void CloseMarker(bool deleteFile)
        {
            markerStream?.Dispose();
            markerStream = null;
            if (!deleteFile || markerPath == null)
                return;

            try
            {
                File.Delete(markerPath);
            }
            catch (IOException exception)
            {
                Debug.LogError(
                    $"[SessionExitTracker] Failed to delete session marker {markerPath}: {exception.Message}"
                );
            }
        }
    }
}
