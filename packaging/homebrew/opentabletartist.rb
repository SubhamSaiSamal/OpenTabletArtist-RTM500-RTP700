cask "opentabletartist" do
  arch arm: "osx-arm64", intel: "osx-x64"

  version "0.86.2"
  sha256 arm:   "0544f503c23df609bf14b4fa1f1b0b476cca66e011f568e44baeb74e9ae99348",
         intel: "0b1b0d73db750d75d68fd6590339d55aaf84a6d9a39bbff1bbc582a1c8234b2b"

  url "https://github.com/somewhat69/OpenTabletArtist-RTM500-RTP700/releases/download/v#{version}/OpenTabletArtist-v#{version}-#{arch}.tar.gz"
  name "OpenTabletArtist"
  desc "Cross-platform OpenTabletDriver UI for Huion RTM-500/RTP-700 and OTD tablets"
  homepage "https://github.com/somewhat69/OpenTabletArtist-RTM500-RTP700"

  app "OpenTabletArtist.app"

  zap trash: [
    "~/Library/Application Support/OpenTabletArtist",
    "~/Library/Application Support/OpenTabletDriver",
  ]

  caveats <<~EOS
    OpenTabletArtist is ad-hoc signed rather than Apple-notarized.
    If macOS Gatekeeper blocks first launch, clear quarantine once:
      xattr -cr /Applications/OpenTabletArtist.app

    Grant Input Monitoring and Accessibility permissions in:
      System Settings -> Privacy & Security
  EOS
end
