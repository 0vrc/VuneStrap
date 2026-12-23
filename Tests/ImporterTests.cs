using System.IO;
using System.IO.Compression;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Models.Persistable;
using Xunit;

namespace VuneStrap.Tests
{
    public class ImporterTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "VuneStrap.Tests", Path.GetRandomFileName());
        private readonly string _source;
        private readonly string _target;
        private readonly string _oldBase = Paths.Base;
        private readonly Settings _oldSettings = App.Settings.Prop;
        private readonly Dictionary<string, object> _oldFlags = App.FastFlags.Prop;

        public ImporterTests()
        {
            _source = Path.Combine(_root, "Fishstrap");
            _target = Path.Combine(_root, "VuneStrap");
            Directory.CreateDirectory(_source);
            Directory.CreateDirectory(_target);
            Paths.Initialize(_target);
            App.Settings.Prop = new();
            App.FastFlags.Prop = new();
        }

        public void Dispose()
        {
            Paths.Initialize(_oldBase);
            App.Settings.Prop = _oldSettings;
            App.FastFlags.Prop = _oldFlags;

            foreach (var file in new DirectoryInfo(_root).GetFiles("*", SearchOption.AllDirectories))
                file.IsReadOnly = false;

            Directory.Delete(_root, true);
        }

        private static void Write(string folder, string name, string contents)
        {
            string path = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, contents);
        }

        private List<ImportResult> Import(string json, string version = "3.3.1", string name = "Fishstrap")
        {
            Write(_source, "Settings.json", json);
            return SettingsImporter.Import(new(name, _source, Version.Parse(version)));
        }

        private static string Json(object value) => System.Text.Json.JsonSerializer.Serialize(value);

        [Theory]
        [InlineData("Fishstrap", "3.0.2.0", 7, BootstrapperStyle.FluentAeroDialog, CleanerOptions.OneMonth)]
        [InlineData("Fishstrap", "3.0.3", 7, BootstrapperStyle.FluentDialog, CleanerOptions.OneMonth)]
        [InlineData("Fishstrap", "3.3.1", 7, BootstrapperStyle.ByfronDialog, CleanerOptions.TwoWeeks)]
        [InlineData("Bloxstrap", "2.12.0", 6, BootstrapperStyle.FluentDialog, CleanerOptions.OneMonth)]
        [InlineData("Corestrap", "2.12.0", 6, BootstrapperStyle.FluentDialog, CleanerOptions.OneMonth)]
        public void EnumsAreMatchedByName(string name, string version, int style, BootstrapperStyle expected, CleanerOptions cleaner)
        {
            Import($"{{\"BootstrapperStyle\":{style},\"CleanerOptions\":3}}", version, name);

            Assert.Equal(expected, App.Settings.Prop.BootstrapperStyle);
            Assert.Equal(cleaner, App.Settings.Prop.CleanerOptions);
        }

        [Fact]
        public void BloxstrapIconsAreMatchedByName()
        {
            Import("{\"BootstrapperIcon\":1}", "2.12.0", "Bloxstrap");

            Assert.Equal(BootstrapperIcon.Icon2008, App.Settings.Prop.BootstrapperIcon);
        }

        [Fact]
        public void RemovedUnknownAndBadValuesAreReportedAloneAndTheRestImports()
        {
            var results = Import("{\"MultiInstanceLaunching\":true,\"Mystery\":1,\"CheckForUpdates\":\"yes\",\"Theme\":99,\"RobloxTitle\":null,\"ConfirmLaunches\":false}");

            ImportOutcome Outcome(string key) => results.Single(x => x.Name == key).Outcome;

            Assert.Equal(ImportOutcome.Skipped, Outcome("MultiInstanceLaunching"));
            Assert.Contains("3.1.0", results.Single(x => x.Name == "MultiInstanceLaunching").Detail);
            Assert.Equal(ImportOutcome.Skipped, Outcome("Mystery"));
            Assert.Equal(ImportOutcome.Failed, Outcome("CheckForUpdates"));
            Assert.Equal(ImportOutcome.Failed, Outcome("Theme"));
            Assert.Equal(ImportOutcome.Failed, Outcome("RobloxTitle"));
            Assert.True(App.Settings.Prop.CheckForUpdates);
            Assert.Equal("Roblox", App.Settings.Prop.RobloxTitle);
            Assert.False(App.Settings.Prop.ConfirmLaunches);
        }

        [Fact]
        public void TurnedOffRobloxUpgradesAreCarriedOver()
        {
            var results = Import("{\"UpdateRoblox\":false}");

            Assert.Equal(ImportOutcome.Imported, results.Single(x => x.Name == "UpdateRoblox").Outcome);
            Assert.False(App.Settings.Prop.UpdateRoblox);
        }

        [Theory]
        [InlineData("Fishstrap", "VuneStrap")]
        [InlineData("Corestrap", "VuneStrap")]
        [InlineData("My launcher", "My launcher")]
        public void OnlyTheSourceAppsOwnTitleIsRenamed(string title, string expected)
        {
            Import(Json(new { BootstrapperTitle = title }));

            Assert.Equal(expected, App.Settings.Prop.BootstrapperTitle);
        }

        [Fact]
        public void FilesInsideTheSourceAreCopiedAndPathsRewritten()
        {
            Write(_source, @"Icons\a.ico", "icon");
            Write(_source, @"Tools\tool.exe", "tool");
            Write(_source, @"Tools\bin\needed.dll", "library");
            string outside = Path.Combine(_root, "outside.exe");

            Import(Json(new
            {
                BootstrapperIconCustomLocation = Path.Combine(_source, @"Icons\a.ico"),
                CustomIntegrations = new[] { new { Location = Path.Combine(_source, @"Tools\tool.exe") }, new { Location = outside } }
            }));

            Assert.Equal(Path.Combine(_target, @"Icons\a.ico"), App.Settings.Prop.BootstrapperIconCustomLocation);
            Assert.Equal("icon", File.ReadAllText(App.Settings.Prop.BootstrapperIconCustomLocation));
            Assert.Equal(Path.Combine(_target, @"Tools\tool.exe"), App.Settings.Prop.CustomIntegrations[0].Location);
            Assert.True(File.Exists(Path.Combine(_target, @"Tools\tool.exe")));
            Assert.True(File.Exists(Path.Combine(_target, @"Tools\bin\needed.dll")));
            Assert.Equal(outside, App.Settings.Prop.CustomIntegrations[1].Location);
        }

        [Fact]
        public void FoldersAreMergedCountedAndTheSourceIsLeftAlone()
        {
            Write(_source, @"Modifications\content\fonts\CustomFont.ttf", "font");
            Write(_source, @"Modifications\a.txt", "new");
            Write(_source, @"Modifications\ClientSettings\ClientAppSettings.json", "{\"FFlagA\":\"True\",\"FFlagB\":\"1\"}");
            Write(_source, @"CustomThemes\Neon\Theme.xml", "<x/>");
            Write(_source, "State.json", "{}");
            Write(_source, @"Versions\v\Roblox.exe", "exe");
            Write(_target, @"Modifications\a.txt", "old");
            Write(_target, @"Modifications\mine.txt", "mine");
            File.SetAttributes(Path.Combine(_source, @"Modifications\a.txt"), FileAttributes.ReadOnly);
            Write(_source, "Settings.json", "{\"ConfirmLaunches\":false}");

            List<string> Snapshot() => Directory.GetFileSystemEntries(_source, "*", SearchOption.AllDirectories)
                .Select(x => $"{x}|{File.GetAttributes(x)}|{(File.Exists(x) ? Convert.ToBase64String(File.ReadAllBytes(x)) : "")}")
                .OrderBy(x => x).ToList();

            var before = Snapshot();
            var source = new ImportSource("Fishstrap", _source, new(3, 3, 1));

            // Fishstrap may be running with the file open for writing
            using (new FileStream(Path.Combine(_source, "Settings.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                SettingsImporter.Import(source);

            var first = SettingsImporter.Import(source);
            var second = SettingsImporter.Import(source);

            Assert.Equal(first, second);
            Assert.Equal(before, Snapshot());
            Assert.DoesNotContain(first, x => x.Outcome == ImportOutcome.Failed);
            Assert.Equal("2 files", first.Single(x => x.Name == "Modifications").Detail);
            Assert.Equal("2 flags", first.Single(x => x.Name == "ClientAppSettings.json").Detail);
            Assert.Contains(first, x => x.Name == "Neon");
            Assert.Contains(first, x => x.Name == "CustomFont.ttf");
            Assert.Equal("new", File.ReadAllText(Path.Combine(_target, @"Modifications\a.txt")));
            Assert.Equal("mine", File.ReadAllText(Path.Combine(_target, @"Modifications\mine.txt")));
            Assert.Equal("True", App.FastFlags.GetValue("FFlagA"));
            Assert.False(File.Exists(Path.Combine(_target, "State.json")));
            Assert.False(Directory.Exists(Path.Combine(_target, "Versions")));
        }

        [Fact]
        public void TheBackupHoldsTheOldValues()
        {
            Write(_target, "Settings.json", "{\"RobloxTitle\":\"old\"}");
            Write(_target, @"Icons\a.ico", "mine");
            Write(_source, @"Icons\a.ico", "theirs");
            Write(_root, @"Elsewhere\mod.txt", "a mod on another drive");
            Link(Path.Combine(_target, "Modifications"), Path.Combine(_root, "Elsewhere"));

            Import(Json(new { RobloxTitle = "new", RobloxIconCustomLocation = Path.Combine(_source, @"Icons\a.ico") }));

            using var zip = ZipFile.OpenRead(Directory.GetFiles(Path.Combine(_target, "Backups"), "before-import-*.zip").Single());

            string Backup(string name)
            {
                using var reader = new StreamReader(zip.GetEntry(name)!.Open());
                return reader.ReadToEnd();
            }

            Assert.Contains("old", Backup("Settings.json"));
            Assert.Equal("mine", Backup("Icons/a.ico"));
            Assert.Equal("a mod on another drive", Backup("Modifications/mod.txt"));
            Assert.Contains("new", File.ReadAllText(Path.Combine(_target, "Settings.json")));
            Assert.Equal("theirs", File.ReadAllText(Path.Combine(_target, @"Icons\a.ico")));

            // .NET 6 can't delete a folder tree that has a junction in it
            Directory.Delete(Path.Combine(_target, "Modifications"));
        }

        [Fact]
        public void AFailedBackupChangesNothing()
        {
            Write(_target, "Settings.json", "keep");

            using (new FileStream(Path.Combine(_target, "Settings.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var result = Assert.Single(Import("{\"RobloxTitle\":\"new\"}"));
                Assert.Equal(ImportOutcome.Failed, result.Outcome);
            }

            Assert.Equal("keep", File.ReadAllText(Path.Combine(_target, "Settings.json")));
            Assert.Equal("Roblox", App.Settings.Prop.RobloxTitle);
        }

        [Fact]
        public void ALockedModFailsAlone()
        {
            Write(_source, @"Modifications\locked.txt", "x");
            Write(_source, @"Modifications\fine.txt", "y");

            using var held = new FileStream(Path.Combine(_source, @"Modifications\locked.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var results = Import("{}");

            Assert.Equal(@"Modifications\locked.txt", results.Single(x => x.Outcome == ImportOutcome.Failed).Name);
            Assert.True(File.Exists(Path.Combine(_target, @"Modifications\fine.txt")));
        }

        [Fact]
        public void JunctionsAreNotFollowed()
        {
            Write(_root, @"Elsewhere\secret.txt", "x");
            Directory.CreateDirectory(Path.Combine(_source, "Modifications"));
            Link(Path.Combine(_source, @"Modifications\link"), Path.Combine(_root, "Elsewhere"));

            var results = Import("{}");

            Assert.Equal(ImportOutcome.Skipped, results.Single(x => x.Name == @"Modifications\link").Outcome);
            Assert.False(Directory.Exists(Path.Combine(_target, @"Modifications\link")));

            // .NET 6 can't delete a folder tree that has a junction in it
            Directory.Delete(Path.Combine(_source, @"Modifications\link"));
        }

        private static void Link(string link, string target)
        {
            var start = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true };
            System.Diagnostics.Process.Start(start)!.WaitForExit();
        }

        [Fact]
        public void ACorruptFileChangesNothing()
        {
            Write(_target, "Settings.json", "keep");
            Write(_source, @"Modifications\a.txt", "a");

            var result = Assert.Single(Import("{ not json"));

            Assert.Equal(ImportOutcome.Failed, result.Outcome);
            Assert.Equal("keep", File.ReadAllText(Path.Combine(_target, "Settings.json")));
            Assert.Equal(new[] { Path.Combine(_target, "Settings.json") }, Directory.GetFileSystemEntries(_target));
        }

        [Fact]
        public void BackupHoldsEverythingButTheAppAndRoblox()
        {
            foreach (string name in new[] { "Settings.json", @"Modifications\a.txt", @"CustomThemes\Neon\Theme.xml", @"Icons\a.ico", "State.json", "Fishstrap.exe", @"Versions\v\Roblox.exe", @"Logs\l.log" })
                Write(_source, name, "x");

            string circle = Path.Combine(_source, @"Modifications\circle");
            Link(circle, Path.Combine(_source, "Modifications"));

            string path = Path.Combine(_root, "backup.zip");
            SettingsImporter.Backup(new("Fishstrap", _source, new(3, 3, 1)), path);

            using var zip = ZipFile.OpenRead(path);
            Assert.Equal(new[] { "CustomThemes/Neon/Theme.xml", "Icons/a.ico", "Modifications/a.txt", "Modifications/circle/a.txt", "Settings.json" }, zip.Entries.Select(x => x.FullName).OrderBy(x => x));

            Directory.Delete(circle);
        }
    }
}
