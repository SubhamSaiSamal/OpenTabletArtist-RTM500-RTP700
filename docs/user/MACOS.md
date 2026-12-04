# macOS Setup Guide (Apple Silicon `arm64` & Intel `x64`)

OpenTabletArtist provides self-contained macOS `.app` tarballs with no separate `.NET 10` install required:

- **Apple Silicon (M1/M2/M3/M4+):** `OpenTabletArtist-<tag>-osx-arm64.tar.gz`
- **Intel Mac (`x86_64`):** `OpenTabletArtist-<tag>-osx-x64.tar.gz`

Each bundle contains `OpenTabletArtist.app` with the self-contained GUI, bundled `OpenTabletDriver.Daemon`, and `OpenTabletArtist.Dynamics`.

## Installation & First Launch

1. Extract the `.tar.gz` archive (`tar -xzf OpenTabletArtist-v0.86.0-osx-arm64.tar.gz` or double-click in Finder).
2. Drag `OpenTabletArtist.app` to `/Applications`.
3. Because release builds are ad-hoc signed without an Apple Developer ID / notarization certificate, macOS Gatekeeper flags downloaded `.app` bundles on first launch:
   - **Option A (Terminal):** clear the quarantine flag once:
     ```sh
     xattr -cr /Applications/OpenTabletArtist.app
     open /Applications/OpenTabletArtist.app
     ```
   - **Option B (Finder):** Right-click (or Control-click) `OpenTabletArtist.app` → **Open** (on newer macOS Sequoia/Tahoe, click **Open Anyway** in **System Settings → Privacy & Security**).

## Required Permissions

To read tablet HID reports and inject pen/cursor events on macOS, grant permissions in **System Settings → Privacy & Security**:
- **Input Monitoring**: allow `OpenTabletArtist` (and `OpenTabletDriver.Daemon` if prompted).
- **Accessibility**: allow `OpenTabletArtist` so virtual pointer/mouse injection works.

## Auto-run at Login

1. Open **OpenTabletArtist**.
2. Go to **Settings → System → Auto-run**.
3. Enable **Start OpenTabletArtist at login**.

This writes a LaunchAgent at `~/Library/LaunchAgents/com.thesevenpens.opentabletartist.autostart.plist` that starts OpenTabletArtist with `--background` at sign-in (menu-bar item only, no window). Switching it off deletes the file. Nothing is kept alive: quitting the app quits it.

- macOS lists it under **System Settings → General → Login Items → Allow in the Background**. If you switch it off there, it will not start even though the app's toggle is on.
- If you move `OpenTabletArtist.app` afterwards, the Auto-run row says it points at an old path. Toggle it off and on to repair.

## Relaunching the App

Launching OpenTabletArtist a second time (from Terminal, `open -n`, or a login item racing a click on the Dock) brings the running window to the front instead of starting a second copy.

## Global Hotkeys

Shortcuts set under **Settings → Hotkeys** (preset switching, **Move to next display**, **Cycle touch strip mode**) work system-wide and need no extra permission. Modifiers are shown as they are printed on a Mac keyboard (`Option`, `Cmd`).

A shortcut that another application or macOS itself already owns (for example a Spotlight or Mission Control key) may be reported as taken, or may not reach OpenTabletArtist. Pick another combination.

## Per-app Preset Switching

On the **Presets** page, choose **Auto-switch apps…** on a preset's menu and name the applications (for example `krita, Photoshop`), then tick **Switch presets with the focused app**. Names match the application's name as shown in the menu bar or its bundle identifier, so `photoshop` matches `Adobe Photoshop 2025`. No Accessibility or Screen Recording permission is needed.
