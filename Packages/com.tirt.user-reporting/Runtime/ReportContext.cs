using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tirt.UserReporting
{
    /// <summary>
    /// Supplies game-specific metadata, runtime summary lines, and optional player/options diagnostics to the report
    /// builder and Discord Forum payload without coupling <c>com.tirt.user-reporting</c> to any game's managers.
    /// </summary>
    public interface IReportContextProvider
    {
        string ReportTitle { get; }
        string IdPrefix { get; }
        string DisplayVersion { get; }
        string GetReportSummary();
        string GetPlayerRoster();
        IReadOnlyDictionary<string, string> GetDetailedMetadata();
        IReadOnlyDictionary<string, string> GetPlayerOptionsMetadata();
        string GetPlayerAndInputDiagnostics();
    }

    /// <summary>Game-agnostic default context provider using Unity built-ins.</summary>
    public sealed class DefaultReportContextProvider : IReportContextProvider
    {
        public string ReportTitle =>
            string.IsNullOrWhiteSpace(Application.productName) ? "GAME" : Application.productName.ToUpperInvariant();

        public string IdPrefix => UserReport.DefaultIdPrefix;

        public string DisplayVersion => Application.version;

        public string GetReportSummary()
        {
            int fps = Mathf.RoundToInt(1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f));
            int uptimeMinutes = Mathf.FloorToInt(Time.realtimeSinceStartup / 60f);
            return $"**Build** v{DisplayVersion} · {Application.platform}\n"
                + $"**Scene** {SceneManager.GetActiveScene().name}\n"
                + $"**FPS** {fps} · **Uptime** {uptimeMinutes} min";
        }

        public string GetPlayerRoster() => string.Empty;

        public IReadOnlyDictionary<string, string> GetDetailedMetadata() =>
            new Dictionary<string, string>
            {
                ["Product"] = Application.productName,
                ["Version"] = DisplayVersion,
                ["UnityVersion"] = Application.unityVersion,
                ["Platform"] = Application.platform.ToString(),
                ["ActiveScene"] = SceneManager.GetActiveScene().name,
                ["UptimeSeconds"] = Mathf.RoundToInt(Time.realtimeSinceStartup).ToString(),
            };

        public IReadOnlyDictionary<string, string> GetPlayerOptionsMetadata() => new Dictionary<string, string>();

        public string GetPlayerAndInputDiagnostics() => "*No game-specific player diagnostics registered.*";
    }

    /// <summary>Global registry for the active <see cref="IReportContextProvider"/>.</summary>
    [NoAutoStaticsCleanup]
    public static class ReportContextRegistry
    {
        private static readonly DefaultReportContextProvider DefaultProvider = new();
        private static IReportContextProvider current;

        public static IReportContextProvider Current
        {
            get => current ?? DefaultProvider;
            set => current = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => current = null;
    }
}
