using System.IO.Compression;
using System.Reflection;
using Microsoft.Win32;

namespace Bloxstrap
{
    public record ImportSource(string Name, string Folder, Version Version);

    public enum ImportOutcome { Imported, Converted, Skipped, Failed }

    public record ImportResult(string Group, string Name, ImportOutcome Outcome, string? Detail = null);

    public record ImportProgress(string Step, double Fraction);

    /// <summary>
    /// Copies the settings of a Fishstrap, Bloxstrap or Corestrap install. The source folder is only ever read.
    /// </summary>
    public static class SettingsImporter
    {
        private const string FlagsFile = @"Modifications\ClientSettings\ClientAppSettings.json";

        // the app itself, Roblox, and what gets made again: left out of backups, and never copied even when a setting points there
        private static readonly string[] NotTheUsers =
        {
            "State.json", "RobloxState.json", "Data.json", "Versions", "Downloads", "Logs", "Roblox", "Backups",
            "Fishstrap.exe", "Bloxstrap.exe", "Corestrap.exe", "VuneStrap.exe"
        };

        /// <summary>The backup the last import made, or null if there was nothing to back up.</summary>
        public static string? LastBackup { get; private set; }

        public static List<ImportSource> FindSources()
        {
            var sources = new List<ImportSource>();

            foreach (string app in new[] { "Fishstrap", "Bloxstrap", "Corestrap" })
            {
                // Corestrap is Bloxstrap's new name: it kept the uninstall entry, but new installs get their own folder
                var (location, displayVersion) = ReadUninstallKey(app == "Corestrap" ? "Bloxstrap" : app);
                string folder = String.IsNullOrEmpty(location) ? Path.Combine(Paths.LocalAppData, app) : location;

                if (!File.Exists(Path.Combine(folder, "Settings.json"))
                    || (Paths.Initialized && SameFolder(folder, Paths.Base))
                    || sources.Any(x => SameFolder(x.Folder, folder)))
                    continue;

                string name = File.Exists(Path.Combine(folder, "Corestrap.exe")) ? "Corestrap" : app;

                if (!Version.TryParse(displayVersion, out Version? version))
                {
                    string exe = Path.Combine(folder, $"{name}.exe");
                    string? fileVersion = File.Exists(exe) ? FileVersionInfo.GetVersionInfo(exe).FileVersion : null;

                    if (!Version.TryParse(fileVersion, out version))
                        version = app == "Fishstrap" ? new Version(3, 3, 1) : new Version(2, 12, 0);
                }

                sources.Add(new ImportSource(name, folder, version));
            }

            return sources;
        }

        private static (string? Location, string? Version) ReadUninstallKey(string name)
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{name}");
            return (key?.GetValue("InstallLocation") as string, key?.GetValue("DisplayVersion") as string);
        }

        public static List<ImportResult> Import(ImportSource source, IProgress<ImportProgress>? progress = null)
        {
            const string LOG_IDENT = "SettingsImporter::Import";

            var results = new List<ImportResult>();
            LastBackup = null;

            App.Logger.WriteLine(LOG_IDENT, $"Importing from {source.Name} {source.Version} at {source.Folder}");

            if (SameFolder(source.Folder, Paths.Base))
            {
                results.Add(new(Strings.Import_Group_Settings, "Settings.json", ImportOutcome.Failed, Strings.Import_SameFolder));
                return results;
            }

            JsonDocument document;

            try
            {
                using var reader = new StreamReader(OpenShared(Path.Combine(source.Folder, "Settings.json")));
                document = JsonDocument.Parse(reader.ReadToEnd());

                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    throw new JsonException("Settings.json is not a JSON object");
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                results.Add(new(Strings.Import_Group_Settings, "Settings.json", ImportOutcome.Failed, String.Format(Strings.Import_SettingsUnreadable, ex.Message)));
                return results;
            }

            using var _ = document;

            progress?.Report(new(Strings.Import_Step_Backup, 0));

            try
            {
                LastBackup = BackupCurrent("import");
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                results.Add(new(Strings.Import_Group_Backup, Strings.Import_Group_Backup, ImportOutcome.Failed, String.Format(Strings.Import_BackupFailed, ex.Message)));
                return results;
            }

            progress?.Report(new(Strings.Import_Step_Settings, 0.25));

            foreach (var entry in document.RootElement.EnumerateObject())
                ImportSetting(source, entry.Name, entry.Value, results);

            progress?.Report(new(Strings.Import_Step_Files, 0.5));

            ImportMods(source, results);
            ImportThemes(source, results);

            if (Directory.Exists(Path.Combine(source.Folder, "Profiles")))
                results.Add(new(Strings.Import_Group_FastFlags, "Profiles", ImportOutcome.Skipped, Strings.Import_ProfilesUnused));

            progress?.Report(new(Strings.Import_Step_Saving, 0.9));

            App.Settings.Save();

            if (!SettingsSaved())
                results.Add(new(Strings.Import_Group_Settings, "Settings.json", ImportOutcome.Failed, Strings.Import_SaveFailed));

            // loading a missing file would write the old flags back
            if (File.Exists(App.FastFlags.FileLocation))
                App.FastFlags.Load(false);

            progress?.Report(new(Strings.Import_Step_Done, 1));

            foreach (var result in results)
                App.Logger.WriteLine(LOG_IDENT, result.ToString());

            return results;
        }

