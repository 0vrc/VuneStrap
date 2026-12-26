using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Integrations;
using Xunit;

namespace VuneStrap.Tests
{
    /// <summary>
    /// Made-up processes and files: nothing here looks for the real Fleasion or Roblox. The tests change the two Fleasion settings and put
    /// them back, use free loopback ports, and start where.exe and a made-up script in place of Fleasion.
    /// </summary>
    public class FleasionTests
    {
        private static readonly DateTime Launch = new(2026, 12, 25, 8, 0, 0, DateTimeKind.Utc);

        [Theory]
        [InlineData("Fleasion", true)]
        [InlineData("Fleasion-v2.5.0", true)]
        [InlineData("fleasion", true)] // from source
        [InlineData("VuneStrap", false)]
        [InlineData("RobloxPlayerBeta", false)]
        public void Fleasion_is_recognised_by_name(string process, bool expected) => Assert.Equal(expected, Fleasion.IsFleasion(process));

        [Fact]
        public void Fleasion_starts_only_for_a_Player_that_needs_it() => WithSettings(() =>
        {
            string file = CreateFile("My textures.exe", "");
            string[] others = { "explorer", "RobloxPlayerBeta", "VuneStrap" };

            App.Settings.Prop.StartFleasion = true;
            App.Settings.Prop.FleasionLocation = file;

            Assert.True(Fleasion.ShouldStart(LaunchMode.Player, others));
            Assert.False(Fleasion.ShouldStart(LaunchMode.Studio, others));
            Assert.False(Fleasion.ShouldStart(LaunchMode.StudioAuth, others));
            Assert.False(Fleasion.ShouldStart(LaunchMode.Player, others.Append("Fleasion-v2.4.1-Windows")));
            Assert.False(Fleasion.ShouldStart(LaunchMode.Player, others.Append("My textures")));

            App.Settings.Prop.StartFleasion = false;
            Assert.False(Fleasion.ShouldStart(LaunchMode.Player, others));

            App.Settings.Prop.StartFleasion = true;
            File.Delete(file);
            Assert.False(Fleasion.ShouldStart(LaunchMode.Player, others));

            App.Settings.Prop.FleasionLocation = "";
            Assert.False(Fleasion.ShouldStart(LaunchMode.Player, others));
        });

        [Fact]
        public void An_installed_Fleasion_takes_the_place_of_a_missing_file() => WithSettings(() =>
        {
            string chosen = CreateFile("My textures.exe", ""), installed = CreateFile("Fleasion-v2.5.0-Windows.exe", "");
            string[] others = { "explorer" };

            Fleasion.InstalledPaths = () => new[] { installed };
            App.Settings.Prop.StartFleasion = true;
            App.Settings.Prop.FleasionLocation = chosen;

            Assert.True(Fleasion.ShouldStart(LaunchMode.Player, others));
            Assert.Equal(chosen, App.Settings.Prop.FleasionLocation);

            File.Delete(chosen);
            Assert.True(Fleasion.ShouldStart(LaunchMode.Player, others));
            Assert.Equal(installed, App.Settings.Prop.FleasionLocation);
        });

        [Fact]
        public void An_installed_Fleasion_is_found_if_it_still_exists_and_works() => WithSettings(() =>
        {
            string gone = @"C:\Made up\Fleasion-v2.6.0-Windows.exe";
            string broken = CreateFile("Fleasion-v2.4.1-Windows.exe", ""), newer = CreateFile("Fleasion-v2.10.0-Windows.exe", ""), renamed = CreateFile("My textures.exe", "");

            string? Find(params string?[] paths)
            {
                Fleasion.InstalledPaths = () => paths;
                return Fleasion.FindInstalled();
            }

            Assert.Equal(newer, Find(null, "", gone, broken, newer, renamed));
            Assert.Equal(renamed, Find(renamed, newer));
            Assert.Null(Find(gone, broken));

            Fleasion.InstalledPaths = () => throw new ArgumentException("a damaged shortcut");
            Assert.Null(Fleasion.FindInstalled());
        });

        [Theory]
        [InlineData(@"C:\Users\me\Downloads\Fleasion-v2.5.0-Windows.exe --no-dashboard", @"C:\Users\me\Downloads\Fleasion-v2.5.0-Windows.exe")]
        [InlineData("\"C:\\Users\\my name\\Fleasion.EXE\" --no-dashboard", @"C:\Users\my name\Fleasion.EXE")]
        [InlineData(@"C:\my.exe.files\Fleasion.exe", @"C:\my.exe.files\Fleasion.exe")]
        [InlineData("--no-dashboard", null)]
        [InlineData(null, null)]
        public void The_startup_entry_leads_to_the_program(string? command, string? program) => Assert.Equal(program, Fleasion.GetProgram(command));

