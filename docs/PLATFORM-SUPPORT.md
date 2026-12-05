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
| **Auto-run at login (`Settings → System`)** | **Works** (`HKCU\...\Run`, `--background`) | **Works** (`~/.config/autostart/OpenTabletArtist.desktop`, `--background`) | **Works** (LaunchAgent `~/Library/LaunchAgents/com.thesevenpens.opentabletartist.autostart.plist`, `--background`) |
| **App menu / Start Menu entry** | **Works** (Start Menu `.lnk`) | **Works** (`~/.local/share/applications/` & system `.desktop`) | Drag `.app` to `/Applications` (no shortcut option needed) |
| **Single-instance focus guard** | **Works** (named `Mutex` + `EventWaitHandle`) | **Works** (lock file + Unix socket) | **Works** (lock file + Unix socket in the per-user temp dir; covers `open -n` and direct launches of the binary) |
| **Global hotkeys (`Settings → Hotkeys`)** | **Works** (Win32 `RegisterHotKey`) | **X11:** `XGrabKey` on the root window *(new; not yet verified on a live X11 desktop)*. **Wayland:** fires only while an XWayland app has focus (the page says so) | **Works** (Carbon `RegisterEventHotKey`; no Accessibility grant needed) *(registration verified; new)* |
| **System clipboard (`Copy` buttons)** | **Works** (Win32 `CF_DIB` / `CF_UNICODETEXT`) | **Works** (`wl-copy` / `xclip` / `xsel`) | **Works** (`pbcopy` for text, `NSPasteboard` PNG for images) |
| **Per-app preset auto-switch (`Presets`)** | **Works** (`GetForegroundWindow`) | **X11:** `_NET_ACTIVE_WINDOW` *(new; not yet verified on a live X11 desktop)*. **Wayland:** sees XWayland apps only | **Works** (`NSWorkspace.frontmostApplication`; no extra permission) |
| **Health checks & OS permissions** | VMulti, Windows Ink, driver conflicts, elevation | `udev` rules, `/dev/hidraw*`, `uinput`, tray host, driver conflicts | **Input Monitoring** prompt; user grants **Input Monitoring** & **Accessibility** |
| **Signing / first-launch UX** | Unsigned `.zip` | Unsigned `.deb` / `.rpm` / `.tar.gz` | Ad-hoc signed (`codesign`); first launch needs `xattr -cr` or Right-click → **Open** |
