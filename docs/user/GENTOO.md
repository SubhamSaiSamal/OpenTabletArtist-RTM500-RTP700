# Gentoo Linux Setup Guide (Huion RTP-700 / RTM-500)

The `linux-x64` (`x86_64`) and `linux-arm64` (`aarch64`) release archives are **self-contained** — you do **not** need to emerge `.NET 10`.

## 1. Kernel Requirements

Ensure these kernel options are enabled (`=y` or `=m`):

```text
CONFIG_HIDRAW=y
CONFIG_USB_HID=y
CONFIG_INPUT_UINPUT=m       # (or =y) required for LinuxArtistMode virtual tablet & pen pressure/tilt
CONFIG_HID_UCLOGIC=m        # build as module (NOT =y) so it can be blacklisted for OpenTabletDriver
```

If using OpenRC with `/etc/conf.d/modules`, ensure `uinput` is loaded on boot (or add `modules="uinput"`).

## 2. System Shared Libraries (Portage)

Most graphical Gentoo desktops already have these, otherwise emerge:

```sh
sudo emerge -n media-libs/fontconfig dev-libs/icu sys-libs/zlib dev-libs/openssl \
  x11-libs/libX11 x11-libs/libICE x11-libs/libSM x11-libs/libXcursor x11-libs/libXrandr
```

If you run a pure **Wayland** compositor (Sway / Hyprland / River / Plasma Wayland) without `Xwayland`, install `media-libs/fontconfig`, `dev-libs/icu`, `sys-libs/zlib`, and `dev-libs/openssl` (plus `libGL` / `mesa` if needed).

## 3. Extract & Install udev Rules

```sh
tar -xzf OpenTabletArtist-*-linux-*.tar.gz
cd OpenTabletArtist
sudo ./udev/install-udev.sh --blacklist-uclogic
```

What `install-udev.sh` does:
- Installs `99-opentabletdriver.rules` (includes Huion RTP-700 `256c:006d` & `256c:0064`, `LIBINPUT_IGNORE_DEVICE="1"`, and `/dev/uinput`) into `/etc/udev/rules.d/`.
- Adds `GROUP="input", MODE="0660"` alongside `TAG+="uaccess"` so **OpenRC setups without `elogind`** work cleanly (make sure your user is in the `input` group: `sudo gpasswd -a "$USER" input`, then re-login).
- Enables `/etc/modules-load.d/opentabletdriver-uinput.conf` and blacklists `hid_uclogic` in `/etc/modprobe.d/99-opentabletdriver-blacklist.conf`.

Unplug and replug your **Huion RTP-700** after running the script (or reboot if `hid_uclogic` was already bound).

## 4. Launch OpenTabletArtist

```sh
./OpenTabletArtist
```

Notes for **Huion RTP-700** on Linux:
- Default movement mode on Linux is **Normal (Absolute)** (`LinuxArtistMode`), which delivers pen pressure + tilt + eraser via `/dev/uinput`.
- All **6 Express Keys (`B1–B6`)** and the **8-step Touch Strip (`1–8`)** work with presets (Krita, GIMP, Blender, Figma, General, etc.).
- Mouse click & scroll actions on express keys / touch strip automatically use OpenTabletDriver's virtual mouse fallback alongside `LinuxArtistMode`.
