# Changelog

## 1.5.1

What VuneStrap changes compared to Fishstrap is listed under [1.1.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#110) and [1.0.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#100) in the changelog.

### Changed

- The launch menu, the window that opens when you start VuneStrap, is small and simple now. The picture is gone, and **Launch Roblox** is the one big button.

### Fixed

- The Czech text for **About** still named Bloxstrap.

## 1.5.0

What VuneStrap changes compared to Fishstrap is listed under [1.1.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#110) and [1.0.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#100) in the changelog.

### New

- **Shaders**, a new page with sharpness, vibrance, contrast, warmth, bloom and vignette for the game. It has four presets, **Crisp**, **Vivid**, **Cinematic** and **Cozy**, and a slider for each effect. Shaders are off until you turn them on, and F8 turns them off and on in the game. They need Windows 10 version 1903 or newer. They use graphics performance and show each picture a little later, and you can't see them in exclusive fullscreen. This is their first version, so please [report](https://github.com/0vrc/VuneStrap/issues) anything that looks wrong. Roblox hasn't confirmed that it allows an overlay like this, so using them is at your own risk. The README has [more about the shaders](https://github.com/0vrc/VuneStrap#shaders).
- **VuneStrap Signature FPS presets** in the **Fast Flag Editor**, for a higher frame rate. **Quality** keeps all detail and uses Vulkan and 2x anti-aliasing, like a new install. **Balanced** also shows grass and shapes that are far away in less detail. **Performance** also turns anti-aliasing off. The presets only use flags that Roblox still accepts, and your other flags stay as they are. How much they help depends on your PC and the game.

### Changed

- A new look for the settings window: the page is a lighter sheet, the search box is in the title bar, and **Save and Launch** is the main button. The launch menu, the About window and the installer match it.
- VuneStrap's repository is now a GitHub fork of [Corestrap](https://github.com/selvoxel/corestrap), formerly Bloxstrap. The releases up to 1.4.1 are in [the old repository](https://github.com/0vrc/vunestrap-backup/releases).

### Fixed

- VuneStrap didn't notice a Fleasion that you installed without it. **Integrations** now shows it, or offers it if you have already chosen another file. If the chosen file is gone, VuneStrap starts the installed one instead of starting Roblox without Fleasion.

## 1.4.1

What VuneStrap changes compared to Fishstrap is listed under [1.1.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#110) and [1.0.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#100) in the changelog.

### Fixed

- After a click on **Download** for Fleasion, Roblox stopped with "Failed to download or apply critical settings". The newest official release, 2.4.1, doesn't work with the current Roblox. Until there is a newer one, VuneStrap downloads [an unofficial build](https://github.com/0vrc/Fleasion-unofficial) of Fleasion's newer source code, which is unchanged. The Fleasion team doesn't make or support that build.

## 1.4.0

What VuneStrap changes compared to Fishstrap is listed under [1.1.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#110) and [1.0.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#100) in the changelog.

### New

- **Account (@name Game)** as a choice for **Discord status display** under **Integrations**. Your Discord status then shows your Roblox username, the game and its creator, for example "@username Natural Disaster Survival by Stickmasterluke". Everyone who can see your Discord status sees that username.

### Fixed

- The **Download** button for Fleasion said that Fleasion is open when an antivirus program was blocking the file. It now tells you to check your antivirus program.

## 1.3.0

What VuneStrap changes compared to Fishstrap is listed under [1.1.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#110) and [1.0.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#100) in the changelog.

### New

- **Start Fleasion with Roblox** under **Integrations**. [Fleasion](https://github.com/fleasion/Fleasion) is a separate program that replaces textures and sounds in Roblox, and it has to be open first. VuneStrap doesn't include it: click **Download** to get the newest version from Fleasion's GitHub page, or choose a file yourself. VuneStrap then starts it, waits until it is ready, 20 seconds at most, and starts Roblox. The switch is off until you turn it on or download Fleasion. Roblox doesn't allow modified clients, so using Fleasion is at your own risk.
- A new install starts Roblox with Vulkan and 2x anti-aliasing, which can raise the frame rate without lowering the quality of textures or models. Flags that you already have stay as they are. If Roblox or Roblox Studio crashes or flickers, choose **Direct3D 11** under **FastFlags**.

### Fixed

- With Fleasion running, Discord status, server details, the tray menu and window changes stopped working, because Fleasion restarts Roblox. VuneStrap now follows the restarted Roblox. **Auto close when Roblox closes** waits for it too.

## 1.2.0

What VuneStrap changes compared to Fishstrap is listed under [1.1.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#110) and [1.0.0](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#100) in the changelog.

### New

- **Update VuneStrap** under **Deployment**. It shows whether a newer version is out and installs it with two clicks. VuneStrap saves your changes, restarts and opens its settings again. Until now, VuneStrap only updated itself when you started Roblox.

### Fixed

- VuneStrap checks a downloaded update against the checksum that GitHub lists, and doesn't install a damaged file.
- An update no longer fails because the download takes longer than 30 seconds. If VuneStrap updates itself before it starts Roblox, you can cancel.
- If a downloaded update can't replace the installed VuneStrap, you see a message. Before, the old version stayed and nothing told you.
- When you join a friend's game from Discord and VuneStrap updates itself first, the game still opens.

## 1.1.0

What VuneStrap changes compared to Fishstrap is listed under [1.0.0 in the changelog](https://github.com/0vrc/VuneStrap/blob/main/CHANGELOG.md#100).

### New

- **Roblox upgrades** under **Deployment**. Switch it off to stay on the Roblox version that you have. A reinstall gives you the same version again, as long as Roblox still offers it. Roblox can stop old versions from joining games, so switch it on again if that happens. Older versions of Fishstrap had this switch too, and the import carries your choice over.
- **Latest (since 2021)** in the **Mouse cursor** list under **Mods**. It gives you Roblox's newest cursor, whichever Roblox version you have. **Default** still leaves the cursor to Roblox.

### Fixed

- After an update that downloads in less than a second, VuneStrap could quit without starting Roblox. Fishstrap has the same bug.

## 1.0.0

The first version of VuneStrap. It is based on Fishstrap 3.3.1, and this list shows what is different.

### New

- A new settings window with grouped lists, a sidebar and a search box, in light and dark. Ctrl+F opens the search and Ctrl+S saves.
- Import of settings, mods, fonts, fast flags and custom themes from Fishstrap or Bloxstrap, in the install wizard and under **Import and backup**. VuneStrap makes a backup first and lists everything that it changed or skipped. It never writes to the other app's folder.
- A backup of the other app's settings as a zip file, and a reset to VuneStrap's default settings.
- The licence texts of everything in the exe, under **About**, then **Licenses**.

### Changed

- VuneStrap has its own name, icon, folder, registry entries and updates, so you can keep Fishstrap installed.
- Uninstalling leaves Roblox's shared data folder alone. The Roblox links go to the official Roblox app, Fishstrap or Bloxstrap, whichever is found first.
- The default launch screen is less see-through, so you can read it over a light and over a dark window. It is solid if you switched off transparency effects in Windows.
- Links are underlined, so colour isn't the only thing that sets them apart from text.
- An invalid Roblox domain is explained next to the field instead of in a message box.
- If the folder that you choose for the install holds other files, VuneStrap suggests a new one inside it, even if the folder is called VuneStrap.
- The uninstaller says what it deletes if you don't keep your settings.
- An install with `-quiet` imports your old settings too.
- A quiet uninstall stops if Roblox is still running, instead of closing it.
- Help links for Bloxstrap lead to its new address.

### Fixed

- A downloaded app update has its version in the file name, so an older download is never installed again.
- A downloaded emoji font is checked before it is installed.
- Decimal numbers in **Global Settings** are saved correctly on a PC that uses a decimal comma.

### Removed

- The supporters page, and upgrade steps for old Bloxstrap versions.

Launching several Roblox windows at once isn't included, because Fishstrap removed it in 3.1.0. The import lists that setting as skipped.
