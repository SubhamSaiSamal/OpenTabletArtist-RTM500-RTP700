# Copyright 2026 OpenTabletArtist Contributors
# Distributed under the terms of the GNU General Public License v3

EAPI=8

inherit desktop linux-info udev wrapper xdg

DESCRIPTION="Cross-platform OpenTabletDriver UI with Huion RTM-500/RTP-700 touch strip, presets, and Pen Dynamics"
HOMEPAGE="https://github.com/somewhat69/OpenTabletArtist-RTM500-RTP700"
SRC_URI="
	amd64? ( https://github.com/somewhat69/OpenTabletArtist-RTM500-RTP700/releases/download/v${PV}/OpenTabletArtist-v${PV}-linux-x64.tar.gz -> ${P}-amd64.tar.gz )
	arm64? ( https://github.com/somewhat69/OpenTabletArtist-RTM500-RTP700/releases/download/v${PV}/OpenTabletArtist-v${PV}-linux-arm64.tar.gz -> ${P}-arm64.tar.gz )
	https://raw.githubusercontent.com/somewhat69/OpenTabletArtist-RTM500-RTP700/v${PV}/OpenTabletArtist/Assets/appicon.png -> ${P}.png
"
S="${WORKDIR}/OpenTabletArtist"

LICENSE="GPL-3+"
SLOT="0"
KEYWORDS="~amd64 ~arm64"
IUSE="+blacklist-uclogic"

RESTRICT="strip"

RDEPEND="
	dev-libs/icu
	dev-libs/openssl
	media-libs/fontconfig
	sys-libs/zlib
	x11-libs/libICE
	x11-libs/libSM
	x11-libs/libX11
	x11-libs/libXcursor
	x11-libs/libXrandr
	virtual/udev
"

DOCS=( README-LINUX.md README-GENTOO.md )

CONFIG_CHECK="~HIDRAW ~INPUT_UINPUT ~USB_HID"

src_unpack() {
	local archive
	for archive in ${A}; do
		case "${archive}" in
			*.tar.gz) unpack "${archive}" ;;
		esac
	done
}

src_install() {
	einstalldocs

	insinto /opt/opentabletartist
	doins -r Daemon BundledPlugins udev
	exeinto /opt/opentabletartist
	doexe OpenTabletArtist
	fperms +x /opt/opentabletartist/Daemon/OpenTabletDriver.Daemon

	make_wrapper opentabletartist /opt/opentabletartist/OpenTabletArtist

	newicon -s 256 "${DISTDIR}/${P}.png" opentabletartist.png
	make_desktop_entry opentabletartist OpenTabletArtist opentabletartist "Graphics;Settings;HardwareSettings" "StartupWMClass=OpenTabletArtist"

	sed -E 's/(TAG\+="uaccess", TAG\+="udev-acl")/\1, GROUP="input", MODE="0660"/g' \
		udev/99-opentabletdriver.rules > "${T}/99-opentabletdriver.rules" || die
	udev_dorules "${T}/99-opentabletdriver.rules"

	insinto /etc/modules-load.d
	newins - opentabletdriver-uinput.conf <<< "uinput"

	if use blacklist-uclogic; then
		insinto /etc/modprobe.d
		newins - 99-opentabletdriver-blacklist.conf <<< "blacklist hid_uclogic"
	fi
}

pkg_postinst() {
	xdg_pkg_postinst
	udev_reload
	elog "Ensure your user is in the 'input' group (especially on OpenRC without elogind):"
	elog "  gpasswd -a <user> input"
	elog "Unplug and replug your tablet (or reboot if hid_uclogic was already loaded)."
}

pkg_postrm() {
	xdg_pkg_postrm
	udev_reload
}
