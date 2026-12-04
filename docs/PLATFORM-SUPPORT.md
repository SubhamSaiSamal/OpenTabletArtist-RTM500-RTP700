### Platform Feature Comparison (Windows vs. Linux vs. macOS)

| Capability | Windows (`win-x64`) | Linux (`x64` / `arm64`, `glibc` & `musl`) | macOS (`osx-arm64` & `osx-x64`) |
|---|---|---|---|
| **Release packages** | `.zip` (framework-dependent; requires `.NET 10` runtime) | `.deb`, `.rpm`, `.tar.gz` (`glibc` & `musl`; self-contained) | `.app` inside `.tar.gz` (self-contained) |
| **VMulti driver required?** | **Yes** (for Windows Ink pressure) | **No** (not applicable) | **No** (not applicable) |
| **Pen output, pressure & tilt** | **Works** (`WinInkAbsoluteMode` / `WinInkRelativeMode` via VMulti + native `AbsoluteMode` / `RelativeMode`) | **Works** (`LinuxArtistMode` via `uinput` + native `RelativeMode` + virtual mouse fallback) | **Works** (`AbsoluteMode` / `RelativeMode` via OTD `MacOSVirtualMouse` CoreGraphics tablet events) |
| **Tablet detection, mapping & calibration** | **Works** | **Works** | **Works** *(V1 verified on Wacom Movink 13; RTM-500 / RTP-700 USB untested on live Mac here)* |
| **Pen Dynamics (`OpenTabletArtist.Dynamics`)** | **Works** (`BundledPlugins/`) | **Works** (`BundledPlugins/`) | **Works** (`Contents/Resources/...zip`) |
| **Touch strip (1–8), express keys & presets** | **Works** | **Works** | **Works** *(tablet bindings/presets; virtual pointer/click requires Accessibility grant)* |
| **Scribble tester (`Absolute` & `Relative`)** | **Works** | **Works** | **Works** |
| **Tray / menu-bar icon (`AppTray`)** | **Works** | **Works** *(GNOME needs AppIndicator extension)* | **Works** *(menu-bar item)* |
| **Auto-run at login (`Settings → System`)** | **Works** (`HKCU\...\Run`, `--background`) | **Works** (`~/.config/autostart/OpenTabletArtist.desktop`, `--background`) | **Not supported** (`Settings → System` hidden; no LaunchAgent) |
| **App menu / Start Menu entry** | **Works** (Start Menu `.lnk`) | **Works** (`~/.local/share/applications/` & system `.desktop`) | Drag `.app` to `/Applications` (`System` tab hidden) |
| **Single-instance focus guard** | **Works** (named `Mutex` + `EventWaitHandle`) | **Works** (lock file + Unix socket) | **No-op** (each launch starts a new instance) |
| **Global hotkeys (`Settings → Hotkeys`)** | **Works** (Win32 `RegisterHotKey`) | **No-op** (chords do not register off-Windows) | **No-op** (chords do not register off-Windows) |
| **System clipboard (`Copy` buttons)** | **Works** (Win32 `CF_DIB` / `CF_UNICODETEXT`) | **Works** (`wl-copy` / `xclip` / `xsel`) | **No-op** (`ClipboardText` / `ClipboardImage` return `false`) |
| **Health checks & OS permissions** | VMulti, Windows Ink, driver conflicts, elevation | `udev` rules, `/dev/hidraw*`, `uinput`, tray host, driver conflicts | **Input Monitoring** prompt; user grants **Input Monitoring** & **Accessibility** |
| **Signing / first-launch UX** | Unsigned `.zip` | Unsigned `.deb` / `.rpm` / `.tar.gz` | Ad-hoc signed (`codesign`); first launch needs `xattr -cr` or Right-click → **Open** |
