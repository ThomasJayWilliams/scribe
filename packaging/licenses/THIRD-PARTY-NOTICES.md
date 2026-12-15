# Third-party components bundled with Scribe

Scribe’s Windows installer may redistribute the following native tools.
**You (the redistributor) are responsible for complying with each license.** This
file is a practical summary, not legal advice. Keep the upstream license texts
that ship with each download.

## FFmpeg (`ffmpeg.exe`, `ffprobe.exe`)

- **Upstream:** https://ffmpeg.org/
- **Windows x64 build used by the packaging script:** [gyan.dev FFmpeg essentials](https://www.gyan.dev/ffmpeg/builds/) (`ffmpeg-release-essentials.zip`)
- **Windows arm64 build used by the packaging script:** [BtbN FFmpeg-Builds](https://github.com/BtbN/FFmpeg-Builds/releases) (`ffmpeg-master-latest-winarm64-gpl.zip`)
- **Typical license for “essentials” builds:** LGPL (see the `LICENSE` / `LICENSE.txt` inside the zip). GPL builds also exist — do **not** substitute a GPL build unless you accept GPL redistribution obligations for the combined work.
- **Requirements (LGPL summary):** allow reverse engineering for debugging LGPL parts, provide attribution, and if you modify LGPL libraries ship object files / offer corresponding source as required by the license. Shipping unmodified LGPL binaries next to a proprietary/other-licensed app is a common pattern; still read the actual license files.

## ExifTool (`exiftool\` tree)

- **Upstream:** https://exiftool.org/
- **License:** dual-licensed under the Perl Artistic License and the GNU GPL (see `exiftool\exiftool_files\LICENSE` and related files in the tree).
- **Windows package also includes** a Perl runtime (Strawberry Perl components) with their own licenses (`Licenses_Strawberry_Perl.zip` in the tree). Redistribute those license files with the product.

## SeaweedFS (`seaweed\weed.exe`)

- **Upstream:** https://github.com/seaweedfs/seaweedfs
- **License:** Apache License 2.0 (see the SeaweedFS repository `LICENSE`).
- **Requirements (summary):** include the Apache 2.0 license and NOTICE (if any), and preserve copyright / attribution notices.

## .NET runtime (self-contained publish)

- Self-contained `win-x64` / `win-arm64` publish embeds the .NET runtime under Microsoft’s terms for redistributing the runtime with apps.
- See: https://dotnet.microsoft.com/

## Notes for Scribe packaging

- The MSI build script downloads arch-matched **ffmpeg** and **SeaweedFS** (`windows_amd64.zip` only — SeaweedFS does not publish Windows arm64; WoA uses amd64 via emulation); ExifTool is taken from the repo’s committed `exiftool\` folder (x64 pack; Windows on ARM may run it via emulation).
- Do not commit downloaded ffmpeg/weed binaries to git (they are gitignored). Build machines fetch them at package time.
- After install, runtime data (SQLite DB, SeaweedFS volume files) is created under the install directory.
