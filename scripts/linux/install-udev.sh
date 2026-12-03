#!/usr/bin/env bash
# Installs OpenTabletDriver/OpenTabletArtist udev rules, ensures /dev/uinput access,
# and optionally blacklists hid_uclogic for Gentoo (OpenRC or systemd) and other Linux distros.
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
RULES_SRC="$SCRIPT_DIR/99-opentabletdriver.rules"
RULES_DEST="/etc/udev/rules.d/99-opentabletdriver.rules"
BLACKLIST_CONF="/etc/modprobe.d/99-opentabletdriver-blacklist.conf"
MODULES_CONF="/etc/modules-load.d/opentabletdriver-uinput.conf"

BLACKLIST_UCLOGIC=0
FORCE_INPUT_GROUP=1
TARGET_USER="${SUDO_USER:-${USER:-}}"

usage() {
  cat <<EOF
Usage: sudo $0 [OPTIONS]

Options:
  --blacklist-uclogic   Blacklist kernel hid_uclogic module and try unloading it (recommended for Huion RTP-700/RTM-500).
  --no-input-group      Keep uaccess/udev-acl tags only (omit GROUP="input", MODE="0660" OpenRC fallback).
  --user <name>         Username to check for 'input' group membership (default: SUDO_USER).
  -h, --help            Show this help message.
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --blacklist-uclogic) BLACKLIST_UCLOGIC=1 ;;
    --no-input-group)    FORCE_INPUT_GROUP=0 ;;
    --user)              TARGET_USER="${2:-}"; shift ;;
    -h|--help)           usage; exit 0 ;;
    *) echo "Unknown option: $1" >&2; usage >&2; exit 1 ;;
  esac
  shift
done

if [[ "${EUID:-$(id -u)}" -ne 0 ]]; then
  echo "Please run as root (e.g. sudo $0 $*)" >&2
  exit 1
fi

if [[ ! -f "$RULES_SRC" ]]; then
  echo "Missing rules file: $RULES_SRC" >&2
  exit 1
fi

mkdir -p /etc/udev/rules.d
if [[ "$FORCE_INPUT_GROUP" -eq 1 ]]; then
  # Pure OpenRC setups without elogind/systemd-logind do not apply TAG+="uaccess".
  # Adding GROUP="input", MODE="0660" grants access to members of the 'input' group.
  sed -E 's/(TAG\+="uaccess", TAG\+="udev-acl")/\1, GROUP="input", MODE="0660"/g' "$RULES_SRC" > "$RULES_DEST"
else
  cp "$RULES_SRC" "$RULES_DEST"
fi
chmod 0644 "$RULES_DEST"
echo "Installed $RULES_DEST"

if ! modprobe uinput 2>/dev/null; then
  if [[ ! -e /dev/uinput ]]; then
    echo "Warning: could not load 'uinput' kernel module and /dev/uinput does not exist." >&2
    echo "Ensure CONFIG_INPUT_UINPUT=m (or =y) is enabled in your kernel config." >&2
  fi
fi

mkdir -p /etc/modules-load.d
echo "uinput" > "$MODULES_CONF"
echo "Enabled uinput autoload in $MODULES_CONF"

if [[ "$BLACKLIST_UCLOGIC" -eq 1 ]]; then
  mkdir -p /etc/modprobe.d
  cat > "$BLACKLIST_CONF" <<'EOF'
# Let OpenTabletDriver claim Huion / UC-Logic tablets directly via hidraw.
blacklist hid_uclogic
EOF
  chmod 0644 "$BLACKLIST_CONF"
  echo "Installed $BLACKLIST_CONF"
  if lsmod 2>/dev/null | grep -q '^hid_uclogic\b'; then
    modprobe -r hid_uclogic || echo "Note: hid_uclogic is currently busy; unplug/replug tablet or reboot."
  fi
fi

if command -v udevadm >/dev/null 2>&1; then
  udevadm control --reload-rules
  udevadm trigger --subsystem-match=hidraw --subsystem-match=usb --subsystem-match=misc || true
  echo "Reloaded udev rules."
fi

if [[ "$FORCE_INPUT_GROUP" -eq 1 && -n "$TARGET_USER" ]] && getent group input >/dev/null 2>&1; then
  if ! id -nG "$TARGET_USER" 2>/dev/null | grep -qw input; then
    echo ""
    echo "NOTE for OpenRC without elogind:"
    echo "  User '$TARGET_USER' is not in the 'input' group."
    echo "  Run: sudo gpasswd -a $TARGET_USER input"
    echo "  Then log out, log back in, and replug your Huion RTP-700."
  fi
fi