        [Fact]
        public void The_Start_menu_shortcut_leads_to_the_program()
        {
            string program = CreateFile("Fleasi\u00f3n 2.exe", ""), shortcut = Path.ChangeExtension(program, ".lnk");

            // Fleasion makes it this way too
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic link = shell.CreateShortcut(shortcut);
            link.TargetPath = program;
            link.Save();

            string? target = Fleasion.GetShortcutTarget(shortcut);
            Assert.True(File.Exists(target), target); // the temp folder can have a short and a long name
            Assert.Equal(Path.GetFileName(program), Path.GetFileName(target));

            Assert.Null(Fleasion.GetShortcutTarget(shortcut + ".gone"));
        }

        [Fact]
        public void A_running_program_leads_to_its_file()
        {
            Assert.Equal(Environment.ProcessPath, Fleasion.GetFile(Environment.ProcessId), ignoreCase: true);
            Assert.Null(Fleasion.GetFile(-1));
        }

        [Fact]
        public void A_renamed_Fleasion_is_recognised_by_the_chosen_file() => WithSettings(() =>
        {
            App.Settings.Prop.FleasionLocation = @"C:\Made up\My textures.exe";

            Assert.True(Fleasion.IsFleasion("my TEXTURES"));
            Assert.True(Fleasion.IsFleasion("Fleasion-v2.5.0-Windows"));
            Assert.False(Fleasion.IsFleasion("My textures 2"));

            App.Settings.Prop.FleasionLocation = "";

            Assert.False(Fleasion.IsFleasion("My textures"));
            Assert.False(Fleasion.IsFleasion(""));
        });

        [Fact]
        public void A_listening_port_is_seen()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            try
            {
                Assert.True(Fleasion.IsListening(port));
            }
            finally
            {
                listener.Stop();
            }

            Assert.False(Fleasion.IsListening(port));
        }

