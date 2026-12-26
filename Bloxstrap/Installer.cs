using System.IO;
using System.Windows;
using System.Xml.Linq;
using Bloxstrap.AppData;
using Microsoft.Win32;

namespace Bloxstrap
{
    internal class Installer
    {
        /// <summary>
        /// Should this version automatically open the release notes page?
        /// Recommended for major updates only.
        /// </summary>
        private const bool OpenReleaseNotes = true;

        // the bootstrappers we share this PC with, in the order they get the Roblox links back
        // Bloxstrap was renamed to Corestrap in 2.12.0, but kept its uninstall entry
        private static readonly (string UninstallName, string Exe)[] OtherBootstrappers = { ("Fishstrap", "Fishstrap"), ("Bloxstrap", "Corestrap"), ("Bloxstrap", "Bloxstrap") };

        private static string DesktopShortcut => Path.Combine(Paths.Desktop, $"{App.ProjectName}.lnk");

        private static string StartMenuShortcut => Path.Combine(Paths.WindowsStartMenu, $"{App.ProjectName}.lnk");

        public string InstallLocation = Path.Combine(Paths.LocalAppData, App.ProjectName);

        public bool ExistingDataPresent => File.Exists(Path.Combine(InstallLocation, "Settings.json"));

        public bool CreateDesktopShortcuts = true;

        public bool CreateStartMenuShortcuts = true;

        public bool IsImplicitInstall = false;

        public string InstallLocationError { get; set; } = "";

        public void DoInstall()
        {
            const string LOG_IDENT = "Installer::DoInstall";

            App.Logger.WriteLine(LOG_IDENT, "Beginning installation");

            // should've been created earlier from the write test anyway
            Directory.CreateDirectory(InstallLocation);

            Paths.Initialize(InstallLocation);

            if (!IsImplicitInstall)
            {
                Filesystem.AssertReadOnly(Paths.Application);

                try
                {
                    File.Copy(Paths.Process, Paths.Application, true);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Could not overwrite executable");
                    App.Logger.WriteException(LOG_IDENT, ex);

                    Frontend.ShowMessageBox(Strings.Installer_Install_CannotOverwrite, MessageBoxImage.Error);
                    App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
                }
            }

            using (var uninstallKey = Registry.CurrentUser.CreateSubKey(App.UninstallKey))
            {
                uninstallKey.SetValueSafe("DisplayIcon", $"{Paths.Application},0");
                uninstallKey.SetValueSafe("DisplayName", App.ProjectName);

                uninstallKey.SetValueSafe("DisplayVersion", App.Version);

                if (uninstallKey.GetValue("InstallDate") is null)
                    uninstallKey.SetValueSafe("InstallDate", DateTime.Now.ToString("yyyyMMdd"));

                uninstallKey.SetValueSafe("InstallLocation", Paths.Base);
                uninstallKey.SetValueSafe("NoRepair", 1);
                uninstallKey.SetValueSafe("Publisher", App.ProjectOwner);
                uninstallKey.SetValueSafe("ModifyPath", $"\"{Paths.Application}\" -settings");
                uninstallKey.SetValueSafe("QuietUninstallString", $"\"{Paths.Application}\" -uninstall -quiet");
                uninstallKey.SetValueSafe("UninstallString", $"\"{Paths.Application}\" -uninstall");
                uninstallKey.SetValueSafe("HelpLink", App.ProjectHelpLink);
                uninstallKey.SetValueSafe("URLInfoAbout", App.ProjectSupportLink);
                uninstallKey.SetValueSafe("URLUpdateInfo", App.ProjectDownloadLink);
            }

            WindowsRegistry.RegisterApis();

            // only register player, for the scenario where the user installs bloxstrap, closes it,
            // and then launches from the website expecting it to work
            // studio can be implicitly registered when it's first launched manually
            WindowsRegistry.RegisterPlayer();

            if (CreateDesktopShortcuts)
                Shortcut.Create(Paths.Application, "", DesktopShortcut);

            if (CreateStartMenuShortcuts)
                Shortcut.Create(Paths.Application, "", StartMenuShortcut);

            // existing configuration persisting from an earlier install
            App.Settings.Load(false);
            App.State.Load(false);
            App.FastFlags.Load(false);

            if (App.IsStudioVisible)
                WindowsRegistry.RegisterStudio();

            App.Settings.Save();

            App.Logger.WriteLine(LOG_IDENT, "Installation finished");

        }

