<div align="center">

<img src="Images/VuneStrap.png" alt="" width="96">

# VuneStrap

A Roblox bootstrapper for Windows 10 and 11.

</div>

VuneStrap installs Roblox, keeps it up to date and starts it. One settings window covers fast flags, mods, launch screens, Roblox's own settings, Discord status and server details.

> [!NOTE]
> This project is an independent copy and modification of the open-source FISHSTRAP GitHub repository. It was created without using GitHub's official Fork feature. Original project authors and applicable license information are acknowledged in accordance with the original project's license.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="Images/settings-dark.png">
  <img src="Images/settings-light.png" alt="The VuneStrap settings window with the Bootstrapper page open">
</picture>

## What is different from Fishstrap

VuneStrap starts from Fishstrap 3.3.1 and keeps its features. These parts changed:

- **The settings window.** Every page is now a set of grouped lists next to a sidebar, in light and dark. Press Ctrl+F to find a setting and Ctrl+S to save.
- **Moving in.** VuneStrap reads your Fishstrap or Bloxstrap settings, mods, fonts, fast flags and custom themes, and tells you what it couldn't take over. It never writes to the other app's folder.
- **Living side by side.** VuneStrap has its own folder, registry entries and updates. You can keep Fishstrap installed.
- **Uninstalling.** VuneStrap leaves Roblox's shared data folder alone. It gives the Roblox links to the official Roblox app, Fishstrap or Bloxstrap, whichever of them it finds first.

[CHANGELOG.md](CHANGELOG.md) has the full list.

## Install

1. Download `VuneStrap.exe` from [this repository's releases](https://github.com/0vrc/VuneStrap/releases).
2. Open it. The file isn't signed, so Windows may show a SmartScreen warning. To continue, click **More info**, then **Run anyway**.
3. If Windows says that .NET is missing, install the [.NET 6 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/6.0) and open the file again. VuneStrap needs this version, as Fishstrap does, although Microsoft stopped updating it in November 2024.
4. Follow the wizard. If it finds Fishstrap or Bloxstrap, it offers to import your settings.

VuneStrap downloads its own copy of Roblox the first time you play, so keep about 1 GB free.

## Update VuneStrap

1. Open VuneStrap's settings and select **Deployment**.
2. If a newer version is out, click **Update now**.
3. Click **Restart now**. VuneStrap saves your changes and opens again in the new version.

If **Automatically update VuneStrap** is on, VuneStrap also looks for a newer version each time you start Roblox, and installs it first.

## Import your settings later

1. Open VuneStrap's settings and select **Import and backup**.
2. Choose the app to import from, then click **Import**.
3. Read the results. VuneStrap lists every setting that it skipped or changed, with the reason.

Before it changes anything, VuneStrap saves your current settings, mods and themes as a zip file in `Backups`, inside VuneStrap's folder. That is `%LocalAppData%\VuneStrap`, unless you chose another folder when you installed it. To go back:

1. Close VuneStrap.
2. In VuneStrap's folder, delete `Settings.json`, `Modifications` and `CustomThemes`.
3. Extract the zip into VuneStrap's folder.

## Which app starts Roblox

Windows sends Roblox links to one app at a time. VuneStrap takes the links over when you install it, and again each time it starts Roblox. Fishstrap does the same, so the app that started Roblox last owns the links.

## Build it yourself

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download). To run the app or its tests, you also need the .NET 6 Desktop Runtime.

```
dotnet build VuneStrap.sln
dotnet test VuneStrap.sln
```

[docs/architecture.md](docs/architecture.md) explains how the app is put together, and [docs/testing.md](docs/testing.md) explains the tests. [CONTRIBUTING.md](CONTRIBUTING.md) has the rules for changes.

## Credits and licences

VuneStrap exists because of other people's work:

- [Fishstrap](https://github.com/fishstrap/fishstrap) by returnrqt and contributors, MIT licence, in [LICENSE](LICENSE). VuneStrap also uses Fishstrap's servers for package lists, alerts and game invites, and Fishstrap's Discord app for your Discord status.
- [Bloxstrap](https://github.com/selvoxel/corestrap), now called Corestrap, by pizzaboxer and contributors, MIT licence, in [LICENSE.Bloxstrap](LICENSE.Bloxstrap). VuneStrap's help links lead to the wikis of Bloxstrap and Fishstrap.
- [WPF-UI](https://github.com/lepoco/wpfui) by Leszek Pomianowski and contributors, in the version that Fishstrap maintains, MIT licence, in [wpfui/LICENSE](wpfui/LICENSE).
- [RoValra](https://www.rovalra.com) by Valra, whose service tells VuneStrap where a game server is.

[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) has the licence texts of the libraries, fonts and icons in the exe. The app shows all of them under **About**, then **Licenses**. VuneStrap's own changes are available under the same MIT licence as Fishstrap.

VuneStrap isn't made or endorsed by Roblox, Fishstrap or Bloxstrap. Please report VuneStrap's problems [in this repository](https://github.com/0vrc/VuneStrap/issues), not to those projects.
