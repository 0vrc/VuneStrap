# How VuneStrap is put together

VuneStrap is one Windows program, `VuneStrap.exe`, written in C# with WPF on .NET 6. The same file is the installer, the launcher, the settings window and the background helper. The command line decides which of them runs.

## Why the code still says Bloxstrap

Fishstrap is built on Bloxstrap and never renamed the source folder or the `Bloxstrap` namespace. VuneStrap keeps both. Renaming them would touch almost every file, hide VuneStrap's own changes in the history, and make it hard to bring over a fix from Fishstrap. Everything that a user, Windows or GitHub sees says VuneStrap: `App.ProjectName` supplies the name for folders, registry keys and mutexes.

The repository is a GitHub fork of [Corestrap](https://github.com/selvoxel/corestrap), formerly Bloxstrap, so its history has Corestrap's commits and VuneStrap's. VuneStrap's code starts at commit `10a9f8f`, which is Fishstrap 3.3.1 as published. `git diff 10a9f8f` shows everything that VuneStrap changed. Corestrap's commits that are newer than what Fishstrap 3.3.1 took over are in the history, but their changes aren't in the files.

## From start to Roblox

1. `App.OnStartup` reads the uninstall entry in the registry to find the install folder. If there is none, `LaunchHandler.LaunchInstaller` opens the install wizard. With `-quiet` it installs without the wizard, and imports settings from Fishstrap or Bloxstrap unless VuneStrap already has its own.
2. If VuneStrap is installed, `App.OnStartup` opens a log file, loads the settings files and passes the command line to `LaunchHandler.ProcessLaunchArgs`. Log names only go down to the second. If the file already exists, VuneStrap quits, so that a double click doesn't start Roblox twice. A start with `-upgrade`, `-watcher` or `-backgroundupdater` comes from VuneStrap itself, so its log has a name of its own.
3. `ProcessLaunchArgs` starts the first mode that matches:

| Argument | What runs |
| --- | --- |
| `-uninstall` | the uninstaller |
| `-settings`, `-menu` or `-preferences` | the settings window |
| `-watcher` | the helper that follows a running game |
| `-backgroundupdater` | a Roblox update without a window |
| `-discordjoin` | joining a friend's game from Discord |
| `-player` or `-studio`, or a Roblox link | the bootstrapper |
| `-bloxshade` | a notice that Bloxshade isn't supported anymore |
| none | the launch menu |

4. `Bootstrapper.Run` checks for a VuneStrap update (see [Updates](#updates)), asks Roblox which version is current, downloads and extracts missing packages, applies mods and fast flags, and starts Roblox. With **Roblox upgrades** off, `GetLatestVersionInfo` takes the installed version instead of asking.
5. If a feature needs it, the bootstrapper starts a second VuneStrap with `-watcher`. `ActivityWatcher` reads Roblox's log file to learn which game is running. `DiscordRichPresence`, the tray menu and `WindowManipulation` use that information. The watcher also runs the [shaders](#shaders).

### Fleasion

[Fleasion](https://github.com/fleasion/Fleasion) is a separate program that replaces Roblox's textures and sounds. VuneStrap downloads it when the user asks, starts it, and follows the Roblox that it restarts. It does nothing else with it. VuneStrap doesn't contain any of its code, which has a different licence (GPL-3.0). It only starts the file in `FleasionLocation`.

If that file is missing, `Fleasion.FindInstalled` looks for one that was installed without VuneStrap. It reads only what Fleasion itself leaves in Windows: its startup entry in the registry, a Fleasion that is open, and its Start menu shortcut. It skips a file that is gone, and release 2.4.1 and older ones. It never searches the disk, because there are fake downloads. **Integrations** calls it when the page opens and when the user comes back to the window. If the user has already chosen another file, that one stays, and a row offers the installed one.

The user chooses that file or clicks **Download**. `Fleasion.Download` then gets the Windows file of the newest release in Fleasion's own GitHub repository, refuses it without a matching checksum, and saves it as `Fleasion\Fleasion.exe` in VuneStrap's folder. Release 2.4.1 and older ones stop the current Roblox from starting. While the newest release is one of those, `Fleasion.Download` gets the newest release of [0vrc/Fleasion-unofficial](https://github.com/0vrc/Fleasion-unofficial) instead, a fork without code changes. The name has no version, so a new download replaces the old one. Backups leave this file out, and uninstalling removes it together with the settings. `Integrations/Fleasion.cs` holds all of this.

By default, Fleasion clears Roblox's cache when it starts and Roblox isn't open yet, and its replacements need that. So with **Start Fleasion with Roblox** on, `StartRoblox` starts it with `--no-dashboard` and waits until it is ready. Fleasion is ready when it listens on `127.0.0.1:58443`. VuneStrap reads that from Windows' list of listening ports and never connects. Roblox starts after 20 seconds at the latest, because Fleasion uses another port if Windows has reserved this one or if the user switched it to its Hosts File mode. If Fleasion runs already, there is nothing to start or to wait for.

The watcher follows one process ID. Fleasion closes the Roblox that VuneStrap started and opens it again itself, so the ID changes. When Roblox closes and either it or Fleasion started less than a minute ago, `Fleasion.FindRestartedRoblox` waits up to 10 seconds for a new Roblox. If there is one, the watcher starts another watcher for it and ends.

VuneStrap recognises a running Fleasion by its process name: a release has the version in its name, so everything that starts with "Fleasion" counts, and so does the name of the chosen file.

### Fast flags

Roblox reads only the flags on [its allowlist](https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569) and can remove one at any time. `FastFlagManager.SignatureFlags` holds the **VuneStrap Signature FPS presets** of the Fast Flag Editor. It has a value for every flag in every preset, so choosing a preset leaves nothing of the one before. VuneStrap doesn't store which preset is active: the editor compares the flags. A new install starts with **Quality**.

## Shaders

The watcher starts `ShaderOverlay`, which waits until `UseShaders` is on and Roblox is the active window. Then it captures the Roblox window with Windows.Graphics.Capture, puts each picture through the pixel shader in `Resources/Shaders.hlsl` on Direct3D 11, and shows it in a click-through window on top of the game. F8 turns it off and on. After a problem, such as a new graphics driver, it shows a notification once and keeps trying, each time after a longer pause.

VuneStrap uses capture and an overlay so that it doesn't have to inject code into Roblox, open Roblox's process for this or change its files. The price is some graphics performance and a delay of about one screen refresh. The overlay only runs while Roblox is the active window, so it never covers another program that you switched to. It can't be seen in exclusive fullscreen, and Windows 10 draws a yellow frame around the captured window. It needs Windows 10 version 1903.

The code is in `Integrations/Shaders`. `ShaderRenderer` is the Direct3D part, which the preview on the **Shaders** page uses too. `WindowCapture` gets the pictures from Windows. Its interfaces are written by hand, because Microsoft's package for them would add 25 MB to the download. `ShaderOverlay` is the window on top, with a thread of its own. `Models/ShaderEffects.cs` holds the values and presets, and the `Shaders` setting stores the chosen values. The watcher is a separate process from the settings window, so the overlay looks ten times a second whether the settings file has changed.

## Updates

`Updater` compares the installed version with the latest published release of this repository, downloads the first file of a newer one to `%TEMP%\VuneStrap\Updates`, checks it against the SHA-256 checksum that GitHub lists, and starts it with `-upgrade`. `Installer.HandleUpgrade` then waits for the old version to quit and replaces the installed exe. The downloaded file has the version in its name, so an older download is never started again.

Two places use `Updater`:

- `Bootstrapper.CheckForUpdates`, before Roblox starts, if **Automatically update VuneStrap** is on.
- **Update VuneStrap** on the **Deployment** page. It checks when the settings window opens, and downloads and restarts when the user clicks. The new version opens the settings window again.

The installed exe can't be replaced while another VuneStrap runs from it, for example the one that follows a game. Roblox then starts without the update, and the settings page asks the user to close the other one.

## Where data lives

Everything is in the install folder, by default `%LocalAppData%\VuneStrap`.

| Path | Contents | Class |
| --- | --- | --- |
| `Settings.json` | the settings | `Models/Persistable/Settings` |
| `State.json` | window position, last page, answers to one-time questions | `Models/Persistable/State` |
| `RobloxState.json` | installed Roblox versions and package hashes | `Models/Persistable/RobloxState` |
| `Data.json` | the last alerts and package lists from Fishstrap's server | `RemoteDataManager` |
| `Modifications` | files that replace Roblox's own, including `ClientSettings\ClientAppSettings.json` with the fast flags | `Bootstrapper.ApplyModifications`, `FastFlagManager` |
| `CustomThemes` | launch screens made by users | `CustomDialog` |
| `Backups` | zip files made before an import or a reset | `SettingsImporter` |
| `Versions`, `Downloads`, `Logs` | Roblox itself, downloaded packages, log files | `Bootstrapper`, `Logger` |

`JsonManager<T>` loads and saves the JSON files. It stores enums as numbers, so the order of an enum's members is part of the file format. Add new members at the end.

The **Global Settings** page is different. It edits Roblox's own `GlobalBasicSettings_13.xml` through `GlobalSettingsManager`.

## Import

`SettingsImporter` finds Fishstrap and Bloxstrap through their uninstall entries. It opens their files for reading only.

Fishstrap renumbered its launch styles in 3.0.3 and 3.1.0, so number 7 means something else in each version. The importer therefore converts enums by the version that wrote the file and matches them by name. It reports each setting as imported, converted, skipped or failed. A setting that VuneStrap doesn't know is reported as skipped, with the reason.

Files that a setting points to, such as a custom icon, are copied when they are inside the other app's folder. The setting then points to the copy. For a custom integration, the importer copies the whole folder that the program is in.

Before an import or a reset, `BackupCurrent` puts everything in VuneStrap's folder into a zip, except Roblox itself, the exe, and files that the app makes again. An import therefore can't overwrite anything that isn't in the zip.

## Installing next to other bootstrappers

`Installer` has three rules that Fishstrap doesn't have:

- It refuses the folder of another bootstrapper, and creates a `VuneStrap` folder if the chosen one isn't empty.
- When it uninstalls, it gives the `roblox:` and `roblox-player:` links back. The order is the official Roblox app, then Fishstrap, then Bloxstrap. It leaves links alone that another app has taken over since.
- It never deletes `%LocalAppData%\Roblox`, because the official app and other bootstrappers share it.

## The interface

`App.xaml` merges the style files in a fixed order: WPF-UI's theme, WPF-UI's controls, VuneStrap's colours (`UI/Style/Dark.xaml` or `Light.xaml`), `Default.xaml`, and `Controls.xaml` last. `WpfUiWindow.ApplyTheme` swaps the colour file when the theme changes, so pages refer to colours with `DynamicResource`.

Each colour file has one accent, `AccentColor`. `ApplyTheme` gives it to WPF-UI, which uses it for switches, main buttons, links and focus rings, and writes on it in black or white. Icons are neutral grey, and the accent also marks the selected page. A test checks that text and the accent have enough contrast.

The icon is a V plaited from two straps. The strand in front is solid, and the strand behind it is open. `Scripts/make-icon.py` draws every size, with fewer details in small ones. It takes the accent colour from `Dark.xaml`, and the dark colour is fixed in the script. Run it again after you change `AccentColor`.

The settings window has a frame and a sheet. The title bar with the search box, the sidebar and the bottom bar lie on the window background. The page is a lighter sheet (`ContentBackgroundBrush`) on top of it, and the groups on the sheet are lighter again. **Save and Launch** is the main button.

The window has a **Home** page with a large picture, a **Play** button and quick access cards. The picture, `Resources/Scene.jpg`, is VuneStrap's own, and the preview on the **Shaders** page uses it too. `Scripts/make-scene.py` draws it and needs Pillow and numpy.

The building blocks of a settings page are in `UI/Elements/Controls`:

- `SettingsGroup` is a titled, rounded list.
- `OptionControl` is one setting in that list: a title, a description, an optional help link and the control itself.
- `CardAction` and `CardExpander` become rows inside a `SettingsGroup`. `ContentControl` with the `RowContent` style holds anything else.

The search box in the title bar finds every `OptionControl` and `CardAction`.

`UI/Elements/Settings/MainWindow` creates each page once and shares it between the sidebar and the search. `Motion` holds the two animation times, 120 ms and 180 ms. Both are zero when animations are turned off in Windows.

Most launch screens in `UI/Elements/Bootstrapper` copy older launchers on purpose, so VuneStrap doesn't restyle them. `WpfUiWindow.UseOriginalLook` loads WPF-UI's original styles, its font and the Windows accent colour again for those windows. Users' own themes get the same, because they were laid out around that look. Only the default launch screen and its glass version use VuneStrap's styles.

`wpfui` is a copy of Fishstrap's version of WPF-UI. VuneStrap changed two files in it: `AutoSuggestBox.xaml`, so search results aren't wider than the box, and `UiWindow.xaml`, so a maximized window can be dragged back down.

## Servers that VuneStrap contacts

| Server | Used for |
| --- | --- |
| Roblox (`roblox.com`, `rbxcdn.com`, `setup.roblox.com` on Amazon S3) | versions, downloads, game names and pictures |
| GitHub (`0vrc/VuneStrap`, `selvoxel/rbxcustom-fontemojis`) | VuneStrap updates, emoji fonts |
| Fishstrap (`config.fishstrap.app`, `www.fishstrap.app/v1/joingame`) | package lists, alerts, game invite links |
| RoValra (`apis.rovalra.com`) | server location, if **Query server details** or better matchmaking is on |
| ipinfo.io | your region, if better matchmaking is on (it is off by default) |
| Discord, through the Discord app on the PC | game status and invites, if they are turned on |
