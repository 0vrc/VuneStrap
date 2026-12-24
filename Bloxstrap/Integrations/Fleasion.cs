using System.ComponentModel;

namespace Bloxstrap.Integrations
{
    /// <summary>
    /// Fleasion (https://github.com/fleasion/Fleasion) closes the Roblox that VuneStrap started and opens it again itself.
    /// This finds the new Roblox, so that the watcher can carry on with it. VuneStrap doesn't contain or change Fleasion.
    /// </summary>
    internal static class Fleasion
    {
        internal record RunningRoblox(int Id, DateTime StartedAt);

        // Fleasion restarts Roblox when it first sees it, so shortly after one of the two started. Later, it was the user who closed Roblox.
        private static readonly TimeSpan RestartWindow = TimeSpan.FromMinutes(1);

        // it waits up to 8 seconds for the old Roblox to close
        private static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan LogTimeout = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Call this when Roblox has closed. Returns what a new watcher needs if Fleasion opened Roblox again, and null if Roblox stays closed.
        /// </summary>
        public static async Task<WatcherData?> FindRestartedRoblox(WatcherData old)
        {
            const string LOG_IDENT = "Fleasion::FindRestartedRoblox";

            if (old.LaunchedAt is not DateTime launchedAt || !MayRestart(launchedAt))
                return null;

            App.Logger.WriteLine(LOG_IDENT, "Fleasion is running, waiting for it to open Roblox again");

            RunningRoblox? roblox = null;

            if (!await WaitUntil(() => (roblox = PickRoblox(GetRunningRoblox(), old.ProcessId, launchedAt)) is not null, ProcessTimeout))
            {
                App.Logger.WriteLine(LOG_IDENT, "Roblox stayed closed");
                return null;
            }

            App.Logger.WriteLine(LOG_IDENT, $"Found the new Roblox (PID {roblox!.Id})");

            string? logFile = null;

            // without a log file, the activity watcher looks for one itself
            if (Path.GetDirectoryName(old.LogFile) is string logs && !await WaitUntil(() => (logFile = FindLog(logs, roblox.StartedAt)) is not null, LogTimeout))
                App.Logger.WriteLine(LOG_IDENT, "Unable to identify its log file");

            long handle = 0;

            if (App.Settings.Prop.EnableWindowManipulation && !await WaitUntil(() => (handle = GetWindow(roblox.Id)) != 0, WindowTimeout))
                App.Logger.WriteLine(LOG_IDENT, "Unable to find its window");

            return new WatcherData
            {
                ProcessId = roblox.Id,
                LaunchedAt = roblox.StartedAt,
                LogFile = logFile,
                AutoclosePids = old.AutoclosePids,
                Handle = handle,
                PrivateServer = old.PrivateServer
            };
        }

        // the download has its version in the name
        internal static bool IsFleasion(string processName) => processName.StartsWith("Fleasion", StringComparison.OrdinalIgnoreCase);

        /// <summary>The Roblox that was opened last. One that was already open before <paramref name="launchedAt"/> is somebody else's.</summary>
        internal static RunningRoblox? PickRoblox(IEnumerable<RunningRoblox> running, int oldId, DateTime launchedAt) =>
            running.Where(x => x.Id != oldId && x.StartedAt >= launchedAt).MaxBy(x => x.StartedAt);

        /// <summary>Only a log that is younger than the new Roblox belongs to it: the old Roblox may have left one a second earlier.</summary>
        internal static string? FindLog(string directory, DateTime startedAt) =>
            new DirectoryInfo(directory)
                .GetFiles("*.log")
                .Where(x => x.Name.Contains("Player", StringComparison.OrdinalIgnoreCase) && !x.Name.Contains("CrashHandler", StringComparison.OrdinalIgnoreCase))
                .Where(x => x.CreationTimeUtc >= startedAt)
                .MaxBy(x => x.CreationTimeUtc)?.FullName;

        private static bool MayRestart(DateTime launchedAt)
        {
            DateTime recently = DateTime.UtcNow - RestartWindow;

            return Utilities.GetProcessesSafe()
                .Where(x => IsFleasion(x.ProcessName))
                .Any(x => launchedAt > recently || GetStartTime(x) > recently);
        }

        private static IEnumerable<RunningRoblox> GetRunningRoblox()
        {
            string name = Path.GetFileNameWithoutExtension(App.RobloxPlayerAppName);

            foreach (Process process in Utilities.GetProcessesSafe().Where(x => x.ProcessName == name))
            {
                if (GetStartTime(process) is DateTime startedAt)
                    yield return new(process.Id, startedAt);
            }
        }

        private static DateTime? GetStartTime(Process process)
        {
            try
            {
                return process.StartTime.ToUniversalTime();
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                return null; // it has closed, or Windows doesn't let us look
            }
        }

        private static long GetWindow(int processId)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                return process.MainWindowHandle.ToInt64();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return 0; // it has closed
            }
        }

        private static async Task<bool> WaitUntil(Func<bool> condition, TimeSpan timeout)
        {
            var waited = Stopwatch.StartNew();

            while (!condition())
            {
                if (waited.Elapsed > timeout)
                    return false;

                await Task.Delay(250);
            }

            return true;
        }
    }
}
