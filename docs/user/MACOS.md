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
