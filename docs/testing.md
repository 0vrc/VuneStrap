# Testing VuneStrap

## Run the tests

```
dotnet build VuneStrap.sln
dotnet test VuneStrap.sln --no-build
```

The tests host the real `App` with its real windows on a hidden position and give it an empty temporary folder. They don't use your registry entries, your settings or your Roblox files.

To save a picture of every window and page that the tests show, set `VUNE_SHOTS` to a folder first:

```
$env:VUNE_SHOTS = "$env:TEMP\shots"
dotnet test VuneStrap.sln --no-build
```

`VUNE_HEIGHT` sets the height of the settings window for `RenderTests`. Use 1500 to see a whole page in one picture.

## What the tests cover

| Test class | Checks |
| --- | --- |
| `RenderTests` | every settings page in light and dark, without binding errors |
| `WindowTests` | every other window: dialogs, About, the install wizard, the theme editor, tray windows and launch screens |
| `ShellTests` | search, popups and notices in the settings window |
| `WindowControlTests` | dragging, resizing, double-clicking and the three title bar buttons, with real mouse input |
| `ImporterTests` | converting settings, copying files, backups, and leaving the source untouched |
| `InstallerTests` | which folder and which Roblox links the installer and the uninstaller may touch |

A binding error or an unhandled exception fails the test that caused it.

`WindowControlTests` moves the real mouse pointer, so it runs only on GitHub Actions or when you set `VUNE_SCREEN` to `1`. Don't touch the mouse while it runs.

## Test installing and uninstalling

`Tests/installer.ps1` installs the built exe next to a made-up Fishstrap, checks the files, shortcuts and registry entries, uninstalls it in different ways, and checks that Fishstrap still has its links.

> [!WARNING]
> This script changes the Roblox links in the registry. It refuses to run outside GitHub Actions. Don't work around that on a PC that you use.

## What GitHub Actions does

`.github/workflows/ci.yml` builds the Release version, runs all tests, publishes the exe, and runs `Tests/installer.ps1` with that exe. Each run keeps the exe and the screenshots as downloads.

When a tag such as `v1.0.0` is pushed, a second job checks that the tag matches the version in `Bloxstrap.csproj` and creates a draft release with the exe. The release needs exactly one file, because the updater in `Bootstrapper.CheckForUpdates` downloads the first one.

## Check by hand before a release

These things need a Roblox account, Discord or a real PC, so no test covers them:

1. Install the exe from the draft release over the previous version. Check that your settings are still there.
2. Start a game from the Roblox website. Check that VuneStrap opens, downloads Roblox and joins the game.
3. Change a fast flag and a mod, start Roblox again, and check that both work.
4. With Discord open, check that your status shows the game.
5. Open the tray menu in a game and look at **Server information**.
6. Start Roblox Studio, if you use it.
7. After you publish the release, start the previous version and check that it updates itself.