        [Fact]
        public void A_missing_file_does_not_hold_up_Roblox() =>
            AssertStartReturnsSoon(Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName(), "Fleasion.exe"), CancellationToken.None);

        [Fact]
        public void A_program_that_fails_does_not_hold_up_Roblox() =>
            AssertStartReturnsSoon(Path.Combine(Environment.SystemDirectory, "where.exe"), CancellationToken.None);

        [Fact]
        public void Cancel_ends_the_wait()
        {
            // ends with 0, so only the cancel can end the wait early
            string script = CreateFile("Fleasion.cmd", "@exit /b 0");
            using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(1));

            var waited = AssertStartReturnsSoon(script, cancel.Token);

            Assert.True(waited > TimeSpan.FromMilliseconds(900), $"waited {waited}"); // 0 is no reason to stop
        }

        [Fact]
        public void A_ready_Fleasion_ends_the_wait()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();

            try
            {
                AssertStartReturnsSoon(CreateFile("Fleasion.cmd", "@exit /b 0"), CancellationToken.None, ((IPEndPoint)listener.LocalEndpoint).Port);
            }
            finally
            {
                listener.Stop();
            }
        }

        /// <summary>Without <paramref name="port"/>, nothing listens where Start looks.</summary>
        private static TimeSpan AssertStartReturnsSoon(string location, CancellationToken cancel, int? port = null)
        {
            var waited = new Stopwatch();

            if (port is null)
            {
                var unused = new TcpListener(IPAddress.Loopback, 0);
                unused.Start();
                port = ((IPEndPoint)unused.LocalEndpoint).Port;
                unused.Stop();
            }

            WithSettings(() =>
            {
                App.Settings.Prop.FleasionLocation = location;

                waited.Start();
                Fleasion.Start(cancel, port.Value).GetAwaiter().GetResult();
                waited.Stop();
            });

            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(10), $"waited {waited.Elapsed}");
            return waited.Elapsed;
        }

        private static void WithSettings(Action test)
        {
            bool start = App.Settings.Prop.StartFleasion;
            string location = App.Settings.Prop.FleasionLocation;
            Fleasion.InstalledPaths = () => Array.Empty<string>();

            try
            {
                test();
            }
            finally
            {
                App.Settings.Prop.StartFleasion = start;
                App.Settings.Prop.FleasionLocation = location;
            }
        }

        private static string CreateFile(string name, string content)
        {
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName())).FullName;
            string path = Path.Combine(folder, name);
            File.WriteAllText(path, content);
            return path;
        }

        // the checksum of "whole file"
        private const string Checksum = "\"sha256:cd9f9d807dd53f75d138db55943421ba0d24da77369a79c704e32e0fd5562247\"";

        /// <summary>Answers like GitHub, with a Linux file in front of the Windows one.</summary>
        internal static void Serve(string checksum = Checksum, string content = "whole file", string official = "v2.5.0") => Ui.Server = url => new HttpResponseMessage
        {
            Content = new StringContent(url switch
            {
                "https://api.github.com/repos/fleasion/Fleasion/releases/latest" =>
                    $"{{\"tag_name\":\"{official}\",\"assets\":[" +
                    $"{{\"name\":\"Fleasion-v2.5.0-Linux\",\"browser_download_url\":\"https://example.test/linux\",\"digest\":{Checksum}}}," +
                    $"{{\"name\":\"Fleasion-v2.5.0-Windows.exe\",\"browser_download_url\":\"https://example.test/windows\",\"digest\":{checksum}}}]}}",
                "https://api.github.com/repos/0vrc/Fleasion-unofficial/releases/latest" =>
                    $"{{\"tag_name\":\"v2.4.2b1-unofficial\",\"assets\":[{{\"name\":\"Fleasion-v2.4.2b1-Windows.exe\",\"browser_download_url\":\"https://example.test/unofficial\",\"digest\":{checksum}}}]}}",
                "https://example.test/windows" or "https://example.test/unofficial" => content,
                _ => throw new InvalidOperationException(url)
            })
        };

        private static string Download() => Task.Run(() => Fleasion.Download()).GetAwaiter().GetResult();

        [Fact]
        public void Download_gets_the_Windows_file_and_replaces_an_older_one() => Ui.Run(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Fleasion.DownloadedFile)!);
            File.WriteAllText(Fleasion.DownloadedFile, "older version");
            Serve();

            Assert.Equal("2.5.0", Download());
            Assert.Equal("whole file", File.ReadAllText(Fleasion.DownloadedFile));

            Download(); // it's the newest one already, so only the version is looked up
            Assert.Single(Ui.Requests, x => x.Contains("example.test"));

            File.Delete(Fleasion.DownloadedFile);
        });

        [Theory]
        [InlineData("v2.4.1", "2.4.2b1-unofficial", "https://example.test/unofficial")]
        [InlineData("v2.4.2", "2.4.2", "https://example.test/windows")]
        public void Download_uses_our_copy_only_until_there_is_a_working_release(string official, string version, string url) => Ui.Run(() =>
        {
            Serve(official: official);

            Assert.Equal(version, Download());
            Assert.Single(Ui.Requests, x => x.Contains(url));

            File.Delete(Fleasion.DownloadedFile);
        });

        [Theory]
        [InlineData(Checksum, "another file")]
        [InlineData("null", "whole file")]
        public void Download_keeps_nothing_it_cannot_check(string checksum, string content) => Ui.Run(() =>
        {
            Serve(checksum, content);

            Assert.Throws<InvalidDataException>(Download);
            Assert.False(File.Exists(Fleasion.DownloadedFile));
        });

        [Fact]
        public void The_restarted_Roblox_is_followed()
        {
            Fleasion.RunningRoblox[] running = { new(100, Launch.AddSeconds(1)), new(200, Launch.AddSeconds(4)), new(300, Launch.AddSeconds(7)) };

            Assert.Equal(300, Fleasion.PickRoblox(running, 100, Launch)?.Id);
        }

        [Fact]
        public void Other_Roblox_windows_are_not_followed()
        {
            Fleasion.RunningRoblox[] running = { new(50, Launch.AddMinutes(-5)), new(100, Launch.AddSeconds(1)) };

            Assert.Null(Fleasion.PickRoblox(running, 100, Launch)); // one from before the launch, and the one that is closing
        }

        [Fact]
        public void Only_the_new_log_is_used()
        {
            string logs = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName())).FullName;
            DateTime restart = Launch.AddSeconds(4);

            void Create(string name, DateTime created)
            {
                string path = Path.Combine(logs, name);
                File.WriteAllText(path, "");
                File.SetCreationTimeUtc(path, created);
            }

            Create("0.700_Player_OLD_last.log", restart.AddSeconds(-1));
            Create("0.700_CrashHandler_Player_last.log", restart.AddSeconds(1));
            Create("0.700_Studio_last.log", restart.AddSeconds(1));
            Assert.Null(Fleasion.FindLog(logs, restart));

            Create("0.700_Player_NEW_last.log", restart.AddSeconds(1));
            Assert.Equal("0.700_Player_NEW_last.log", Path.GetFileName(Fleasion.FindLog(logs, restart)));
        }
    }
}
