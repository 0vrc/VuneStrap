# Testing VuneStrap

## Run the tests

```
dotnet build VuneStrap.sln
dotnet test VuneStrap.sln --no-build
```

The tests host the real `App` and place its real windows outside the screen. They give the app empty temporary folders for its own files and for Roblox's, and answer its web requests themselves. They don't change your registry, your settings or your Roblox files. `Tests/Ui.cs` does all of this.

To save a picture of every window and page that the tests show, set `VUNE_SHOTS` to a folder first:

```
$env:VUNE_SHOTS = "$env:TEMP\shots"
dotnet test VuneStrap.sln --no-build
```

Two more variables change what you see:

- `VUNE_HEIGHT` sets the height of the settings window for `RenderTests`. Use 1500 to see a whole page in one picture.
- `VUNE_LOCALE` sets the language, for example `fr`. Tests that look for an English text fail in another language, so use it only for pictures.

## What the tests cover

| Test class | Checks |
| --- | --- |
| `RenderTests` | every settings page in light and dark, without binding errors |
| `AppearanceTests`, `DeploymentTests`, `FastFlagTests`, `GlobalSettingsTests` | states of the settings pages that need some input first, such as errors, warnings and selected items, and what each of the **VuneStrap Signature FPS presets** sets |
| `WindowTests`, `WindowStateTests` | every other window: dialogs, About, the install wizard, the theme editor, tray windows and launch screens |
| `HomeTests` | the **Home** page |
| `ShadersPageTests` | the **Shaders** page |
| `ShaderTests` | what the real shader does to small pictures, also on a machine without a graphics card |
| `ShaderOverlayTests` | the effects over a small window of its own, never over Roblox: position, clicks, F8, new settings, and starting again after a problem |
| `ShellTests` | search, keyboard use, popups and saving in the settings window |
| `WindowControlTests` | dragging, resizing, double-clicking and the three title bar buttons, with real mouse input |
| `ImporterTests` | converting settings, copying files, backups, and leaving the source untouched |
| `ImportPageTests` | importing, resetting and exporting a backup in the settings window and the install wizard |
| `EmojiFontTests` | refusing a downloaded emoji font that isn't the expected file |
| `UpdaterTests` | finding, downloading and starting a newer VuneStrap, with everything that GitHub or the network can do wrong |
| `FleasionTests` | when Fleasion is started, how one that was installed without VuneStrap is found, which file **Download** gets and refuses, that a renamed file is recognised, and which Roblox and which log file the watcher follows after Fleasion restarts Roblox |
| `InstallerTests` | which folder and which Roblox links the installer and the uninstaller may touch, and which starts count as a double click |

A binding error or an unhandled exception fails the test that caused it.

`WindowControlTests` moves the real mouse pointer, so it runs only on GitHub Actions or when you set `VUNE_SCREEN` to `1`. Don't touch the mouse while it runs. One test in `ShaderOverlayTests` shows a small window in the corner of the screen for a few seconds. It needs a graphics card, so it runs only with `VUNE_SCREEN`.

## Test installing, uninstalling and updating

`Tests/installer.ps1` installs the built exe next to a made-up Fishstrap and checks the files, shortcuts, registry entries and imported settings. Then it uninstalls VuneStrap in different ways and checks that Fishstrap is unchanged and has its links back.

After that, it installs an older version and updates it twice. The script answers the update check itself, because the new release isn't published at that point.

The first update happens inside the settings window, where the script clicks the buttons through UI Automation. It checks that another running VuneStrap stops the restart, that the restart saves unsaved changes, and that the new version opens the settings window again. While the installed exe is locked, the script expects a message, and the next try has to work. Then the script puts the older version back. This time it has to download the built exe on its way to Roblox, replace itself with it and install Roblox.

The script also checks that Roblox keeps its version with **Roblox upgrades** off and moves to the newest one with it on. At the end it starts Roblox. Roblox closes itself on GitHub's machines, no matter which app starts it, so a small stand-in then acts out a game: it writes the log lines that Roblox writes when someone joins and leaves. The script checks that VuneStrap follows along and closes afterwards.

Then a second stand-in does what Fleasion does: it listens on the port that Fleasion uses, closes the game and opens it again. The script turns **Start Fleasion with Roblox** on and checks that VuneStrap starts the chosen file, that Roblox starts only once the stand-in listens, and that VuneStrap follows the new game, sets its window title, and closes an app with **Auto close when Roblox closes** only at the end. It does this once with a file named like the download, with a restart before the game has a window, and once with a renamed file, with a restart after five seconds. It also checks that a running Fleasion isn't started again, that **Cancel** works while VuneStrap waits, and that Roblox starts anyway when Fleasion doesn't get ready. The real Fleasion and what it does to Roblox aren't tested.

> [!WARNING]
> This script changes the Roblox links in the registry. It refuses to run anywhere but on GitHub's own machines. Don't work around that on a PC that you use.

## What GitHub Actions does

`.github/workflows/ci.yml` has two jobs that run at the same time. One runs all tests and keeps their screenshots as a download. The other publishes the exe, runs `Tests/installer.ps1` with it, and keeps the exe as a download.

When a tag such as `v1.0.0` is pushed, a third job checks that the tag matches the version in `Bloxstrap.csproj` and creates a draft release with the exe. The release needs exactly one file, because `Updater.Download` takes the first one.

## Check by hand before a release

These things need a Roblox account, Discord or a real PC, so no test covers them:

1. Install the exe from the draft release over the previous version. Check that your settings are still there.
2. Start a game from the Roblox website. Check that VuneStrap opens, downloads Roblox and joins the game.
3. Choose one of the **VuneStrap Signature FPS presets** in the Fast Flag Editor, change a mod, start Roblox again, and check that both work.
4. With Discord open, check that your status shows the game.
5. Open the tray menu in a game and look at **Server information**.
6. Start Roblox Studio, if you use it.
7. Click **Download** under **Integrations > Fleasion**, save, start Roblox and check that a replacement shows up in the game.
8. Open a Fleasion that you downloaded without VuneStrap. Check that **Integrations** shows or offers it.
9. Turn on the shaders, save and start a game. Check that the effects show, that F8 turns them off and on, and that they go away when you switch to another window.
10. After you publish the release, check both ways to update from the previous version. The first is **Update now** and **Restart now** under **Deployment**, which 1.2.0 and later have. The second is to start Roblox while **Automatically update VuneStrap** is on.