        private bool ValidateLocation()
        {
            // prevent from installing to the root of a drive
            if (InstallLocation.Length <= 3)
                return false;

            // unc path, just to be safe
            if (InstallLocation.StartsWith("\\\\"))
                return false;

            if (InstallLocation.StartsWith(Path.GetTempPath(), StringComparison.InvariantCultureIgnoreCase)
                || InstallLocation.Contains("\\Temp\\", StringComparison.InvariantCultureIgnoreCase))
                return false;

            // prevent from installing to a onedrive folder
            if (InstallLocation.Contains("OneDrive", StringComparison.InvariantCultureIgnoreCase))
                return false;

            // prevent from installing to an essential user profile folder (e.g. Documents, Downloads, Contacts idk)
            if (String.Compare(Directory.GetParent(InstallLocation)?.FullName, Paths.UserProfile, StringComparison.InvariantCultureIgnoreCase) == 0)
                return false;

            // prevent from installing into the program files folder
            if (InstallLocation.Contains("Program Files"))
                return false;

            // our files and uninstaller must never mix with another bootstrapper's
            var otherFolders = OtherBootstrappers.SelectMany(x => new[] { Path.Combine(Paths.LocalAppData, x.Exe), GetInstallLocation(x.UninstallName) });

            if (IsInside(InstallLocation, otherFolders))
                return false;

            if (InstallLocation.Contains("WindowsApps"))
                return false;

            return true;
        }

        public bool CheckInstallLocation()
        {
            if (string.IsNullOrEmpty(InstallLocation))
            {
                InstallLocationError = Strings.Menu_InstallLocation_NotSet;
            }
            else if (!ValidateLocation())
            {
                InstallLocationError = Strings.Menu_InstallLocation_CantInstall;
            }
            else
            {
                if (!IsImplicitInstall && !IsFreeOrOurs(InstallLocation))
                {
                    string suggestedChange = InstallLocation;

                    while (!IsFreeOrOurs(suggestedChange))
                        suggestedChange = Path.Combine(suggestedChange, App.ProjectName);

                    MessageBoxResult result = Frontend.ShowMessageBox(
                        String.Format(Strings.Menu_InstallLocation_NotEmpty, suggestedChange),
                        MessageBoxImage.Information,
                        MessageBoxButton.OKCancel,
                        MessageBoxResult.OK
                    );

                    if (result != MessageBoxResult.OK)
                        return false;

                    InstallLocation = suggestedChange;
                }

                try
                {
                    // check if we can write to the directory (a bit hacky but eh)
                    string testFile = Path.Combine(InstallLocation, $"{App.ProjectName}WriteTest.txt");

                    Directory.CreateDirectory(InstallLocation);
                    File.WriteAllText(testFile, "");
                    File.Delete(testFile);
                }
                catch (UnauthorizedAccessException)
                {
                    InstallLocationError = Strings.Menu_InstallLocation_NoWritePerms;
                }
                catch (Exception ex)
                {
                    InstallLocationError = ex.Message;
                }
            }

            return String.IsNullOrEmpty(InstallLocationError);
        }

        /// <summary>
        /// Uninstalling deletes folders by name (Downloads, Logs, ...), so we never share a folder with the user's own files.
        /// Our name alone doesn't make a folder ours, it also has to hold our settings or be the default one.
        /// </summary>
        internal static bool IsFreeOrOurs(string folder) =>
            !Directory.Exists(folder)
            || !Directory.EnumerateFileSystemEntries(folder).Any()
            || folder.EndsWith(App.ProjectName, StringComparison.InvariantCultureIgnoreCase)
                && (File.Exists(Path.Combine(folder, "Settings.json"))
                    || folder.Equals(Path.Combine(Paths.LocalAppData, App.ProjectName), StringComparison.OrdinalIgnoreCase));

        internal static bool IsInside(string path, IEnumerable<string?> folders)
        {
            static string Normalise(string value) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(value)) + Path.DirectorySeparatorChar;

