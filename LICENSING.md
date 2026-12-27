# FRAME licensing and distribution

Copyright (c) 2026 DSMohamed

## FRAME v0.8.1

FRAME’s original source files, including the Windows editor, MCP server, native renderer, shaders, scripts and tests, are covered by the [Mozilla Public License 2.0](LICENSE) starting at v0.6.0. The same license applies to the original project documentation in this release. The files use the SPDX identifier `MPL-2.0`. This notice also applies where a file format cannot carry a header. The text of Exhibit B appears as part of the standard license. FRAME does not designate its files as incompatible with secondary licenses.

- [Browse the v0.8.1 source](https://github.com/DSMohamed/FRAME/tree/v0.8.1) or [download the source archive](https://github.com/DSMohamed/FRAME/archive/refs/tags/v0.8.1.zip).
- Releases v0.1.0 through [v0.5.0](https://github.com/DSMohamed/FRAME/tree/v0.5.0) remain available under their original [MIT terms](LICENSES/FRAME-through-v0.5.0-MIT.txt). The transition does not revoke earlier grants. Keep the historical notice with copies of earlier material.
- The existing sample projects and media under `showcase/` (copied to `Example/`) and `src/FRAME.ico` retain the prior MIT terms. Third-party works retain their own licenses. FRAME’s software license does not claim rights to a user's projects or exports.
- Contributions to covered files are accepted under MPL-2.0. Keep existing notices and add a matching SPDX identifier to new original source files. Identify third-party code, its source and terms separately.

MPL 2.0 operates at the file level. When distributing covered source or modifications, keep the required notices, license those files under MPL 2.0 and tell recipients how to obtain the license. When distributing an executable containing covered code, make the matching covered source available and tell recipients how to get it. New files containing no covered code can carry different terms. A fork that modifies the editor must point recipients to its own corresponding changes. The original FRAME tag alone will not contain them. See [MPL sections 3.1–3.4](https://www.mozilla.org/en-US/MPL/2.0/) and [Mozilla’s FAQ](https://www.mozilla.org/en-US/MPL/2.0/FAQ/).

## External FFmpeg and ffprobe

FRAME v0.8.1 publishes source on GitHub. Neither the source archives nor the Windows build script supply FFmpeg or ffprobe binaries in the app folder. The editor starts separate command-line processes using paths in the current Windows profile. It exchanges arguments, files, raw video and PCM over standard streams. FRAME does not link libav libraries. The OpenCvSharp slim runtime used by this release has video I/O disabled.

The selected [Gyan Essentials 9.0.2 package](https://github.com/GyanD/codexffmpeg/releases/tag/9.0.2) includes GPL components and enables version 3. Both programs report GPL version 3 or later with `-L`. See [Gyan’s build information](https://www.gyan.dev/ffmpeg/builds/), [FFmpeg’s licensing page](https://ffmpeg.org/legal.html) and [GPL section 6](https://spdx.org/licenses/GPL-3.0-or-later.html).

### Install for local use

From the FRAME folder run one of the first two commands in PowerShell. The third command verifies an existing installation without downloading or modifying it.

```powershell
.\Install-FFmpeg.ps1
.\Install-FFmpeg.ps1 -Archive C:\Downloads\ffmpeg-9.0.2-essentials_build.zip
.\Install-FFmpeg.ps1 -VerifyOnly
```

The installer either retrieves the archive directly from Gyan’s GitHub release or reads a supplied archive. SHA-256 for the pinned ZIP is `60F467265B1E312373DBCD92200C2618A74850F98D3D078E94296BB3FA2047BA`. It verifies the archive before extraction, writes only `ffmpeg.exe`, `ffprobe.exe`, `LICENSE` and `README.txt`, and checks their individual hashes. The vendor README records the build configuration and [upstream FFmpeg revision](https://github.com/FFmpeg/FFmpeg/commit/946fcce07b). The per-file hashes are in [Install-FFmpeg.ps1](Install-FFmpeg.ps1).

The install location is `%LOCALAPPDATA%\FRAME\FFmpeg\9.0.2-essentials`. No administrator access, PATH change or runtime download is required. If verification fails, close FRAME and rerun the installer with a clean archive. Confirm no other installed FRAME version needs this directory before removing it. v0.5 and earlier local builds use their own MediaTools folders.

### Distribution boundary

Do not upload an old build folder, a private Studio directory, the external tool directory or a cached vendor ZIP as a FRAME release. GitHub releases in this project are source-only. The pre-v0.6 local build scripts copied GPL executables into local output folders. Changing the app license does not resolve the obligations of anyone who distributes those binaries separately.

If a distributor chooses to bundle or mirror FFmpeg, first review the exact build, applicable notices, licenses and all corresponding source obligations for its distribution method. Provide the required corresponding source, including applicable build scripts, changes and linked components. A GPL text file or generic upstream source link alone is insufficient. For network downloads, review GPLv3 section 6(d) for equivalent source access and directions. This repository does not provide such a source bundle. Assess any future linking or tighter integration separately.

## Other components in a local build

| Component | Terms and location |
| --- | --- |
| .NET Windows runtime | Microsoft license and third-party notices under `MediaTools/dotnet-LICENSE.txt` and `dotnet-Notices.txt` |
| NAudio.Core and NAudio.WinMM 2.2.1 | MIT, [NAudio notice](NAudio-LICENSE.txt) copied to MediaTools |
| OpenCvSharp and OpenCV 4.13 slim | Apache-2.0, [Apache license](OpenCV-LICENSE.txt) copied to MediaTools |
| whisper.cpp b5907 and ggml | [Upstream MIT notice](https://github.com/ggml-org/whisper.cpp/blob/b5907/LICENSE) copied to `MediaTools/Whisper-LICENSE.txt` |
| Whisper base model in ggml format | [OpenAI MIT notice](LICENSES/Whisper-model.txt) and [model license statement](https://github.com/openai/whisper#license) |
| SDL 2.28.5 | [zlib notice](LICENSES/SDL2.txt) |

The local runtime also uses Windows system components and compiler runtime support. This inventory and the automated checks are engineering documentation, not a full legal audit of every transitive library, codec patent or distribution territory.

## Release checks

1. Update versions, source links and this inventory. Preserve the license, notices and SPDX headers. Compare the exact binary package with the source used to build it.
2. Run `./Test-Distribution.ps1 -Path outputs/v0.8.1`. The build runs this check too. It checks required files and rejects common FFmpeg executable, library and archive names. It cannot recognize arbitrary renamed binaries.
3. Run `python tests/licensing.py qa06` against an isolated build, then run the editing suites in [README.md](README.md). Confirm the desktop license view and `frame_licenses` show the matching source URL and external dependency status.
4. Review the staged files and source archive. Publish only the annotated tag and source release notes. Verify the public source link, release assets and historical tags. Review dependencies and licensing again before introducing any public binary distribution.
