# Linux Setup Guide (Ubuntu, Debian, Fedora, Arch, Alpine, Void & Gentoo)

OpenTabletArtist ships **self-contained single-file Linux builds** — no manual `.NET 10` SDK or runtime installation is needed on any Linux distro.

## 1. Choose Your Package

| Distro Family | Architecture | Release Asset |
|---|---|---|
| **Ubuntu / Debian / Linux Mint / Pop!_OS** | `x86_64` (`amd64`) | `OpenTabletArtist-<tag>-linux-x64.deb` |
| **Ubuntu / Debian** (Raspberry Pi, ARM64 laptops/SBCs) | `aarch64` (`arm64`) | `OpenTabletArtist-<tag>-linux-arm64.deb` |
| **Fedora / RHEL / Nobara / openSUSE / AlmaLinux / Rocky** | `x86_64` | `OpenTabletArtist-<tag>-linux-x64.rpm` |
| **Fedora / RHEL / openSUSE** (`aarch64`) | `aarch64` | `OpenTabletArtist-<tag>-linux-arm64.rpm` |
| **Arch / CachyOS / EndeavourOS / Manjaro / SteamOS / NixOS / Void (glibc) / Gentoo (glibc)** | `x86_64` | `OpenTabletArtist-<tag>-linux-x64.tar.gz` |
| **Arch ARM / Asahi / NixOS / Void (glibc) / Gentoo (glibc)** | `aarch64` | `OpenTabletArtist-<tag>-linux-arm64.tar.gz` |
| **Alpine Linux / Void (musl) / Gentoo (musl)** | `x86_64` | `OpenTabletArtist-<tag>-linux-musl-x64.tar.gz` |
| **Alpine Linux / Void (musl) / Gentoo (musl)** | `aarch64` | `OpenTabletArtist-<tag>-linux-musl-arm64.tar.gz` |

---

## 2. Distro Installation Instructions

### Debian, Ubuntu, Linux Mint, Pop!_OS (`.deb`)

```bash
# x86_64
sudo apt install ./OpenTabletArtist-v0.86.0-linux-x64.deb

# arm64 / aarch64
sudo apt install ./OpenTabletArtist-v0.86.0-linux-arm64.deb
```

The `.deb` installs:
- `/usr/bin/opentabletartist` and `/opt/opentabletartist/` (app, daemon, `OpenTabletArtist.Dynamics`)
- Desktop menu entry & icon (`opentabletartist.desktop`)
- `/usr/lib/udev/rules.d/99-opentabletdriver.rules` (`uaccess` + `input` group fallback)
- `/usr/lib/modules-load.d/opentabletdriver-uinput.conf` (`uinput`)
- `/usr/lib/modprobe.d/99-opentabletdriver-blacklist.conf` (`blacklist hid_uclogic`)

After first install (or without rebooting), reload udev and unload `hid_uclogic`, then replug your tablet:

```bash
sudo modprobe uinput || true
sudo modprobe -r hid_uclogic || true
sudo udevadm control --reload-rules
sudo udevadm trigger --subsystem-match=hidraw --subsystem-match=usb --subsystem-match=misc
opentabletartist
```

> **Note:** All Debian/Ubuntu builds target modern glibc (`2.31+`). If `OpenTabletDriver.Daemon` cannot claim your tablet after install, unplug and replug the USB cable.

---

### Fedora, Nobara, RHEL, AlmaLinux, Rocky Linux, openSUSE (`.rpm`)

```bash
# Fedora / RHEL / Nobara (x86_64)
sudo dnf install ./OpenTabletArtist-v0.86.0-linux-x64.rpm

# Fedora / RHEL (aarch64)
sudo dnf install ./OpenTabletArtist-v0.86.0-linux-arm64.rpm

# openSUSE Tumbleweed / Leap (unsigned local RPM)
sudo zypper install --allow-unsigned-rpm ./OpenTabletArtist-v0.86.0-linux-x64.rpm
```

Ensure standard X11/font/ICU runtime libraries are installed if you run a minimal image:

```bash
# Fedora / RHEL
sudo dnf install fontconfig libX11 libXcursor libXrandr libICE libSM libicu zlib

# openSUSE
sudo zypper install fontconfig libX11-6 libXcursor1 libXrandr2 libICE6 libSM6 libicu zlib
```

Reload udev and unload `hid_uclogic` once (or reboot), then launch `opentabletartist`:

