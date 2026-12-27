# FRAME releases

The v0.1 and v0.2 commits reconstruct saved source snapshots. The original per-edit history did not exist before Git initialization. Historical Windows builds were tested locally. The public tags contain source, not packaged installers.

## v0.8.2 • Recovery, proxy retry and live camera cuts

- Keep the previous autosave alongside the current one. A damaged current snapshot is preserved for inspection when possible. FRAME falls back to the previous readable edit and reports the recovery source via `frame_status`.
- Retry a failed or cancelled proxy batch in Media bins or with `frame_proxy` action `retry`. The original asset IDs and size are reused. Opening a different project clears retry state.
- Cut on the displayed frame of a playing multicam grid without restarting the angle decoder or Program audio clock. Inspect the active angle, cuts and skipped mosaics through `liveStatus`.
- Check offset changes against camera 1 in Create multicam or through `frame_multicam` action `drift`. Compare shared sound at the beginning and end before deciding whether to retime footage.

### Fixes and verification

- A single damaged recovery file could leave the last session inaccessible. Startup now tries two snapshots and avoids rotating a restored primary until another edit. If quarantine fails, FRAME blocks automatic overwrites and reports the issue.
- Previously the live grid reopened and reset playback after each cut. The displayed-frame path now retains its session. Stale proxy jobs cannot expose retry actions in a different project.
- Added [stability tests](https://github.com/DSMohamed/FRAME/blob/v0.8.2/tests/stability.py) covering forced exits, a malformed autosave, nested edits, a failed second encode, retry, known audio delay, seven cuts across eight mixed-rate sources, an offline drive and a sparse two-hour timeline. See the [performance log](https://github.com/DSMohamed/FRAME/blob/v0.8.2/PERFORMANCE.md) and [MCP inventory](https://github.com/DSMohamed/FRAME/blob/v0.8.2/MCP_COVERAGE.md).

### Limits and compatibility

- Project schema remains 7. Recovery belongs to the executable folder. It cannot restore source files, undo history or interrupted jobs. Retry rebuilds the whole batch in the current session.
- Drift analysis needs common audio across at least 20 seconds and measures residual delays within ±2 seconds. It does not retime or correct drift.
- After a live cut the dimmed monitor shows the selected raw tile until the grid closes. Off-frame edits leave live mode. The low-resolution test does not establish sustained HD or 4K multicam throughput.
- Source-only release under MPL-2.0 with existing notices. FFmpeg and ffprobe remain external. See [setup](https://github.com/DSMohamed/FRAME/blob/v0.8.2/LICENSING.md).

## v0.8.1 • Media and multicam hardening

- Organize bins up to 16 levels deep. Filter a whole branch, move bins and promote children on deletion. Folder relinking can include subfolders and rejects duplicate matches before making changes.
- Generate proxies for up to 256 videos per batch with progress and cancellation. Keep editing while encoding. Attach the completed batch as one undo step. Exports still require originals.
- Nest reusable timelines up to eight levels. Save inside a child and return one level at a time. Validation rejects cycles, excessive expansion and overlapping placements.
- Estimate camera offsets from shared audio, review confidence and adjust frames. Monitor synchronized moving tiles with Program audio. Cut with the mouse, number keys or MCP. Clients can inspect a live PNG grid and current frame.
- Added a [roadmap](https://github.com/DSMohamed/FRAME/blob/v0.8.1/ROADMAP.md), [feature matrix](https://github.com/DSMohamed/FRAME/blob/v0.8.1/FEATURE_MATRIX.md), [MCP action inventory](https://github.com/DSMohamed/FRAME/blob/v0.8.1/MCP_COVERAGE.md) and [performance log](https://github.com/DSMohamed/FRAME/blob/v0.8.1/PERFORMANCE.md). The five media tools extend the existing 27-tool contract.

### Fixes and checks

- Earlier proxy work could fail on unrelated timeline changes. Attachment now checks the target assets and timestamps on the latest project. A cancelled or rejected batch leaves prior attachments intact.
- The first live grid layout let a third tile overlap the controls. The panel now calculates row and column counts. Desktop tests cover tile bounds for every camera count from two to eight.
- Added checks for recursive relink ambiguity, undoable proxy batches, project migration, nested export, circular edits, known audio offsets, ambiguous tones, live cuts schema drift and upper bounds for the grid, bin tree and nest depth. The benchmark checks both 1080p and 4K exports.

### Compatibility and limits

- FRAME reads schemas 1–7 and writes schema 7. Save older projects as copies. Previous versions cannot open schema 7. Tracks and sequence settings remain shared across nested timelines.
- Automatic sync examines up to 30 seconds, searches within ±10 seconds of camera 1 and needs common sound. Use manual offsets for weak matches. It does not correct drift. The 12 fps grid may skip late frames. Playback restarts after cuts and stops at the selected segment boundary.
- Batches encode sequentially. Removing or replacing a target can invalidate a batch. Detaching keeps files on disk. Recursive matching searches up to 32 levels and skips reparse points.
- Public release is source only under MPL-2.0 with previous notices preserved. FFmpeg and ffprobe remain external. See [setup](https://github.com/DSMohamed/FRAME/blob/v0.8.1/LICENSING.md).

## v0.8.0 • Media management, nested sequences and multicam

- Organize imported files into named bins, filter by filename, and find unfiled or offline assets. Relink a single file or match a folder of moved originals. An incompatible replacement leaves the project unchanged.
- Generate H.264 proxies with 640, 960 or 1280 pixel maximum long edges, attach an existing proxy, toggle preview routing and cancel generation. Offline assets remain editable. Export checks required originals before starting.
- Nest clips and linked partners, reopen the child timeline, place it multiple times or unpack one placement. Edits in the child propagate to all instances. Rate changes now include child timelines and camera offsets.
- Cut between 2–8 cameras with manual sync offsets, a synchronized still grid, 1–8 shortcuts and optional continuous master audio. Replace a segment's angle or flatten it to an ordinary video clip.
- The [v0.8 guide](https://github.com/DSMohamed/FRAME/blob/v0.8.0/README.md#media-and-assembly-commands) covers five new MCP tools. The server exposes 27 tools including `frame_bins`, `frame_relink`, `frame_proxy`, `frame_nest` and `frame_multicam`.

### Fixes and verification

- A cold Windows launch exceeded the previous 20-second connection window under memory pressure. MCP now waits up to 75 seconds for a newly started editor. A split nest triggered an invalid thumbnail lookup. Thumbnail requests now skip containers.
- Added an isolated library suite with generated color and audio fixtures. It checks filtering, missing media, stale revisions, proxy encoding, original-only export, frame-accurate angle changes, child edits, save and reopen, unpacking and rollback. It also covers split placements and frame-rate conversion inside a nest.
- Desktop checks include the bin browser, media actions, nesting and camera grid. The project guide includes a screenshot of the sample multicam edit.

### Compatibility and limits

- Save older projects as copies. FRAME reads schemas 1–6 and saves schema 6. Earlier builds cannot read the new files.
- Bins are flat. Folder matching is nonrecursive. One proxy is generated at a time. Keep the project unchanged during generation. Detaching keeps the file on disk. Thumbnails, tracking, speech and export use originals.
- Nests support one level and share track settings. Apply effects inside the child. Camera sync uses manual offsets, and the angle grid shows stills. Keyboard cuts restart playback. Master audio remains a separate clip.
- The public release contains source under MPL-2.0 with existing asset and third-party notices. FFmpeg and ffprobe stay external. See [licensing and setup](https://github.com/DSMohamed/FRAME/blob/v0.8.0/LICENSING.md).

## v0.7.0 • Sequence settings and dual monitors

- Open **Sequence settings** from the Program ratio button. Choose 24, 25, 30, 48, 50 or 60 fps, four aspect ratios and a 720, 1080 or 2160 pixel short edge. Open a video in Source and use **Match Source** to select the closest presets.
- Change an existing sequence in one undo step. FRAME retimes cut boundaries, linked A/V, markers, fades, active transitions and keyframes. Source in-points stay in seconds. Exports inherit sequence size and rate, with an optional size override.
- Double-click media for side-by-side Source and Program monitors. Each has its own playhead and scrubber. Click or press Tab to change focus. Solo and Dual switch layouts. Playing the timeline keeps source marks and patch targets available.
- The [MCP guide](https://github.com/DSMohamed/FRAME/blob/v0.7.0/README.md#sequence-and-monitor-commands) covers two new tools. `frame_sequence` reads, sets and matches settings. `frame_monitors` changes focus and layout and returns labeled Source and Program PNGs together. The server now exposes 22 tools.

### Fixes and checks

- Replaced fixed 30 fps assumptions in the timeline, source preview cache, trims, audio sample counts, playback, speech, tracking and both render paths. The two-second cache command and the 0.1-second pad on each side of a silence cut now follow the sequence rate. Removed repeated tool descriptions from the MCP example.
- Narrow windows show a shorter Source clock with In and Out details on hover. The Program clock stays visible in the dual view. Opening Source no longer cancels a pending Program still.
- Checked both window sizes and tested matching, linked trims, playhead conversion, keyframe collision rollback, save and reopen, stale revisions, paired PNGs and real exports through MCP. The initial retime test assumed marker placement left the playhead unchanged. It now seeks to the test position explicitly. One-second MP4 checks at all six rates returned the requested frame counts and one second of audio.

### Compatibility and limits

- Save older projects as copies. Schemas 1–4 open at 30 fps. New files use schema 5 and require FRAME 0.7 or later.
- Rates are constant whole numbers. Fractional and variable rates use the selected output cadence. Changing rates rounds to whole frames and may move a cut slightly. FRAME rejects invalid trims, collapsed clips, merging markers or keys, and transitions beyond 300 frames.
- One monitor plays at a time. Layout and source marks are session state. Comparison needs a visual source and a nonempty timeline.
- The GitHub release is source-only under MPL-2.0. FFmpeg tools remain external. See [licensing and setup](https://github.com/DSMohamed/FRAME/blob/v0.7.0/LICENSING.md).

## v0.6.0 • Licensing and external media tools

- FRAME source now uses [Mozilla Public License 2.0](https://github.com/DSMohamed/FRAME/blob/v0.6.0/LICENSE). Source headers and package metadata identify MPL-2.0. Versions v0.1.0 through v0.5.0 keep their MIT terms. Existing sample media, example projects and icon retain the original MIT notice.
- [Read the licensing guide](https://github.com/DSMohamed/FRAME/blob/v0.6.0/LICENSING.md) for source availability, third-party terms and redistribution boundaries. The desktop view under **F1 → Licenses and source** and the read-only `frame_licenses` MCP tool show the matching source location. MCP now exposes 20 tools. Projects remain on schema 4.
- Windows setup installs Gyan FFmpeg Essentials 9.0.2 and ffprobe separately in the current user profile. The installer verifies the ZIP, executables, GPL text and build notes using SHA-256. The local build no longer copies these GPL tools into FRAME. Use `./bootstrap.ps1` for a fresh checkout or `./Install-FFmpeg.ps1` for an existing v0.6 build on a new account. Use `-VerifyOnly` for offline verification.

### Fixes and checks

- Replaced the old length-only tool copy check. The package guard rejects known FFmpeg binary and archive names. Missing dependencies now produce setup instructions before the window opens, avoiding the recovery cleanup path. License reporting works without opening the editor.
- Added licensing tests for source notices, historical MIT text, installer verification, rejection of a bad ZIP, simulated accidental bundling, upstream GPL flags and MCP metadata. Rechecked the desktop license dialog and the isolated Windows build with the editing, engine, integration and motion suites.

### Limits

- This is a source-only release. FFmpeg and ffprobe remain external GPL programs. Previous local output directories still have their old copies. Do not redistribute those folders as v0.6. A future binary release or mirrored FFmpeg package needs its own review of the exact distribution and applicable source obligations.
- The installer targets Windows x64 and a pinned vendor build. First-time setup requires network access or the exact verified ZIP. Cache, renderer and timeline behavior otherwise follow v0.5.

## v0.5.0 • Rendering and playback

- Added a C++17 Direct3D 11 renderer and HLSL compute shader for motion transforms, color adjustments, transitions and layer blending. The same compositor serves playback, previews and exports. Hardware detection and CPU fallback are built in.
- Added a bounded RAM cache for PNG previews and playback frames. Use **Engine** to change the 256 MiB default, adjust the eight-frame read-ahead queue, warm the next two seconds or clear the cache.
- Added `frame_engine` and `frame_status.engine`. Inspect the active GPU, renderer, cache and playback counters, change modes, warm a range or cancel the job. All 19 MCP tools use the same desktop session. Existing project schema 4 remains unchanged.

### Fixes and validation

- Moved frame preparation off the UI thread and smoothed presentation timing when audio device position advances in jumps. Added generation checks for cancelled work, source preview reuse and a fallback build-tool lookup for installed MSVC components.
- An early test failed to allocate a 1080p frame during a motion export under memory pressure. The same export succeeded on retry. Added upload texture reuse and a pre-export cache release and compaction step under high memory load. Very large projects can still exhaust RAM or VRAM.
- Verified the Windows build over MCP using the engine, sequence, precision, integration and motion suites. Tested fallback in a copy without FrameRender.dll. The debug window check captured the Engine controls.
- On the local RTX 3070 Adrift benchmark, median repeated MCP previews fell from 358.7 to 26.3 ms. One 1080p NVENC export took 6.37 seconds versus 11.90 seconds on v0.4. See ENGINE.md for the method and limitations.

### Compatibility and limits

- Keep FrameRender.dll next to FRAME.exe. A missing or incompatible DLL disables hardware compositing. Simple timelines still use FFmpeg. Decoding, spatial effects, grain, text rasterization and object analysis still involve CPU work. Hardware video encoding is independent.
- Cache and renderer settings are session-local. Playback remains 30 fps. Neither cache size nor read-ahead guarantees real-time playback.
- This GitHub release includes the source and build instructions. Windows builds require Visual Studio x64 C++ tools and a Windows SDK with FXC alongside the dependencies installed by bootstrap.ps1.

## v0.4.0 • Source and sequence editing

- Double-click media to open Source. Scrub or play the original, mark inclusive In and Out frames with I and O, choose video and audio destinations, then insert or overwrite. The + button still appends the full clip.
- Choose Both to create a linked A/V pair. Separate existing embedded audio, link aligned clips or unlink them in the Clip inspector. Linked selections share timing edits, cuts, duplication, deletion and undo.
- Add, name, reorder, disable and remove empty tracks in Tracks. Enable Sync for rows that should follow time changes. Insert can split crossing clips. Extract, ripple delete and silence trimming can remove material on synced rows. Sync defaults to off.
- Added `frame_source`, `frame_tracks`, `frame_link`, `frame_edit` duplication and extended status data. The executable and MCP server report 0.4.0. See README.md for the MCP examples and COMPARISON.md for roadmap coverage.

### Fixes and validation

- Removed fixed track ordering in both render paths and avoided duplicate sound from separated video. Fixed a segment boundary failure with more than ten simultaneous layers and corrected the stale version label. Fixed a track dialog initialization error caught during the debug build.
- Tested the isolated Windows x64 release using the sequence, precision, integration and motion suites. Checks cover rejected edits and stale revisions, undo, save/reopen, linked edits, source routing, muted audio, layer order, an eleven-track export, preview comparisons, tracking, keyframes, transitions, local captions and silence cuts. The debug UI check also exercised Source and Tracks.

### Compatibility and limits

- Save a copy before upgrading. Schemas 1–3 open with the default track layout. New saves use schema 4 and require v0.4 or later.
- Source and Program share the viewer. Marks and patch choices belong to the open source session. Links support one aligned video and audio pair. Unlink keeps the sound on its own track. Markers remain at fixed timeline positions.
- One title track plus up to 64 combined video and audio tracks at 30 fps. The practical number of simultaneous layers depends on media size, decoder resources and FFmpeg command length. Overlap and source-bound errors reject the edit.
- This GitHub release contains source. Use `./bootstrap.ps1` on Windows to build locally. Keep the unsigned executable with its MediaTools and Example folders.

## v0.3.0 • Precision editing

- Added Edit (Ctrl+J), signed roll, slip, slide, ripple trims, rate stretch, insert, overwrite, lift and extract. Ctrl+M places a marker, Up/Down jump between cuts and Shift+Up/Down jump between markers.
- Added frame_precision, exposed markers in frame_status and upgraded projects to schema 3. Save a new copy before upgrading old projects.
- Tested the published Windows build over MCP with tests/precision.py. Verified new edit operations, duration changes, undo, marker save/reopen/removal and Adrift preview.
- Known limits include single-track edits, fixed timeline markers and no source monitor. Stretch needs room on its track. Insufficient source handles and overlaps are rejected. Still fixed at 30 fps and five tracks. Full Premiere parity remains open.

## v0.2.0 • Motion

- Added curves, 26 parameters, tracking, 14 transitions, looks, frame_motion_info, frame_motion and frame_track. Schema 2 reads schema 1.
- Motion and original integration suites passed on Windows x64. Controlled balloon tracking stayed within one pixel at tracking resolution. Real subjects can drift or disappear. Inspect every privacy blur. Tracking paths require regeneration after reframing.
- Effects use CPU compositing. Hardware encoding does not remove the cost of filtering.

## v0.1.0 • First editor

- Added the WPF timeline, shared MCP engine, FFmpeg playback and export, local Whisper captions, project recovery and sample generator.
- Fixed duplicate startup handling, unreadable panel text, paused fade timing, and a black final slow-motion frame. Regression checks covered playback, 30 cuts, audio levels, frame comparisons, transcription and cancellation.
- Projects reference source files. Moving originals breaks those references. No dynamic track count, proxy manager or professional interchange.

## Release procedure

For every release update the README, this log and the comparison. Record commands run, test environment, failures, fixes, remaining issues and migration steps. Never include private media, absolute user paths, credentials or raw logs. Commit each coherent change, tag the release and push commits and tags to DSMohamed/FRAME. Verify the remote revision. Keep third-party licenses separate from the MIT grant.
