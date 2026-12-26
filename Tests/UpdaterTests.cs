using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Models;
using Bloxstrap.Models.APIs.GitHub;

using Xunit;

namespace VuneStrap.Tests
{
    public class UpdaterTests
    {
        private static T Await<T>(Func<Task<T>> task) => Task.Run(task).GetAwaiter().GetResult();

        private static HttpResponseMessage Answer(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body) };

        private static string Release(string tag, string assets = "[{\"browser_download_url\":\"https://example.test/VuneStrap.exe\"}]") =>
            $"{{\"tag_name\":\"{tag}\",\"assets\":{assets}}}";

        [Theory]
        [InlineData("v999.0.0", true)]
        [InlineData("v0.0.1", false)]
        [InlineData(null, true)] // this version, which a local build moves to
        public void Find_offers_a_release_that_is_not_older(string? tag, bool offered) => Ui.Run(() =>
        {
            tag ??= "v" + App.Version;
            Ui.Server = _ => Answer(Release(tag));

            Assert.Equal(offered ? tag : null, Await(Updater.Find)?.TagName);
        });

        [Fact]
        public void Find_says_there_is_nothing_newer_without_a_release_or_an_old_one_without_a_file() => Ui.Run(() =>
        {
            Ui.Server = _ => Answer("{\"message\":\"Not Found\"}", HttpStatusCode.NotFound);
            Assert.Null(Await(Updater.Find));

            Ui.Server = _ => Answer(Release("v0.0.1", "[]"));
            Assert.Null(Await(Updater.Find));
        });

        [Fact]
        public void Find_compares_with_the_installed_version() => Ui.Run(() =>
        {
            File.Copy(Path.Combine(Environment.SystemDirectory, "kernel32.dll"), Paths.Application); // has version 10.0

            try
            {
                Ui.Server = _ => Answer(Release("v9.0.0"));
                Assert.Null(Await(Updater.Find));

                Ui.Server = _ => Answer(Release("v11.0.0"));
                Assert.NotNull(Await(Updater.Find));
            }
            finally
            {
                File.Delete(Paths.Application);
            }
        });

        [Theory]
        [InlineData(HttpStatusCode.Forbidden, "{\"message\":\"API rate limit exceeded\"}")]
        [InlineData(HttpStatusCode.InternalServerError, "")]
        [InlineData(HttpStatusCode.OK, "<html>")]
        [InlineData(HttpStatusCode.OK, "{}")]
        [InlineData(HttpStatusCode.OK, "{\"tag_name\":\"nightly\"}")]
        [InlineData(HttpStatusCode.OK, "{\"tag_name\":\"v999.0.0\"}")]
        [InlineData(HttpStatusCode.OK, "{\"tag_name\":\"v999.0.0\",\"assets\":[]}")]
        public void Find_throws_when_it_cannot_tell(HttpStatusCode status, string body) => Ui.Run(() =>
        {
            Ui.Server = _ => Answer(body, status);

            Assert.ThrowsAny<Exception>(() => Await(Updater.Find));
        });

        // the checksum of "whole file"
        private const string Checksum = "sha256:cd9f9d807dd53f75d138db55943421ba0d24da77369a79c704e32e0fd5562247";

        private static GithubRelease Asset(string tag, string url = "https://example.test/VuneStrap.exe", string? digest = null) =>
            new() { TagName = tag, Assets = new() { new() { BrowserDownloadUrl = url, Digest = digest } } };

        private static string FileOf(string tag) => Path.Combine(Paths.TempUpdates, $"VuneStrap-{tag}.exe");

        private static void Forget()
        {
            if (Directory.Exists(Paths.TempUpdates))
                Directory.Delete(Paths.TempUpdates, true);
        }

        private class Progress : IProgress<double>
        {
            public readonly List<double> Values = new();

            public void Report(double value) => Values.Add(value);
        }

        [Fact]
        public void Download_saves_the_file_once() => Ui.Run(() =>
        {
            Forget();
            Directory.CreateDirectory(Paths.TempUpdates);
            File.WriteAllText(FileOf("v2.0.0") + ".tmp", "left from an earlier try, and longer than the file");
            Ui.Server = _ => Answer("whole file");
            var progress = new Progress();

            string file = Await(() => Updater.Download(Asset("v2.0.0", digest: Checksum), progress));

            Assert.Equal(FileOf("v2.0.0"), file);
            Assert.Equal("whole file", File.ReadAllText(file));
            Assert.Equal(1.0, progress.Values[^1]);
            Assert.False(File.Exists(file + ".tmp"));

            Assert.Equal(file, Await(() => Updater.Download(Asset("v2.0.0", digest: Checksum))));
            Assert.Single(Ui.Requests);
        });

        [Fact]
        public void Download_only_keeps_what_matches_the_checksum() => Ui.Run(() =>
        {
            Forget();
            var release = Asset("v2.2.0", digest: Checksum);

            Ui.Server = _ => Answer("another file");
            Assert.Throws<InvalidDataException>(() => Await(() => Updater.Download(release)));
            Assert.False(File.Exists(FileOf("v2.2.0")));

            File.WriteAllText(FileOf("v2.2.0"), "from an earlier release with this version");
            Ui.Server = _ => Answer("whole file");
            Assert.Equal("whole file", File.ReadAllText(Await(() => Updater.Download(release))));
        });

        [Fact]
        public void Download_takes_a_file_of_unknown_size() => Ui.Run(() =>
        {
            Forget();
            Ui.Server = _ => new() { Content = new StreamContent(new Unseekable("whole file")) };
            var progress = new Progress();

            Assert.Equal("whole file", File.ReadAllText(Await(() => Updater.Download(Asset("v2.1.0"), progress))));
            Assert.Empty(progress.Values);
        });

