using System.ComponentModel;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.System.Threading;

namespace Bloxstrap.Integrations
{
    /// <summary>
    /// Fleasion (https://github.com/fleasion/Fleasion) closes the Roblox that VuneStrap started and opens it again itself.
    /// This starts the Fleasion that the user chose or installed before Roblox, and finds the new Roblox, so that the watcher can carry on with it.
    /// VuneStrap doesn't contain or change Fleasion. It downloads it only when the user clicks Download.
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

        // where its proxy listens
        private const int ProxyPort = 58443;
        private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(20);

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

        // always the same name, so a new version takes the place of the old one and the setting stays right
        public static string DownloadedFile => Path.Combine(Paths.Base, "Fleasion", "Fleasion.exe");

        /// <summary>Windows doesn't let anyone replace a program that is open</summary>
        internal static bool IsDownloadedFileOpen()
        {
            try
            {
                if (File.Exists(DownloadedFile))
                    File.OpenWrite(DownloadedFile).Dispose();

                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return ex is IOException; // access is denied when something else blocks the file, such as an antivirus program
            }
        }

        // Roblox doesn't start with this release or an older one
        private const string LastBrokenRelease = "2.4.1";

        private static bool IsBroken(string version) => Utilities.CompareVersions(version, LastBrokenRelease) != VersionComparison.GreaterThan;

        /// <summary>The tests replace this, so that a Fleasion which is installed on this PC can't decide their result.</summary>
        internal static Func<IEnumerable<string?>> InstalledPaths = GetInstalledPaths;

        /// <summary>The Fleasion that was installed without VuneStrap, or null. Never throws, because Roblox starts either way.</summary>
        internal static string? FindInstalled()
        {
            const string LOG_IDENT = "Fleasion::FindInstalled";

            try
            {
                return InstalledPaths().FirstOrDefault(path => File.Exists(path)
                    && !(Regex.Match(Path.GetFileName(path), @"\d+\.\d+\.\d+") is { Success: true } version && IsBroken(version.Value)));
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to look for Fleasion");
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        // Only what Fleasion itself leaves in Windows: searching the disk could find one of the fake downloads.
        // Each of these can be switched off in Fleasion, or be left over from a version that is gone.
        private static IEnumerable<string?> GetInstalledPaths()
        {
            using var startup = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            yield return GetProgram(startup?.GetValue("Fleasion") as string);

            foreach (Process process in Utilities.GetProcessesSafe().Where(x => IsFleasion(x.ProcessName)))
                yield return GetFile(process.Id);

            yield return GetShortcutTarget(Path.Combine(Paths.WindowsStartMenu, "Fleasion.lnk"));
        }

        /// <summary>The program in a command line, which is in quotes only if there are spaces in it</summary>
        internal static string? GetProgram(string? command) =>
            Regex.Match(command ?? "", @"^""?(.+?\.exe)(""| |$)", RegexOptions.IgnoreCase) is { Success: true } match ? match.Groups[1].Value : null;

        internal static string? GetShortcutTarget(string shortcut) =>
            File.Exists(shortcut) ? ShellLink.Shortcut.ReadFromFile(shortcut).LinkTargetIDList.Path : null; // its other path loses accents

        /// <summary>Works for a program that runs as administrator too, unlike Process.MainModule</summary>
        internal static string? GetFile(int processId)
        {
            using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);

            Span<char> path = new char[short.MaxValue]; // the longest path in Windows
            uint length = (uint)path.Length;

            return !process.IsInvalid && PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, path, ref length) ? path[..(int)length].ToString() : null;
        }

        /// <summary>
        /// Gets the newest release from Fleasion's own repository, because there are fake downloads elsewhere.
        /// Until that one works, this gets our unchanged build of Fleasion's newer source code.
        /// </summary>
        /// <returns>Its version</returns>
        public static async Task<string> Download(IProgress<double>? progress = null)
        {
            static Task<GithubRelease> GetNewest(string repository) => Http.GetJson<GithubRelease>(new($"https://api.github.com/repos/{repository}/releases/latest"));

            var release = await GetNewest("fleasion/Fleasion");

            if (IsBroken(release.TagName))
                release = await GetNewest("0vrc/Fleasion-unofficial");

            var asset = release.Assets?.FirstOrDefault(x => x.Name.EndsWith("-Windows.exe", StringComparison.OrdinalIgnoreCase));

            if (asset?.Digest is null)
                throw new InvalidDataException($"Fleasion {release.TagName} has no Windows file with a checksum");

            await Updater.Download(asset, DownloadedFile, progress);

            return release.TagName.TrimStart('v');
        }

        // the release has its version in the name, and the user may have renamed it
        internal static bool IsFleasion(string processName)
        {
            string? chosen = Path.GetFileNameWithoutExtension(App.Settings.Prop.FleasionLocation);

            return processName.StartsWith("Fleasion", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(chosen) && processName.Equals(chosen, StringComparison.OrdinalIgnoreCase));
        }

        internal static bool ShouldStart(LaunchMode mode, IEnumerable<string> runningProcesses)
        {
            const string LOG_IDENT = "Fleasion::ShouldStart";

            if (mode != LaunchMode.Player || !App.Settings.Prop.StartFleasion)
                return false;

            if (runningProcesses.Any(IsFleasion))
            {
                App.Logger.WriteLine(LOG_IDENT, "Fleasion is already running");
                return false;
            }

            if (!File.Exists(App.Settings.Prop.FleasionLocation))
            {
                if (FindInstalled() is not string installed)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"The Fleasion program is missing, starting Roblox without it ({App.Settings.Prop.FleasionLocation})");
                    return false;
                }

                App.Settings.Prop.FleasionLocation = installed;
            }

            return true;
        }

        /// <summary>
        /// Starts the chosen file and waits until Fleasion is ready. Never throws, because Roblox starts either way.
        /// The tests bring their own port, so that a Fleasion which is open on this PC can't decide their result.
        /// </summary>
        public static async Task Start(CancellationToken cancel, int port = ProxyPort)
        {
            const string LOG_IDENT = "Fleasion::Start";

            try
            {
                string path = App.Settings.Prop.FleasionLocation;

                App.Logger.WriteLine(LOG_IDENT, $"Starting Fleasion ({path})");

                // through the shell, so that Windows keeps its own SmartScreen and administrator checks
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = path,
                    Arguments = "--no-dashboard",
                    WorkingDirectory = Path.GetDirectoryName(path),
                    UseShellExecute = true
                });

                bool ready = false;

                // it ends with 0 when it hands over to an administrator copy or to one that is open already
                await WaitUntil(() => (ready = IsListening(port)) || process is { HasExited: true, ExitCode: not 0 }, ReadyTimeout, cancel);

                if (!cancel.IsCancellationRequested)
                    App.Logger.WriteLine(LOG_IDENT, ready ? "Fleasion is ready" : "Fleasion isn't ready, starting Roblox anyway");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to start Fleasion, starting Roblox without it");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        // connecting would reach the proxy itself, so only look at the list
        internal static bool IsListening(int port) =>
            IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Contains(new IPEndPoint(IPAddress.Loopback, port));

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

        private static async Task<bool> WaitUntil(Func<bool> condition, TimeSpan timeout, CancellationToken cancel = default)
        {
            var waited = Stopwatch.StartNew();

            while (!condition())
            {
                if (waited.Elapsed > timeout || cancel.IsCancellationRequested)
                    return false;

                await Task.Delay(250);
            }

            return true;
        }
    }
}
