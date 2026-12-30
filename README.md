# CamDisplay

CamDisplay shows your hand camera inside **A Dance of Fire and Ice** (ADOFAI), so that a screen recording includes it without an OBS scene. It does not record.

It needs ADOFAI 3.3 or later and is tested on 3.4.0 on macOS. **Linux is untested, and Windows is not confirmed to work:** one player reported a failure whose cause is unknown.

## Install

Choose one of the two versions below, not both. To open the game folder, right-click **A Dance of Fire and Ice** in Steam and choose **Manage** > **Browse local files**.

### UnityModManager or Celestine

1. Close the game.
2. Download `CamDisplayUmm.zip` from the [releases page](https://github.com/PrismMods/CamDisplay/releases).
3. Open the zip, and drag its `CamDisplay` folder into the game folder's `Mods` folder (`UMMMods` under MelonLoader's UMMBridge).
4. Start the game.

### MelonLoader

1. Start the game once, then close it. MelonLoader creates its folders.
2. Download `CamDisplay.zip` from the [releases page](https://github.com/PrismMods/CamDisplay/releases).
3. Open the zip.
4. Drag `Mods/CamDisplay.dll` into the game's `Mods` folder.
5. Drag both files in `UserLibs` into the game's `UserLibs` folder.
6. Drag `UserData/CamDisplay` into the game's `UserData` folder.
7. Start the game.

Do not drag the `Mods`, `UserLibs` or `UserData` folders themselves out of the zip, because macOS would replace your existing folders.

### Updates

When an update card appears in the game, click it, then restart the game. Version 0.2.0 and earlier must be updated once manually or through Celestine Client.

## Settings

Press **Alt+C** (**Option+C** on a Mac), use the button on CamDisplay's UnityModManager page, or open the Prism settings window (**Alt+P**) when another Prism mod is installed.

| Setting | Purpose | Default |
|---|---|---|
| **Enabled** | Turns the camera on or off. | On |
| **Camera** | Chooses the camera. | A real camera before a virtual one |
| **Resolution** | Picture size and frame rate. If dense levels drop frames, choose **640×360 @ 30**. | 1280×720 @ 30 |
| **Flip horizontal**, **Flip vertical** | Mirrors the picture, for a camera over the keyboard that faces you. | Both on |
| **Menus**, **Level select**, **Editor** | Also shows the camera there. It is always shown while you play a level. | Off |
| **Open layout editor** | Moves, resizes, rotates and crops the camera. | |
| **Open this window** | Changes the shortcut. | **Alt+C** |

## macOS: Enabling the Camera

macOS blocks the camera by default. The game is not signed to request it, so macOS checks Steam instead, and Steam does not have access.

With [Celestine Client](https://prismmods.github.io/celestine/docs/) 3.0 or later, press **Set up** next to the CamDisplay message, then follow steps 6 to 8. Without it, follow all eight steps once:

1. In the game, press **Option+C** and open the **macOS** page.
2. Press **Enable camera**.
3. Next to **Copy launch options**, press **Copy**.
4. In Steam, right-click **A Dance of Fire and Ice**, choose **Properties**, and paste into **Launch Options**. The line keeps your current launcher.
5. Quit the game. The patch is applied as it closes.
6. Start the game from Steam, and allow the camera when macOS asks.
7. The first time only: open **System Settings** > **Privacy & Security** > **Input Monitoring**, remove the game, and add it again.
8. Restart the game. Until steps 7 and 8 are done, `Tab` and `F1` to `F12` do not count as hits, and CamDisplay shows a warning.

After a game update, macOS blocks the camera again, and you must repeat this setup.

**Effect of the patch.** The patch adds a camera usage line to the game's `Info.plist` and signs the game again with the camera entitlement. It uses a certificate that CamDisplay creates once on your Mac, so that macOS keeps the permissions when you patch again. The certificate is in `~/Library/Application Support/CamDisplay/signing`, not in your login keychain.

**Removal.** Press **Remove patch** on the **macOS** page and quit the game, or use Steam's **Verify integrity of game files**. CamDisplay keeps its backups in `~/Library/Application Support/CamDisplay/sig-backup`.

**Camera access.** Once the game is patched, any mod that it loads can use the camera. CamDisplay itself keeps the camera open while **Enabled** is on.

## Quartz Addon

The [Quartz](https://github.com/PrismMods/Quartz) addon is not released yet, because it needs a Quartz version with camera support. Use either the mod or the addon, not both.

1. Download `CamDisplayAddon.qaddon`.
2. In the game, open Quartz's menu, then **Addons**, press **Add Addon** and pick the file.
3. On a Mac, press **Set Up on This Mac** under CamDisplay on that page and follow the steps.

Its settings are on Quartz's **CamDisplay** page. To put the camera in your key viewer, choose **Add Camera** in the key viewer's layout editor.

## Notes

- **Unofficial.** CamDisplay is not made by or affiliated with 7th Beat Games.
- **Stability.** Mods and mod loaders can crash the game or make it unstable. After the game updates, uninstall your mod loader, then install it again once your mods support the new version.
- **Major AI use.** AI tools wrote much of this project's code and documentation. People direct, review and test the work.

## Build from Source

| Command | Purpose |
|---|---|
| `./deploy.sh` | Installs a Debug build, which self-tests when a `selftest` file is in its data folder. |
| `./release.sh [version]` | Runs the checks and builds both zips. |
| `tools/test.sh`, `native/launch/test.sh`, `tools/test-mac-camera-patch.sh` | Offline tests. |
| `dotnet build Addon -c Release -p:DeployToGame=true` | Builds and installs the Quartz addon (needs a Quartz checkout beside this one). |

## License

GPL-3.0. See [LICENSE](LICENSE).
