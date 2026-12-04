# Community Packaging Recipes

Ready-to-use manifests for package managers, synced to release **`v0.86.2`**.

| Platform | Package Manager | Manifest |
|---|---|---|
| **Windows** | Scoop | [`scoop/opentabletartist.json`](scoop/opentabletartist.json) |
| **Arch / CachyOS / EndeavourOS** | AUR (`opentabletartist-bin`) | [`aur/PKGBUILD`](aur/PKGBUILD) · [`aur/.SRCINFO`](aur/.SRCINFO) |
| **Gentoo** | Portage overlay (`x11-drivers/opentabletartist-bin`) | [`gentoo/x11-drivers/opentabletartist-bin/opentabletartist-bin-0.86.2.ebuild`](gentoo/x11-drivers/opentabletartist-bin/opentabletartist-bin-0.86.2.ebuild) |
| **macOS** | Homebrew Cask | [`homebrew/opentabletartist.rb`](homebrew/opentabletartist.rb) |

## Quick Usage

### Windows (Scoop)

```powershell
scoop install https://raw.githubusercontent.com/somewhat69/OpenTabletArtist-RTM500-RTP700/master/packaging/scoop/opentabletartist.json
```

### Arch Linux (local `makepkg` or AUR submission)

```sh
cd packaging/aur
makepkg -si
```

### Gentoo (local Portage repo)

Copy `packaging/gentoo/x11-drivers/opentabletartist-bin` into your local repository (for example `/var/db/repos/localrepo/x11-drivers/opentabletartist-bin/`), run `ebuild ... manifest`, and emerge:

```sh
sudo emerge --ask x11-drivers/opentabletartist-bin
```

### macOS (Homebrew)

```sh
brew install --cask ./packaging/homebrew/opentabletartist.rb
```