        private class Unseekable : MemoryStream
        {
            public Unseekable(string text) : base(Encoding.ASCII.GetBytes(text)) { }

            public override bool CanSeek => false;
        }

        /// <summary>A real server and client, because a made-up stream doesn't show what .NET does with a broken connection.</summary>
        private static void Serve(Func<NetworkStream, Task> body, Action<string> test)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            using var client = new HttpClient();
            _ = Task.Run(async () =>
            {
                using var connection = await listener.AcceptTcpClientAsync();
                var stream = connection.GetStream();
                await stream.ReadAsync(new byte[4096]);
                await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 12\r\nConnection: close\r\n\r\n"));
                await body(stream);
            });

            try
            {
                string url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
                Ui.Server = x => x == url ? client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult() : null;
                test(url);
            }
            finally
            {
                listener.Stop();
            }
        }

        [Theory]
        [InlineData("ends early", "v3.0.0")]
        [InlineData("gets stuck", "v3.1.0")]
        [InlineData("is an error", "v3.2.0")]
        public void A_failed_download_leaves_no_file_and_the_next_one_works(string how, string tag) => Ui.Run(() =>
        {
            Forget();
            var release = Asset(tag);
            var hold = new TaskCompletionSource();

            void Fails() => Assert.ThrowsAny<Exception>(() => Await(() => Updater.Download(release)));

            if (how == "is an error")
            {
                Ui.Server = _ => Answer("gone", HttpStatusCode.NotFound);
                Fails();
            }
            else
            {
                Serve(async stream =>
                {
                    await stream.WriteAsync(Encoding.ASCII.GetBytes("half"));

                    if (how == "gets stuck")
                        await hold.Task;
                }, url =>
                {
                    release.Assets![0].BrowserDownloadUrl = url;
                    Fails();
                });
            }

            hold.TrySetResult();
            Assert.False(File.Exists(FileOf(tag)));

            Ui.Server = _ => Answer("whole file");
            Assert.Equal("whole file", File.ReadAllText(Await(() => Updater.Download(release))));
        });

        [Fact]
        public void A_slow_download_may_take_longer_than_the_time_limit() => Ui.Run(() =>
        {
            Forget();
            var watch = Stopwatch.StartNew();

            Serve(async stream =>
            {
                foreach (string piece in new[] { "slow", "but ", "done" })
                {
                    await Task.Delay(1100);
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(piece));
                }
            }, url => Assert.Equal("slowbut done", File.ReadAllText(Await(() => Updater.Download(Asset("v4.0.0", url))))));

            Assert.True(watch.Elapsed > App.HttpClient.Timeout);
        });

        [Fact]
        public void Start_passes_the_arguments_on_and_adds_upgrade_last() => Ui.Run(() =>
        {
            string script = Path.Combine(Ui.Folder, "arguments.cmd");
            string output = Path.Combine(Ui.Folder, "arguments.txt");
            File.WriteAllText(script, "@echo off\r\necho %*> \"%~dp0arguments.part\"\r\nren \"%~dp0arguments.part\" arguments.txt\r\n");
            File.Delete(output);

            // on its own thread, which gives the updater's lock back when it ends
            var thread = new Thread(() => Updater.Start(script, new[] { "-settings", @"C:\My Places\a b.rbxl", "say \"hi\"", "roblox-player:1+launchmode:play" }));
            thread.Start();
            thread.Join();

            Assert.True(SpinWait.SpinUntil(() => File.Exists(output), 5000));
            Assert.Equal("-settings \"C:\\My Places\\a b.rbxl\" \"say \\\"hi\\\"\" roblox-player:1+launchmode:play -upgrade", File.ReadAllText(output).TrimEnd());
        });

        [Theory]
        [InlineData(new[] { "-settings" }, LaunchMode.None, "")]
        [InlineData(new[] { "-player" }, LaunchMode.Player, "")]
        [InlineData(new[] { "-player", "roblox-player:1+launchmode:play" }, LaunchMode.Player, "roblox-player:1+launchmode:play")]
        [InlineData(new[] { "roblox://experiences/start?placeId=1818", "-player" }, LaunchMode.Player, "roblox://experiences/start?placeId=1818")]
        [InlineData(new[] { "-studio", @"C:\a b.rbxl" }, LaunchMode.Studio, "-task EditFile -localPlaceFile \"C:\\a b.rbxl\"")]
        [InlineData(new[] { "version-0123456789abcdef" }, LaunchMode.Unknown, "")]
        [InlineData(new string[0], LaunchMode.None, "")]
        public void Upgrade_at_the_end_changes_nothing_else(string[] args, LaunchMode mode, string link) => Ui.Run(() =>
        {
            var before = new LaunchSettings(args);
            var after = new LaunchSettings(args.Append("-upgrade").ToArray());

            static IEnumerable<string> Flags(LaunchSettings settings) =>
                from property in typeof(LaunchSettings).GetProperties()
                where property.PropertyType == typeof(LaunchFlag) && property.Name != nameof(LaunchSettings.UpgradeFlag)
                let flag = (LaunchFlag)property.GetValue(settings)!
                select $"{property.Name} {flag.Active} {flag.Data}";

            Assert.True(after.UpgradeFlag.Active);
            Assert.Equal((mode, link), (after.RobloxLaunchMode, after.RobloxLaunchArgs));
            Assert.Equal((mode, link), (before.RobloxLaunchMode, before.RobloxLaunchArgs));
            Assert.Equal(Flags(before), Flags(after));
        });
    }
}
