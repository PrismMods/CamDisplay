---
name: run-camdisplay
description: Build, deploy, test and release CamDisplay, the ADOFAI hand-cam mod (MelonLoader or UMM) — ./deploy.sh [ML|UMM], offline tools/test.sh, the in-game DEBUG self-test, CamDisplayLog.txt, ./release.sh packaging, and the macOS camera patch (CamDisplayLaunch, re-signing, Input Monitoring). Use before any CamDisplay build, install, test, release or camera-permission work.
---

# CamDisplay: build, test, release

From the repo root, through the quiet wrapper:
`QB=/Users/preluminance/Coding/PrismMods/.claude/skills/quiet-build/quiet.sh`,
`R=/Users/preluminance/Coding/PrismMods/.claude/skills/adofai-rig/rig.sh`.

```bash
$QB tools/test.sh                    # offline: Core sources compiled straight into the test, no Unity; fails on Util/Prism*.cs drift from PrismLib bootstrap/ (PRISMLIB_ROOT, default ../PrismLib)
$QB tools/test-mac-camera-patch.sh   # offline: the camera patch on a throwaway ad-hoc-signed bundle
$QB ./deploy.sh                      # Debug build + install; ML when MelonLoader is present, else UMM
$QB ./deploy.sh UMM                  # force a loader; the other loader's copy is removed
```

`deploy.sh` (ML) installs `Mods/CamDisplay.dll`, `UserLibs/PrismLib.UI.dll` + `Facet.0.2.dll`, and
`UserData/CamDisplay/PrismLib.bundle` (never `PrismLib.dll`: it would load twice). Afterwards
`$R copies` should show no MISMATCH. On failure its own build log is `build/deploy-build.log`.
The UMM build goes to `UMMMods/CamDisplay` when `UMMMods/` holds mods (MelonLoader's UMM support), else to
`Mods/CamDisplay` (native UMM, Celestine), with the two camera setup files Celestine Client looks for.

## In-game self-test (DEBUG build only)

`touch` a file named `selftest` in the data dir (`UserData/CamDisplay/` under MelonLoader), launch the
game (see the `mac-ingame-test-rig` memory). PASS/FAIL lines go to `CamDisplayLog.txt`, the run ends
`SELFTEST DONE pass=N fail=M`, settings are restored and the game quits.

```bash
$R wait camdisplay 'SELFTEST DONE' 400
$R log camdisplay '^.{0,40}(FAIL|SELFTEST DONE)'
```

Only one in-game suite per launch (Facet's `ingame.sh` refuses while `selftest` is armed).

## Settings window

`UI/CamSuite.cs` puts the settings in PrismLib.UI's `SuiteShell` (Quartz's frame; branch `suite-menu`,
2026-11-17): document `CamDisplay`, pages camera / display / mac, the Enabled row as the Camera page's header
switch, Edit layout on Display (the window steps aside and comes back when the editor closes). A PrismLib.UI
without `SuiteShell` keeps the plain `SettingsPanel` (document `CamDisplayPanel`). In-game text checks must skip
text under a hidden parent: Facet's rail knob '›' sits in a `display: none` box and measures as squeezed.

## Quartz addon

`Addon/` builds `CamDisplayAddon.qaddon`: the same camera sources, with Quartz's settings page, overlay and key viewer.
`dotnet build Addon -c Release -p:QuartzSdk=<Quartz checkout>/sdk -p:GamePath=<game>`; `-p:DeployToGame=true` installs it.
Its two "Set Up on This Mac" / "Undo Mac Setup" buttons queue a real re-sign of the game: never press them in a test. To test
without the user's webcam, build a copy whose `CamFeed.cs` draws a moving test picture.

## Release

`./release.sh` checks and packages the current version; `./release.sh <ver>` also stamps
AssemblyInfo, MelonInfo and Info.json. It ships the latest PUBLISHED PrismLib
(`lib/update-prismlib.sh`): release PrismLib first. `CAMDISPLAY_LOCAL_PRISMLIB=1` packages against
the local PrismLib build for a check. The user decides versions. Commits: `agents/commits.md`.
The bridge check runs `../PrismLib/tools/check-bridge.sh`; pull that checkout first if it lags origin
(it did on 2026-11-17 and still probed Facet 0.1), or point `PRISMLIB=` at another one. Publish:
push main + tag `v<ver>`, then `gh release create v<ver> --verify-tag [--prerelease] CamDisplay.zip CamDisplayUmm.zip`. The Quartz addon is built only
with `CAMDISPLAY_ADDON=1`: ship it once a published Quartz has addon overlays (alpha-14 does not).

## macOS camera

The user-facing flow is in `README.md` › "macOS: enabling the camera". Script:
`tools/mac-camera-patch.sh` (Info.plist usage line + re-sign with a persistent self-signed cert in
`~/Library/Application Support/CamDisplay/signing`; backups in `…/sig-backup`; its log is
`UserData/CamDisplay/mac-camera-patch.log`). Never re-sign a running game. Background and the
Input Monitoring trap: memories `macos-webcam-tcc` and `macos-resign-breaks-async-input`.

## "The camera does not work" (Windows has never been tested here)

Ask for `CamDisplayLog.txt` (UMM and Celestine: `Mods/CamDisplay/`; MelonLoader: `UserData/CamDisplay/`). No
file means the mod never loaded: wrong zip or folder. Otherwise read it in this order: `loaded via … on <OS>`,
`cameras: …`, `Unity: …` (its webcam errors; `Play()` only logs them, it does not throw), `camera '…' started`,
`frames from '…': WxH`, `status: …`, `context …: cam shown|hidden`. 0.2.0 and older lack `cameras`, `Unity` and
`frames`; for those the errors are only in Unity's `Player.log`. Unity has no camera permission step on
Windows (`HasUserAuthorization` is always true there), and with no camera chosen 0.2.0 opens the first one
listed, which can be OBS Virtual Camera (it is on the dev Mac): nothing to see unless OBS runs it. Later builds
skip cameras named "virtual" unless chosen or alone (`CamContext.PickDevice`).
