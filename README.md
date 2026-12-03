<p align="center">
  <img src="docs/assets/banner.jpg" alt="OpenTabletArtist RTM-500 & RTP-700 Banner" width="760" />
</p>

# OpenTabletArtist (Huion RTM-500 & RTP-700)

An alternative desktop experience for [OpenTabletDriver](https://opentabletdriver.net/) (built on .NET 10 + Avalonia), shipping a patched [OpenTabletDriver-RTM500-RTP700](https://github.com/somewhat69/OpenTabletDriver-RTM500-RTP700) daemon, custom Pen Dynamics, per-app presets, and a live pen tester for **Windows** and **Linux (Gentoo / X11 / Wayland)**.

## Downloads

Download the latest release from [GitHub Releases](https://github.com/somewhat69/OpenTabletArtist-RTM500-RTP700/releases):

- **Windows (`win-x64` `.zip`):** single-file app + bundled OpenTabletDriver Daemon & WPF UX, offline `VoiDPlugins.WindowsInk`, SHA-256 verified `VMulti` installer, and `OpenTabletArtist.Dynamics`. Requires the `.NET 10` runtime.
- **Linux / Gentoo (`linux-x64` & `linux-arm64` `.tar.gz`):** self-contained single-file app (`x86_64` and `aarch64`) + patched `OpenTabletDriver.Daemon`, `OpenTabletArtist.Dynamics`, generated `99-opentabletdriver.rules`, OpenRC/systemd udev installer (`udev/install-udev.sh`), and `README-GENTOO.md`. **No `.NET 10` runtime install required.**

## Features

### Tablet Configuration (`Tablet`)
- **About & Active Area Diagram:** View detected tablet specifications, active area bounds, and raw profile JSON.
- **Mapping & Display Switching:** Interactive monitor selector, aspect-locked display mapping, clipping/limiting controls, and quick monitor switching from the system tray.
- **Calibration:** Visual corner-based active area calibration workflow.
- **Express Keys (`Buttons`):**
  - Live express-key highlight on press so you can identify physical buttons immediately.
  - Enable/disable toggle (stashes existing mappings without deleting them) and **Clear All**.
  - Per-app quick preset packs (**Krita**, **Photoshop**, **Clip Studio**, **Blender**, **GIMP**, **Aseprite**, **Figma**, **General**) supporting **4–6 express keys (`B1–B6`)**, with tooltips automatically scoped to the connected tablet's actual button count (`B1–B4` on 4-key tablets, `B1–B6` on 6-key tablets).
- **Touch Strip / Wheel (`Touch Strip`):**
  - Visual **1–8** step live touch-strip gauge (`Huion RTM-500`, `Huion RTP-700`, and relative wheel tablets) showing active contact position in real time.
  - Individual clockwise/counter-clockwise, step threshold (`1°–180°`), wheel button bindings, and **1× / 2× / 3× / 0.5×** speed chips.
  - Per-app wheel pairs and single actions (`Zoom`, `Brush Size`, `Rotate Canvas`, `Opacity`, `Layers`, `Frames`, `History`, `Scroll`, etc.), plus mouse-click fallback (`Left`, `Right`, `Middle`, `Backward`, `Forward`) under `LinuxArtistMode` and `WinInkAbsoluteMode`.

### Pen Controls (`Pen`)
- **Basics:**
  - **Tip** (`Default action` / `Disabled`).
  - **Movement:** switch between **Normal (Absolute)** (`WinInkAbsoluteMode` on Windows, `LinuxArtistMode` pressure + tilt virtual tablet on Linux) and **Mouse-like (Relative)** with sensitivity presets and linked/unlinked X/Y sensitivity sliders, plus **Position smoothing** and Windows Ink **Pressing** options.
- **Pressure:** Interactive Bézier pressure curve editor and pressure smoothing powered by the bundled `OpenTabletArtist.Dynamics` filter plugin.
- **Tilt:** Enable/disable tilt output and view live tilt visualization.
- **Buttons:** Configure pen barrel buttons with **1-click per-app quick presets** (such as Krita `Erase + Color Selector`), auto-scoped to the pen's actual button count (`B1–B2` or `B1–B3`).

### Scribble Live Tester (`Scribble`)
- Real-time canvas fed by the daemon's report stream in **both Normal (Absolute) and Mouse-like (Relative) modes** (in Relative mode, pairs your live OS pointer position on the canvas with processed driver pressure and tilt).
- Brush modes: **Pressure to size**, **Azimuth to rotation**, **Altitude to size**, **Twist to rotation**, and **Pointer only** crosshair.
- **Mark positions** overlay (red report dots), processed pressure chips, **Clear** (`Delete`/`Backspace`), **Copy** canvas snapshot to clipboard, and live readouts (`Canvas`, `Raw`, `Pressure`, `Tilt`, `AZ/AL`, `Hover`, `Rate`).

### Health, Console & Diagnostics (`Health` / `Settings` / `Advanced`)
- Automated health checks for daemon ownership, Windows Ink / VMulti state (Windows), driver package/service status, and unmapped multi-monitor setups.
- Built-in daemon console output, tablet configuration explorer (`Supported Tablets`), raw config inspector, and plugin manager.

## Gentoo / Linux Setup

See [Gentoo Linux Setup Guide](docs/user/GENTOO.md) (`README-GENTOO.md` inside the Linux tarballs) for kernel options (`uinput`, `hidraw`, `hid_uclogic=m`), shared Portage libraries, and running:

```sh
tar -xzf OpenTabletArtist-*-linux-*.tar.gz
cd OpenTabletArtist
sudo ./udev/install-udev.sh --blacklist-uclogic
./OpenTabletArtist
```

`install-udev.sh` includes a `GROUP="input", MODE="0660"` rule alongside `TAG+="uaccess"` so OpenRC systems without `elogind` work out of the box.

## Documentation & Recording

- **[Gentoo Setup Guide](docs/user/GENTOO.md)** and **[User Manual](docs/user/USERMANUAL.md)**
- **[Original Docs](https://docs.sevenpens.com/opentabletartist)**

### Record strokes for StrokeCorpus

In **Scribble**, use **Record** to save a recording. Give it a name that describes the stroke pattern. [StrokeCorpus](https://github.com/TheSevenPens/StrokeCorpus) groups familiar names by stroke type. Unfamiliar patterns appear under **Other** and keep the name you entered.
