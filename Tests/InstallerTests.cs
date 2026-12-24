using System.Diagnostics;
using System.IO;
using Bloxstrap;
using Xunit;

namespace VuneStrap.Tests
{
    /// <summary>Temp folders only: nothing here installs, uninstalls or touches the registry.</summary>
    public class InstallerTests
    {
        private const string Local = @"C:\Users\someone\AppData\Local";

        private static string NewFolder() => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName())).FullName;

        [Theory]
        [InlineData(@"\Fishstrap", true)]
        [InlineData(@"\fishstrap\", true)]
        [InlineData(@"\Fishstrap\Versions", true)]
        [InlineData(@"\VuneStrap\..\Bloxstrap", true)]
        [InlineData(@"\BloxstrapMods", false)]
        [InlineData(@"\VuneStrap", false)]
        [InlineData("", false)]
        public void Other_bootstrapper_folders_are_refused(string path, bool refused)
        {
            string?[] others = { Local + @"\Bloxstrap", Local + @"\Fishstrap\", null, "" };

            Assert.Equal(refused, Installer.IsInside(Local + path, others));
        }

        [Fact]
        public void Only_free_folders_and_earlier_installs_are_used() => Ui.Run(() =>
        {
            string games = NewFolder();
            string folder = Path.Combine(games, "VuneStrap");

            Assert.True(Installer.IsFreeOrOurs(folder)); // doesn't exist yet
            Assert.False(Installer.IsFreeOrOurs(Directory.CreateDirectory(Path.Combine(folder, "Downloads")).Parent!.FullName)); // the user's, with our name
            Assert.False(Installer.IsFreeOrOurs(games));

            File.WriteAllText(Path.Combine(folder, "Settings.json"), "{}");
            Assert.True(Installer.IsFreeOrOurs(folder));
        });

        [Fact]
        public void A_fresh_update_is_no_duplicate_launch() => Ui.Run(() =>
        {
            static bool Start()
            {
                var logger = new Logger();
                logger.Initialize();
                return logger.Initialized;
            }

            // log names only go down to the second, and all three starts need the same one
            while (DateTime.UtcNow.Millisecond > 500)
                Thread.Sleep(20);

            Assert.True(Start());
            Assert.False(Start()); // a double click

            App.LaunchSettings.UpgradeFlag.Active = true;

            try { Assert.True(Start()); }
            finally { App.LaunchSettings.UpgradeFlag.Active = false; }
        });

        [Theory]
        [InlineData("\"C:\\Vune\\VuneStrap.exe\" -player \"%1\"", true)]
        [InlineData("\"c:\\vune\\vunestrap.exe\" \"%1\"", true)]
        [InlineData("\"C:\\Fishstrap\\Fishstrap.exe\" -player \"%1\"", false)]
        [InlineData("\"C:\\Other\\Other.exe\" \"C:\\Vune\\VuneStrap.exe\"", false)]
        [InlineData(null, false)]
        public void Only_links_that_run_our_exe_are_ours(string? command, bool ours) =>
            Assert.Equal(ours, Installer.OwnsLink(command, @"C:\Vune\VuneStrap.exe"));

        [Fact]
        public void Links_go_to_stock_Roblox_then_Fishstrap_then_Bloxstrap()
        {
            string[] both = { "Fishstrap.exe", "Bloxstrap.exe" };

            Assert.Equal(("Stock.exe", "%1"), Installer.NextLinkOwner("Stock.exe", "%1", "player", both));
            Assert.Equal(("Fishstrap.exe", "-player \"%1\""), Installer.NextLinkOwner(null, "%1", "player", both));
            Assert.Equal(("Bloxstrap.exe", "-studio \"%1\""), Installer.NextLinkOwner(null, "%1", "studio", both.Skip(1)));
            Assert.Null(Installer.NextLinkOwner(null, "%1", "studio", Array.Empty<string>()));
        }

        /// <summary>An install folder as it looks after use, plus one file the user put there.</summary>
        private static string FakeInstall()
        {
            string folder = NewFolder();

            foreach (string name in new[] { "VuneStrap.exe", "Settings.json", "State.json", "RobloxState.json", "Data.json", "my notes.txt" })
                File.WriteAllText(Path.Combine(folder, name), "x");

            foreach (string name in new[] { "Modifications", "CustomThemes", "Profiles", "GameIcons", "Integrations", "Fleasion", "Logs", "Downloads", "Versions", "Roblox", "Backups" })
            {
                string file = Path.Combine(Directory.CreateDirectory(Path.Combine(folder, name)).FullName, "file");
                File.WriteAllText(file, "x");
                File.SetAttributes(file, FileAttributes.ReadOnly);
            }

            return folder;
        }

        private static void Uninstall(string folder, bool keepData, bool deleteUserFile = false)
        {
            foreach (string path in Installer.PathsToDelete(folder, keepData, @"C:\nowhere\Roblox"))
                Installer.DeletePath(path);

            if (deleteUserFile)
                File.Delete(Path.Combine(folder, "my notes.txt"));

            // the real delayed command, run on the fake folder
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = Installer.DeleteAfterExitArguments(Path.Combine(folder, "VuneStrap.exe"), folder),
                WorkingDirectory = Path.GetTempPath(),
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            })!;

            Assert.True(process.WaitForExit(30000));
        }

        private static string[] Left(string folder) =>
            Directory.GetFileSystemEntries(folder).Select(x => Path.GetFileName(x)).OrderBy(x => x, StringComparer.Ordinal).ToArray();

        [Fact]
        public void Keeping_data_leaves_settings_mods_themes_profiles_and_backups()
        {
            string folder = FakeInstall();

            Uninstall(folder, true);

            Assert.Equal(new[] { "Backups", "CustomThemes", "Fleasion", "GameIcons", "Integrations", "Logs", "Modifications", "Profiles", "Roblox", "Settings.json", "my notes.txt" }, Left(folder));
        }

        [Fact]
        public void Removing_data_leaves_only_what_the_user_added() => Ui.Run(() =>
        {
            string folder = FakeInstall();

            Uninstall(folder, false);

            Assert.Equal(new[] { "my notes.txt" }, Left(folder));
        });

        [Fact]
        public void Removing_data_removes_an_otherwise_empty_folder() => Ui.Run(() =>
        {
            string folder = FakeInstall();

            Uninstall(folder, false, deleteUserFile: true);

            Assert.False(Directory.Exists(folder));
        });

        [Theory, InlineData(true), InlineData(false)]
        public void The_shared_Roblox_folder_is_never_deleted(bool keepData)
        {
            // installed straight into %LOCALAPPDATA%, so <base>\Roblox is the shared folder
            Assert.DoesNotContain(Local + @"\Roblox", Installer.PathsToDelete(Local, keepData, Local + @"\Roblox"), StringComparer.OrdinalIgnoreCase);
        }

        [Fact]
        public void Uninstall_can_read_the_target_of_our_shortcuts()
        {
            string folder = NewFolder();
            string exe = Path.Combine(folder, "VuneStrap.exe");
            string link = Path.Combine(folder, "VuneStrap.lnk");

            File.WriteAllText(exe, "x");
            Bloxstrap.Utility.Shortcut.Create(exe, "", link);

            Assert.Equal(exe, ShellLink.Shortcut.ReadFromFile(link).ExtraData.EnvironmentVariableDataBlock?.TargetUnicode);
        }
    }
}
