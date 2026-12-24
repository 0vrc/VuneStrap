using System.Security.Cryptography;

namespace Bloxstrap
{
    /// <summary>
    /// Finds and downloads a newer VuneStrap. <see cref="Installer.HandleUpgrade"/> puts it in place.
    /// </summary>
    public static class Updater
    {
        /// <summary>The installed exe can't be replaced while another VuneStrap runs from it</summary>
        // tests swap this, because the real VuneStrap may be running next to them
        internal static Func<bool> IsBlocked = () => Process.GetProcessesByName(App.ProjectName).Any(x => x.Id != Environment.ProcessId);

        /// <summary>Not the version that runs, because after a failed update that one is still in the download folder</summary>
        public static string InstalledVersion =>
            (File.Exists(Paths.Application) ? FileVersionInfo.GetVersionInfo(Paths.Application).ProductVersion : null) ?? App.Version;

        /// <returns>The latest release, or null if there is nothing newer than the installed version</returns>
        public static async Task<GithubRelease?> Find()
        {
            const string LOG_IDENT = "Updater::Find";

            GithubRelease release;

            try
            {
                release = await Http.GetJson<GithubRelease>(new($"https://api.github.com/repos/{App.ProjectRepository}/releases/latest"));
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                App.Logger.WriteLine(LOG_IDENT, "No release has been published");
                return null;
            }

            var comparison = Utilities.CompareVersions(InstalledVersion, release.TagName);

            // a build that isn't from a release moves to the release of the same version
            if (comparison == VersionComparison.GreaterThan || comparison == VersionComparison.Equal && App.IsProductionBuild)
            {
                App.Logger.WriteLine(LOG_IDENT, "No updates found");
                return null;
            }

            // not null, because the settings page would then say that this is the newest version
            if (!(release.Assets?.Count > 0))
                throw new InvalidDataException($"Release {release.TagName} has no file");

            return release;
        }

        /// <returns>The path of the downloaded exe</returns>
        public static async Task<string> Download(GithubRelease release, IProgress<double>? progress = null)
        {
            // the release file always has the same name, so without the version an old download would be started again
            string file = Path.Combine(Paths.TempUpdates, $"{App.ProjectName}-{release.TagName}.exe");

            await Download(release.Assets![0], file, progress);

            return file;
        }

        /// <summary>Does nothing if the file is there already and matches the checksum</summary>
        internal static async Task Download(GithubReleaseAsset asset, string file, IProgress<double>? progress = null)
        {
            const string LOG_IDENT = "Updater::Download";

            bool IsIntact(string path) => asset.Digest == "sha256:" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

            if (File.Exists(file) && IsIntact(file))
                return;

            App.Logger.WriteLine(LOG_IDENT, $"Downloading {asset.BrowserDownloadUrl}...");

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);

            using var response = await App.HttpClient.GetAsync(asset.BrowserDownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            // renamed at the end, so half a download never looks finished
            string partial = file + ".tmp";

            await using (var source = await response.Content.ReadAsStreamAsync())
            await using (var target = File.Create(partial))
            {
                using var stuck = new CancellationTokenSource();
                var buffer = new byte[81920];
                int count;

                do
                {
                    stuck.CancelAfter(App.HttpClient.Timeout); // for each piece, because a slow connection needs longer for all of it
                    count = await source.ReadAsync(buffer, stuck.Token);
                    await target.WriteAsync(buffer.AsMemory(0, count));

                    if (response.Content.Headers.ContentLength is long size)
                        progress?.Report((double)target.Position / size);
                }
                while (count > 0);
            }

            // GitHub lists a checksum for every file, but an update mustn't depend on that forever
            if (asset.Digest is not null && !IsIntact(partial))
                throw new InvalidDataException($"The download doesn't match the checksum {asset.Digest}");

            File.Move(partial, file, true);
        }

        /// <summary>
        /// Starts a downloaded version, which waits up to five seconds for this one to quit and then takes its place.
        /// </summary>
        public static void Start(string file, IEnumerable<string> args)
        {
            App.Logger.WriteLine("Updater::Start", $"Starting {Path.GetFileName(file)}...");

            new InterProcessLock("AutoUpdater");

            // at the end, because a Roblox link only counts as one in the first place
            Process.Start(file, args.Append("-upgrade"));
        }
    }
}