        public static void Backup(ImportSource source, string zipPath)
        {
            if (IsInside(Path.GetFullPath(zipPath), source.Folder))
                throw new ArgumentException(Strings.Import_BackupInSource);

            Zip(source.Folder, zipPath);
        }

        // Save() only logs and shows a message when it can't write, so callers have to check
        internal static bool SettingsSaved() =>
            App.Settings.LastFileHash == MD5Hash.FromString(JsonSerializer.Serialize(App.Settings.Prop, new JsonSerializerOptions { WriteIndented = true }));

        internal static string? BackupCurrent(string reason)
        {
            if (!UserFiles(Paths.Base).Any())
                return null;

            string name = $"before-{reason}-{DateTime.Now:yyyyMMdd-HHmmss}";
            string path = Path.Combine(Paths.Base, "Backups", $"{name}.zip");

            // two backups in one second must not replace the older backup
            for (int i = 2; File.Exists(path); i++)
                path = Path.Combine(Paths.Base, "Backups", $"{name}-{i}.zip");

            Zip(Paths.Base, path);
            return path;
        }

        private static void Zip(string folder, string zipPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath))!);

            // written to the side, so a failure doesn't destroy a zip that was already there
            string temp = zipPath + ".tmp";

            try
            {
                using (var zip = new ZipArchive(File.Create(temp), ZipArchiveMode.Create))
                {
                    foreach (string file in UserFiles(folder))
                    {
                        using var input = OpenShared(file);
                        using var output = zip.CreateEntry(Path.GetRelativePath(folder, file).Replace('\\', '/')).Open();
                        input.CopyTo(output);
                    }
                }

                File.Move(temp, zipPath, true);
            }
            finally
            {
                File.Delete(temp);
            }
        }

        /// <summary>
        /// Everything an import can overwrite is in here, so a backup of it is complete
        /// </summary>
        private static IEnumerable<string> UserFiles(string folder) => new DirectoryInfo(folder).GetFileSystemInfos()
            .Where(x => !NotTheUsers.Contains(x.Name, StringComparer.OrdinalIgnoreCase))
            .SelectMany(x => x is FileInfo ? new[] { x.FullName } : Files(x.FullName));

        /// <summary>
        /// Every file under a folder. Junctions and symlinks are followed, unless onLink is there to report them.
        /// </summary>
        private static IEnumerable<string> Files(string folder, Action<string>? onLink = null, HashSet<string>? followed = null)
        {
            var directory = new DirectoryInfo(folder);
            followed ??= new();

            if (!directory.Exists)
                yield break;

            if (directory.ResolveLinkTarget(true) is FileSystemInfo target)
            {
                onLink?.Invoke(folder);

                // every place only once, because links can go in circles
                if (onLink is not null || !target.Exists || !followed.Add(target.FullName))
                    yield break;
            }

            foreach (var info in directory.GetFileSystemInfos())
            {
                if (info is DirectoryInfo)
                {
                    foreach (string file in Files(info.FullName, onLink, followed))
                        yield return file;
                }
                else if (onLink is not null && info.LinkTarget is not null)
                    onLink(info.FullName);
                else
                    yield return info.FullName;
            }
        }

        private static FileStream OpenShared(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        private static string FullFolder(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

        private static bool SameFolder(string a, string b) => String.Equals(FullFolder(a), FullFolder(b), StringComparison.OrdinalIgnoreCase);

        private static bool IsInside(string fullPath, string folder) => fullPath.StartsWith(FullFolder(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private static void ImportSetting(ImportSource source, string key, JsonElement value, List<ImportResult> results)
        {
            const string LOG_IDENT = "SettingsImporter::ImportSetting";

            string group = Strings.Import_Group_Settings;
            PropertyInfo? property = typeof(Settings).GetProperty(key);

            if (property is null)
            {
                string reason = key switch
                {
                    "MultiInstanceLaunching" or "UpdateRoblox" or "ChannelHash" or "DownloadingStringFormat" => String.Format(Strings.Import_Removed, "3.1.0"),
                    "ShowServerUptime" => Strings.Import_ServerUptime,
                    _ => Strings.Import_Unknown
                };

                results.Add(new(group, key, ImportOutcome.Skipped, reason));
                return;
            }

            object? imported;
            string? converted = null;

            try
            {
                if (OldNames(source, property.PropertyType) is string[] names)
                {
                    int number = value.GetInt32();
                    imported = Enum.Parse(property.PropertyType, names[number]);

                    if (Convert.ToInt32(imported) != number)
                        converted = String.Format(Strings.Import_Renumbered, imported);
                }
                else
                {
                    imported = value.Deserialize(property.PropertyType);

                    bool nullable = key == nameof(Settings.SelectedCustomTheme);

                    if ((imported is null && !nullable)
                        || (imported is Enum && !Enum.IsDefined(property.PropertyType, imported))
                        || (imported is IEnumerable<string> strings && strings.Any(x => x is null))
                        || (imported is IEnumerable<CustomIntegration> list && list.Any(x => x?.Location is null)))
                        throw new JsonException($"Invalid value for {key}");
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                results.Add(new(group, key, ImportOutcome.Failed, Strings.Import_BadValue));
                return;
            }

            if (key == nameof(Settings.BootstrapperTitle) && (string)imported! is "Fishstrap" or "Bloxstrap" or "Corestrap")
            {
                imported = App.ProjectName;
                converted = String.Format(Strings.Import_Title, App.ProjectName);
            }
            else if (key is nameof(Settings.BootstrapperIconCustomLocation) or nameof(Settings.RobloxIconCustomLocation))
            {
                string path = BringAlong(source, key, (string)imported!, results);

                if (path != (string)imported!)
                {
                    imported = path;
                    converted = Strings.Import_Moved;
                }
            }
            else if (imported is IEnumerable<CustomIntegration> integrations)
            {
                foreach (var integration in integrations)
                {
                    string path = BringAlong(source, key, integration.Location, results, isProgram: true);

                    if (path != integration.Location)
                    {
                        integration.Location = path;
                        converted = Strings.Import_Moved;
                    }
                }
            }

            property.SetValue(App.Settings.Prop, imported);
            results.Add(new(group, key, converted is null ? ImportOutcome.Imported : ImportOutcome.Converted, converted));
        }

        /// <summary>
        /// Enum names in the order the source version numbered them, or null if it numbered them like we do.
        /// </summary>
        private static string[]? OldNames(ImportSource source, Type type)
        {
            bool bloxstrap = source.Name != "Fishstrap"; // or Corestrap
            bool before310 = bloxstrap || source.Version < new Version(3, 1, 0);

            if (type == typeof(BootstrapperStyle) && before310)
            {
                var names = new List<string> { "VistaDialog", "LegacyDialog2008", "LegacyDialog2011", "ProgressDialog", "ClassicFluentDialog", "ByfronDialog", "FluentDialog", "FluentAeroDialog", "CustomDialog" };

                if (!bloxstrap && source.Version >= new Version(3, 0, 3))
                    names.Insert(5, "TwentyFiveDialog");

                return names.ToArray();
            }

            if (type == typeof(CleanerOptions) && before310)
                return new[] { "Never", "OneDay", "OneWeek", "OneMonth", "TwoMonths" };

            // Bloxstrap has no IconFishstrap in front
            if (type == typeof(BootstrapperIcon) && bloxstrap)
                return new[] { "IconBloxstrap", "Icon2008", "Icon2011", "IconEarly2015", "IconLate2015", "Icon2017", "Icon2019", "Icon2022", "IconCustom" };

            return null;
        }

        /// <summary>
        /// A file inside the source folder goes away with the old app, so copy it and point at the copy.
        /// </summary>
        private static string BringAlong(ImportSource source, string key, string path, List<ImportResult> results, bool isProgram = false)
        {
            if (!Path.IsPathFullyQualified(path) || !IsInside(Path.GetFullPath(path), source.Folder))
                return path;

            string relative = Path.GetRelativePath(source.Folder, Path.GetFullPath(path));
            string[] parts = relative.Split(Path.DirectorySeparatorChar);

            bool excluded = NotTheUsers.Contains(parts[0], StringComparer.OrdinalIgnoreCase);

            bool linked = Enumerable.Range(1, parts.Length)
                .Any(i => new FileInfo(Path.Combine(source.Folder, Path.Combine(parts[..i]))).LinkTarget is not null);

            string destination = Path.Combine(Paths.Base, relative);

            if (excluded || linked)
            {
                results.Add(new(Strings.Import_Group_Settings, key, ImportOutcome.Failed, String.Format(Strings.Import_FileNotCopied, path)));
                return path;
            }

            // a program needs the files next to it
            bool copied = isProgram && parts.Length > 1
                ? CopyFolder(source, Path.GetDirectoryName(relative)!, Strings.Import_Group_Settings, results).Contains(relative, StringComparer.OrdinalIgnoreCase)
                : CopyFile(Path.Combine(source.Folder, relative), destination, Strings.Import_Group_Settings, key, results);

            return copied ? destination : path;
        }

        private static bool CopyFile(string from, string to, string group, string name, List<ImportResult> results)
        {
            const string LOG_IDENT = "SettingsImporter::CopyFile";

            try
            {
                // the source is opened first, so a locked file leaves ours as it was
                using var input = OpenShared(from);

                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                Filesystem.AssertReadOnly(to);

                using var output = File.Create(to);
                input.CopyTo(output);

                return true;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                results.Add(new(group, name, ImportOutcome.Failed, ex.Message));
                return false;
            }
        }

        /// <summary>
        /// Merges one of the source's folders into ours and returns what got copied, relative to the source folder.
        /// </summary>
        private static List<string> CopyFolder(ImportSource source, string folder, string group, List<ImportResult> results)
        {
            const string LOG_IDENT = "SettingsImporter::CopyFolder";

            var copied = new List<string>();

            try
            {
                var files = Files(Path.Combine(source.Folder, folder),
                    link => results.Add(new(group, Path.GetRelativePath(source.Folder, link), ImportOutcome.Skipped, Strings.Import_Link)));

                foreach (string file in files)
                {
                    string relative = Path.GetRelativePath(source.Folder, file);

                    if (relative.Equals(FlagsFile, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (CopyFile(file, Path.Combine(Paths.Base, relative), group, relative, results))
                        copied.Add(relative);
                }
            }
            catch (Exception ex)
            {
                // shortcut: an unlistable subfolder ends this folder's copy, walk folder by folder if that ever happens
                App.Logger.WriteException(LOG_IDENT, ex);
                results.Add(new(group, folder, ImportOutcome.Failed, ex.Message));
            }

            return copied;
        }

        private static void ImportMods(ImportSource source, List<ImportResult> results)
        {
            const string LOG_IDENT = "SettingsImporter::ImportMods";

            var copied = CopyFolder(source, "Modifications", Strings.Import_Group_Mods, results);

            if (copied.Count > 0)
                results.Add(new(Strings.Import_Group_Mods, "Modifications", ImportOutcome.Imported, String.Format(Strings.Import_FileCount, copied.Count)));

            string font = Path.GetRelativePath(Paths.Base, Paths.CustomFont);

            if (copied.Contains(font, StringComparer.OrdinalIgnoreCase))
                results.Add(new(Strings.Import_Group_Mods, Path.GetFileName(font), ImportOutcome.Imported, Strings.Import_Font));

            string flags = Path.Combine(source.Folder, FlagsFile);

            if (!File.Exists(flags))
                return;

            int count;

            try
            {
                // a linked folder was already reported as skipped above
                if (new[] { "Modifications", @"Modifications\ClientSettings", FlagsFile }.Any(x => new FileInfo(Path.Combine(source.Folder, x)).LinkTarget is not null))
                    return;

                using var reader = new StreamReader(OpenShared(flags));
                count = JsonSerializer.Deserialize<Dictionary<string, object>>(reader.ReadToEnd())!.Count;
            }
            catch (Exception ex)
            {
                // copying a broken file would cost the user the flags they have now
                App.Logger.WriteException(LOG_IDENT, ex);
                results.Add(new(Strings.Import_Group_FastFlags, FlagsFile, ImportOutcome.Failed, ex.Message));
                return;
            }

            if (CopyFile(flags, Path.Combine(Paths.Base, FlagsFile), Strings.Import_Group_FastFlags, FlagsFile, results))
                results.Add(new(Strings.Import_Group_FastFlags, "ClientAppSettings.json", ImportOutcome.Imported, String.Format(Strings.Import_FlagCount, count)));
        }

        private static void ImportThemes(ImportSource source, List<ImportResult> results)
        {
            var copied = CopyFolder(source, "CustomThemes", Strings.Import_Group_Themes, results);

            foreach (string theme in copied.Select(x => x.Split(Path.DirectorySeparatorChar)[1]).Distinct(StringComparer.OrdinalIgnoreCase))
                results.Add(new(Strings.Import_Group_Themes, theme, ImportOutcome.Imported));
        }
    }
}