```bash
sudo modprobe uinput || true
sudo modprobe -r hid_uclogic || true
sudo udevadm control --reload-rules
sudo udevadm trigger --subsystem-match=hidraw --subsystem-match=usb --subsystem-match=misc
opentabletartist
```

---

### Arch Linux, EndeavourOS, CachyOS, Manjaro, NixOS, Void glibc (`.tar.gz`)

```bash
tar -xzf OpenTabletArtist-v0.86.0-linux-x64.tar.gz   # or linux-arm64.tar.gz
cd OpenTabletArtist
sudo ./udev/install-udev.sh --blacklist-uclogic
./OpenTabletArtist
```

Runtime packages (usually already installed on desktop spins; needed only on bare setups):
- **Arch / CachyOS:** `sudo pacman -S fontconfig libx11 libxcursor libxrandr icu zlib`
- **Void (glibc):** `sudo xbps-install -S fontconfig libX11 libXcursor libXrandr icu zlib`

---

### Alpine Linux, Void musl, Gentoo musl (`linux-musl-*.tar.gz`)

Use the dedicated `linux-musl-x64` or `linux-musl-arm64` tarball (self-contained with native musl `.NET 10`, `SkiaSharp`, and `HarfBuzzSharp` libraries):

```bash
tar -xzf OpenTabletArtist-v0.86.0-linux-musl-x64.tar.gz   # or linux-musl-arm64.tar.gz
cd OpenTabletArtist
sudo ./udev/install-udev.sh --blacklist-uclogic
./OpenTabletArtist
```

If you are on a minimal musl install, ensure C++ stdlib, ICU, fontconfig, and X11 client libraries exist:
- **Alpine Linux:** `sudo apk add libstdc++ libgcc icu-libs fontconfig libx11 libxcursor libxrandr`
- **Void Linux (musl):** `sudo xbps-install -S libstdc++ icu fontconfig libX11 libXcursor libXrandr`
- **Gentoo (musl / OpenRC / systemd):** see [GENTOO.md](GENTOO.md) (also bundled as `README-GENTOO.md`).

On OpenRC systems without `elogind`, `install-udev.sh` automatically adds `GROUP="input", MODE="0660"` to `/etc/udev/rules.d/99-opentabletdriver.rules`. Add your user to `input` if prompted:

```bash
sudo gpasswd -a "$USER" input
```

---

## 3. Auto-run at Login on Linux

1. Open **OpenTabletArtist**.
2. Go to **Settings → System → Auto-run**.
3. Enable **Start OpenTabletArtist at login**.

This writes a standard XDG Autostart entry at `$XDG_CONFIG_HOME/autostart/OpenTabletArtist.desktop` (default `~/.config/autostart/OpenTabletArtist.desktop`) running OpenTabletArtist with `--background` so it starts minimized in your system tray at sign-in.

- To open the window later, click the system-tray icon or launch `OpenTabletArtist` again (the single-instance guard focuses the running window).
- On bare window managers without an XDG autostart daemon (`dwm`, minimal `i3` without `dex`), add `opentabletartist --background &` (or `/path/to/OpenTabletArtist --background &`) to your WM startup script.

### Global hotkeys and per-app preset switching

- **X11 sessions:** shortcuts set under **Settings → Hotkeys** are taken system-wide with `XGrabKey`, and **Presets → Switch presets with the focused app** reads the focused window from the window manager (`_NET_ACTIVE_WINDOW`). Application names match the process name or the window class, so `krita` matches `org.kde.krita`.
- **Wayland sessions:** Wayland does not let an application take a key system-wide or see which window has focus. Both features therefore work only while an X11 (XWayland) application has focus; the Hotkeys page shows a note saying so. For a shortcut that must work everywhere, bind it in your desktop's own keyboard settings instead.

---

## 4. App Menu & Desktop Entry

For `.tar.gz` installs, you can also enable **Settings → System → Application menu** inside the app to register `~/.local/share/applications/OpenTabletArtist.desktop` and its icon automatically (`.deb` and `.rpm` packages install the system-wide desktop entry for you).

---

## 5. Tablet Driver Mode Notes

- Artist mode on Linux uses OpenTabletDriver's **`LinuxArtistMode`** (uinput pen device with pressure & tilt) plus virtual mouse fallback for express-key click/scroll bindings.
- For Huion **RTM-500** (`256c:006d`) and **RTP-700** (`256c:0064`), blacklisting `hid_uclogic` lets OpenTabletDriver's bundled daemon drive the tablet directly with 8-step touch strip and 4/6 express key support.