            string target = Normalise(path);

            return folders.Any(folder => !String.IsNullOrWhiteSpace(folder) && target.StartsWith(Normalise(folder), StringComparison.OrdinalIgnoreCase));
        }

        private static string? GetInstallLocation(string uninstallName)
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{uninstallName}");
            return key?.GetValue("InstallLocation") as string;
        }

        internal static bool OwnsLink(string? command, string application) =>
            command is not null && command.StartsWith($"\"{application}\"", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Who gets a Roblox link that we're giving up. Null means nobody.
        /// </summary>
        internal static (string Handler, string Args)? NextLinkOwner(string? stockExe, string stockArgs, string mode, IEnumerable<string> bootstrappers)
        {
            if (stockExe is not null)
                return (stockExe, stockArgs);

            string? other = bootstrappers.FirstOrDefault();

            return other is null ? null : (other, $"-{mode} \"%1\"");
        }

        private static string? GetClassValue(string subKey)
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{subKey}");
            return key?.GetValue("") as string;
        }

        private static void HandOverRobloxLinks()
        {
            const string LOG_IDENT = "Installer::HandOverRobloxLinks";

            string? player = GetInstallLocation("roblox-player") is string playerFolder ? Path.Combine(playerFolder, App.RobloxPlayerAppName) : null;
            string? studio = GetInstallLocation("roblox-studio") is string studioFolder ? Path.Combine(studioFolder, App.RobloxStudioAppName) : null;

            var bootstrappers = new List<string>();

            foreach (var (uninstallName, exe) in OtherBootstrappers)
            {
                if (GetInstallLocation(uninstallName) is string folder && File.Exists(Path.Combine(folder, $"{exe}.exe")))
                    bootstrappers.Add(Path.Combine(folder, $"{exe}.exe"));
            }

            const string placeClass = "Roblox.Place";

            var links = new (string Key, string? Stock, string StockArgs, string Mode)[]
            {
                ("roblox", player, "%1", "player"),
                ("roblox-player", player, "%1", "player"),
                ("roblox-studio", studio, "%1", "studio"),
                ("roblox-studio-auth", studio, "%1", "studio"),
                (placeClass, studio, "-ide \"%1\"", "studio")
            };

            foreach (var link in links)
            {
                try
                {
                    // another app may have taken the link since we registered it
                    if (!OwnsLink(GetClassValue($@"{link.Key}\shell\open\command"), Paths.Application))
                        continue;

                    var next = NextLinkOwner(link.Stock, link.StockArgs, link.Mode, bootstrappers);

                    if (next is null)
                    {
                        WindowsRegistry.Unregister(link.Key);

                        if (link.Key != placeClass)
                            continue;

                        foreach (string extension in new[] { ".rbxl", ".rbxlx" })
                        {
                            if (GetClassValue(extension) == placeClass)
                                WindowsRegistry.Unregister(extension);
                        }
                    }
                    else if (link.Key == placeClass)
                    {
                        WindowsRegistry.RegisterStudioFileClass(next.Value.Handler, next.Value.Args);
                    }
                    else
                    {
                        WindowsRegistry.RegisterProtocol(link.Key, "Roblox", next.Value.Handler, next.Value.Args);
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to hand over {link.Key}");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }
        }

        /// <summary>
        /// What uninstalling removes. Anything not listed here is the user's and stays.
        /// The executable is deleted separately, once it has exited.
        /// </summary>
        internal static List<string> PathsToDelete(string baseDirectory, bool keepData, string sharedRobloxFolder)
        {
            var names = new List<string>
            {
                "Versions", "Downloads", "Updates", "ModManifest.txt",
                "State.json", "State.json.bak", "RobloxState.json", "RobloxState.json.bak", "Data.json"
            };

            if (!keepData)
            {
                names.AddRange(new[]
                {
                    "Settings.json", "Settings.json.bak", "Modifications", "CustomThemes", "Profiles", "Profiles.json",
                    "Backups", "GameIcons", Strings.Paths_Icons, "Integrations", "Fleasion", "Logs", "Roblox"
                });
            }

            // the shared Roblox folder holds the login and settings of every bootstrapper, never delete it
            return names.Select(name => Path.Combine(baseDirectory, name))
                .Where(path => !String.Equals(path, sharedRobloxFolder, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        internal static void DeletePath(string path)
        {
            if (Directory.Exists(path))
            {
                Filesystem.AssertReadOnlyDirectory(path);
                Directory.Delete(path, true);
            }
            else if (File.Exists(path))
            {
                Filesystem.AssertReadOnly(path);
                File.Delete(path);
            }
        }

        /// <summary>
        /// cmd.exe arguments that delete the executable once it has exited, then the folder only if it's empty
        /// </summary>
        internal static string DeleteAfterExitArguments(string application, string baseDirectory)
        {
            // Data.json goes again because the background fetch can write it while we're uninstalling
            string dataFile = Path.Combine(baseDirectory, "Data.json");

            // shortcut: gives up after about 2 minutes, wait on our process id if the final message box is left open longer than that
            return $"/c for /l %i in (1,1,120) do @(ping -n 2 127.0.0.1 >nul & del /f /q \"{application}\" \"{dataFile}\" >nul 2>&1 & " +
                $"if not exist \"{application}\" (rmdir \"{baseDirectory}\" >nul 2>&1 & exit))";
        }

        public static void DoUninstall(bool keepData)
        {
            const string LOG_IDENT = "Installer::DoUninstall";

            var processes = new List<Process>();
            
            if (!String.IsNullOrEmpty(App.RobloxState.Prop.Player.VersionGuid))
                processes.AddRange(Process.GetProcessesByName(Path.GetFileNameWithoutExtension(App.RobloxPlayerAppName)));

            if (App.IsStudioVisible)
                processes.AddRange(Process.GetProcessesByName(Path.GetFileNameWithoutExtension(App.RobloxStudioAppName)));

            // prompt to shutdown roblox if its currently running
            if (processes.Any())
            {
                var result = Frontend.ShowMessageBox(
                    Strings.Bootstrapper_Uninstall_RobloxRunning,
                    MessageBoxImage.Information,
                    MessageBoxButton.OKCancel,
                    MessageBoxResult.Cancel // a quiet uninstall must not close Studio with unsaved work
                );

                if (result != MessageBoxResult.OK)
                {
                    App.Terminate(ErrorCode.ERROR_CANCELLED);
                    return;
                }

                try
                {
                    foreach (var process in processes)
                    {
                        process.Kill();
                        process.Close();
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to close process! {ex}");
                }
            }

            HandOverRobloxLinks();

            var cleanupSequence = new List<Action>
            {
                () =>
                {
                    foreach (var file in Directory.GetFiles(Paths.Desktop).Where(x => x.EndsWith("lnk")))
                    {
                        var shortcut = ShellLink.Shortcut.ReadFromFile(file);

                        if (shortcut.ExtraData.EnvironmentVariableDataBlock?.TargetUnicode == Paths.Application)
                            File.Delete(file);
                    }
                },

                () => File.Delete(StartMenuShortcut)
            };

            string sharedRobloxFolder = Path.Combine(Paths.LocalAppData, "Roblox");

            foreach (string path in PathsToDelete(Paths.Base, keepData, sharedRobloxFolder))
                cleanupSequence.Add(() => DeletePath(path));

            cleanupSequence.Add(() => Registry.CurrentUser.DeleteSubKeyTree(App.ApisKey, false));
            cleanupSequence.Add(() => Registry.CurrentUser.DeleteSubKey(App.UninstallKey));

            foreach (var process in cleanupSequence)
            {
                try
                {
                    process();
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Encountered exception when running cleanup sequence (#{cleanupSequence.IndexOf(process)})");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            if (Directory.Exists(Paths.Base))
            {
                // this is definitely one of the workaround hacks of all time
                Process.Start(new ProcessStartInfo()
                {
                    FileName = "cmd.exe",
                    Arguments = DeleteAfterExitArguments(Paths.Application, Paths.Base),
                    WorkingDirectory = Path.GetTempPath(), // a folder that's some process's working directory can't be removed
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
        }

        public static void HandleUpgrade()
        {
            const string LOG_IDENT = "Installer::HandleUpgrade";

            if (!File.Exists(Paths.Application) || Paths.Process == Paths.Application)
                return;

            // 2.0.0 downloads updates to <BaseFolder>/Updates so lol
            bool isAutoUpgrade = App.LaunchSettings.UpgradeFlag.Active
                || Paths.Process.StartsWith(Path.Combine(Paths.Base, "Updates"))
                || Paths.Process.StartsWith(Path.Combine(Paths.LocalAppData, "Temp"))
                || Paths.Process.StartsWith(Paths.TempUpdates);

            var existingVer = FileVersionInfo.GetVersionInfo(Paths.Application).ProductVersion;
            var currentVer = FileVersionInfo.GetVersionInfo(Paths.Process).ProductVersion;

            if (MD5Hash.FromFile(Paths.Process) == MD5Hash.FromFile(Paths.Application))
                return;

            if (currentVer is not null && existingVer is not null && Utilities.CompareVersions(currentVer, existingVer) == VersionComparison.LessThan)
            {
                var result = Frontend.ShowMessageBox(
                    Strings.InstallChecker_VersionLessThanInstalled,
                    MessageBoxImage.Question,
                    MessageBoxButton.YesNo
                );

                if (result != MessageBoxResult.Yes)
                    return;
            }

            // silently upgrade version if the command line flag is set or if we're launching from an auto update
            if (!isAutoUpgrade)
            {
                var result = Frontend.ShowMessageBox(
                    Strings.InstallChecker_VersionDifferentThanInstalled,
                    MessageBoxImage.Question,
                    MessageBoxButton.YesNo
                );

                if (result != MessageBoxResult.Yes)
                    return;
            }

            App.Logger.WriteLine(LOG_IDENT, "Doing upgrade");

            Filesystem.AssertReadOnly(Paths.Application);

            using (var ipl = new InterProcessLock("AutoUpdater", TimeSpan.FromSeconds(5)))
            {
                if (!ipl.IsAcquired)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Failed to update! (Could not obtain singleton mutex)");
                    Frontend.ShowMessageBox(string.Format(Strings.Menu_Channel_Update_Blocked, App.Version), MessageBoxImage.Error);
                    return;
                }
            }

            // prior to 2.8.0, auto-updating was handled with this... bruteforce method
            // now it's handled with the system mutex you see above, but we need to keep this logic for <2.8.0 versions
            for (int i = 1; i <= 10; i++)
            {
                try
                {
                    File.Copy(Paths.Process, Paths.Application, true);
                    break;
                }
                catch (Exception ex)
                {
                    if (i == 1)
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Waiting for write permissions to update version");
                    }
                    else if (i == 10)
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Failed to update! (Could not get write permissions after 10 tries/5 seconds)");
                        App.Logger.WriteException(LOG_IDENT, ex);
                        Frontend.ShowMessageBox(string.Format(Strings.Menu_Channel_Update_Blocked, App.Version), MessageBoxImage.Error);
                        return;
                    }

                    Thread.Sleep(500);
                }
            }

            using (var uninstallKey = Registry.CurrentUser.CreateSubKey(App.UninstallKey))
            {
                uninstallKey.SetValueSafe("DisplayVersion", App.Version);

                uninstallKey.SetValueSafe("Publisher", App.ProjectOwner);
                uninstallKey.SetValueSafe("HelpLink", App.ProjectHelpLink);
                uninstallKey.SetValueSafe("URLInfoAbout", App.ProjectSupportLink);
                uninstallKey.SetValueSafe("URLUpdateInfo", App.ProjectDownloadLink);
            }

            if (currentVer is null)
                return;

            if (isAutoUpgrade)
            {
#pragma warning disable CS0162 // Unreachable code detected
                if (OpenReleaseNotes)
                    Utilities.ShellExecute($"{App.ProjectDownloadLink}/tag/v{currentVer}");
#pragma warning restore CS0162 // Unreachable code detected
            }
            else
            {
                Frontend.ShowMessageBox(
                    string.Format(Strings.InstallChecker_Updated, currentVer),
                    MessageBoxImage.Information,
                    MessageBoxButton.OK
                );
            }
        }
    }
}
