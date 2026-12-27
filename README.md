# FRAME • Video Studio 0.8.2

[Release history](CHANGELOG.md) · [Feature comparison](COMPARISON.md) · [MPL 2.0](LICENSE) · [Licensing and dependencies](LICENSING.md)

![Afterglow in FRAME with Source and Program open side by side](docs/dual-monitors.png)

[Roadmap](ROADMAP.md) · [Feature matrix](FEATURE_MATRIX.md) · [MCP coverage](MCP_COVERAGE.md) · [Performance](PERFORMANCE.md)

## v0.8.2 installation and licensing

Original FRAME code is licensed under Mozilla Public License 2.0 starting with v0.6.0. Releases through v0.5.0 retain their MIT terms. See [LICENSING.md](LICENSING.md) for the source link, legacy notices, examples, third-party terms and distribution process.

GitHub releases contain source. Build on Windows x64 with Visual Studio C++ tools, the Windows SDK and PowerShell. Run `./bootstrap.ps1` in a fresh checkout to prepare dependencies, install FFmpeg in your Windows profile and build the editor. The executable is under `outputs/v0.8.2`. New saves use schema 7. Keep backups before editing older projects.

FFmpeg and ffprobe run as external tools. For an existing v0.8.2 build copied to a new Windows account, run `./Install-FFmpeg.ps1` from its folder once. Use `./Install-FFmpeg.ps1 -VerifyOnly` to check files and vendor notices offline. Neither FRAME nor its MCP server downloads media tools on launch. Older application folders and their bundled tools remain independent.

In the desktop app, press **F1** and select **Licenses and source**. MCP clients can call `frame_licenses` even before the desktop app opens.

## Recovery after interruption

Unsaved project changes are written beside the executable under `Studio/Recovery.frame`. The preceding version is kept as `Studio/Recovery.previous.frame`. After an unexpected exit, open the same build. FRAME restores the current valid snapshot or falls back to the previous one and opens the project as unsaved. Use **Save as** and check the last edit, especially if the previous snapshot was used. Unreadable files are moved to `Studio/Projects/Recovery-*.frame` for inspection when possible. If that move fails, autosave is blocked to protect the unreadable file. Save a separate copy before closing.

A save or a clean discard clears both snapshots. Recovery restores project data, including the active nested timeline. It does not recover media files, the undo stack, playback position or running jobs. Keep independent backups. MCP clients can inspect `frame_status.recovery` for `source` (none, current or previous), `current`, `previous`, `blocked` and `error`.

## Media management and multicam

### Bins and offline media

Open **All media** above the bin to filter filenames, see unfiled or offline items, and manage named bins. Right-click a card to move it or remove it from the project. New imports go into the selected bin. Choose a parent when creating a bin or use **Edit → Move bin and contents**. Bins can be 16 levels deep. Each asset belongs to one bin or is unfiled. Selecting a parent includes all descendants. Names must be unique among siblings. Deleting a bin promotes its children and assets to its parent. Resolve sibling name collisions first. These actions never move or delete the source files.

Missing files appear as **Offline**. Right-click a card and choose **Relink original** to replace its file, or choose **Relink offline media in a folder** to match filenames directly inside one directory. **Include subfolders** searches up to 32 levels, skipping reparse points. Duplicate matches abort the whole relink. FRAME rejects ambiguous names, media type changes, lost required audio and replacements too short for the edits. Valid matches commit together. Unmatched items stay offline. Relinking keeps IDs, cuts, keyframes and camera references, and detaches stale proxies. Check the picture and rerun tracking where needed. A matching name and duration cannot guarantee the same content.

### Proxies

Right-click an online video and choose a 640, 960 or 1280 pixel maximum long edge, or attach a local proxy. Generated H.264 MP4 files live under **Studio/Proxies**. FRAME checks duration, image shape and required audio. Apply a bin filter and reopen the menu to generate missing 960-pixel proxies for up to 256 visible online videos. One batch runs at a time in selection order. You can edit and move assets between bins while encoding. The batch attaches together in one undo step. Opening another project cancels it. Removing or replacing a target prevents attachment. The bin menu shows progress and cancellation. If a batch fails or is cancelled, repair the source and reopen **Media bins → Retry**. This restarts the entire batch with the same IDs and size. A new batch or project replaces the retry information. No retry queue survives an app restart. Undo and detach leave files on disk. Back up media and proxies separately from the project.

Switch between proxy and original previews in the bin menu. Missing proxies fall back to the original. An attached proxy can keep a shot visible when its original goes offline. Without either file, FRAME skips that layer and keeps its time slot. **Export always uses originals** and stops if an audible or visible source is unavailable. Thumbnails, speech and tracking require original media. Check a proxy against its original before relying on its sync.

### Nested sequences

Under **Sequences → Nest timeline clips**, select clips and a destination video track. Linked partners follow automatically. The new teal clip spans the selection, including gaps. Open it in the Inspector to edit the child with normal tools. **Sequences → Parent timeline** goes back one level. Saving inside a child preserves the return path. Preview and export use the open timeline.

- Place the same child at another playhead position through **Sequences**. Edits inside it update every placement. Move, trim, duplicate, split or delete individual placements independently.
- Use **Unpack this instance** to put a copy of the visible range back on its original tracks. Make room first. Remove unused child definitions separately.
- Nest placements inside other sequences up to eight levels. FRAME rejects cycles and more than 20,000 expanded clip references. Each child has its own clips and markers. Tracks, mute state, sync locks, assets and sequence settings are shared. Child layers composite transparently at the placement's position in the layer order. Apply motion, effects and speed to clips inside the child. Trimming across a child entrance drops its incoming transition and fade. Resize a child before extending beyond its duration. Existing instances keep their lengths.

### Multicam

Choose **Sequences → Create multicam**. Pick 2–8 videos in import order. Enter how many source frames to skip on each camera to reach a common event. Use sequence frames, including for mixed-rate footage. Choose a master audio angle, or 0 for silence. FRAME starts on camera 1 and uses the shortest remaining duration. The audio is an independent continuous clip, so move it separately or nest it with the picture.

Select a camera segment and click **Multicam** in the Inspector for synchronized stills. Click an angle to cut at the playhead or check **Replace the whole segment** to change an existing shot. **1–8** cut directly on the selected segment. Outside the grid, keyboard cuts restart playback. **Flatten** retains the chosen picture and removes the other angle choices on that segment. Choose **Play live grid** for moving tiles and Program audio. The grid targets 12 updates per second with 240 × 136 tiles, follows the Program clock and skips late frames. While the grid is playing, cutting at the displayed tile time keeps the camera decoder, Program clock and audio running. The background monitor follows the selected raw camera tile after a cut. Close the grid to see the full composite. An explicit cut at a different frame ends the grid. Pause for stills or close to return to the timeline. A live session ends at the selected segment boundary.

For automatic alignment, check the original videos and choose **Sync checked cameras by audio**. Review the returned skips before creating the edit. FRAME compares the first 30 seconds against camera 1 within ±10 seconds, using at least one second and half the shorter analysis window as overlap. It rounds offsets to sequence frames. Silence, repetitive sound, different mixes or long delays can prevent a reliable match. Use manual offsets in that case. Sync does not correct clock drift.

For shoots with at least 20 seconds of common footage, use **Check drift over 20+ seconds** after setting offsets. The editor compares each camera with camera 1 in the first and last ten seconds of the shared range. A positive change means the event appears later in that camera by the reported amount at the end. A constant offset can produce zero change even if the cameras start out of sync. The check measures the change in delay and leaves timing untouched. Weak or repetitive audio can prevent a reading.

![Three synchronized camera views and an edited timeline](docs/multicam.png)

## Playback engine

Open **Engine** in the bottom bar. Automatic uses the native C++ Direct3D 11 compositor for motion projects when supported. The dialog shows the adapter, frame cache usage and playback statistics. Choose **CPU** for the OpenCV reference renderer. **GPU** requires a working hardware device. Basic timelines without visual keys, effects or transitions keep the FFmpeg path. NVENC and CPU x264 are separate export encoder choices.

- Play normally to fill the cache, or choose **Cache next 2 s** at the playhead before reviewing a difficult passage. The cache starts at 256 MiB. Use 0 to disable it. Clear releases cached frames. Applying settings also clears the cache.
- Read-ahead defaults to eight frames. Increase it for short rendering stalls. Lower it to reduce the memory held outside the cache. A longer queue cannot compensate for sustained rendering below the sequence rate.
- Settings and cached frames last for this session. A new project or an open clears cached frames. Edits select a new snapshot, so Undo can reuse frames. Exports render from the project at full output resolution. FRAME may clear cached frames before export when system memory is tight.
- Keep **FrameRender.dll** beside **FRAME.exe**. If initialization or a GPU call fails, FRAME reports the problem in Engine and falls back to CPU rendering. See [engine architecture and tests](ENGINE.md) for the exact split of GPU and CPU work.

## Sequence settings and dual monitors

Click the ratio button in **Program** or open **Sequence settings** in the inspector with no clip selected. Pick 24, 25, 30, 48, 50 or 60 fps. Select 16:9, 9:16, 1:1 or 4:5 and a short edge of 720, 1080 or 2160 pixels. The dialog shows the resulting dimensions. These settings travel with the project. Export starts at the sequence size and always uses its frame rate. A different size in Export affects that render alone. Playback continues to use smaller previews.

With video open in **Source**, choose **Match Source** to preview the closest supported rate, aspect ratio and size. Check the result before applying. Matching uses average frame rate and rotation-adjusted dimensions. A 29.97 fps file selects 30 fps. FRAME uses constant whole-number rates and non-drop timecode. It does not preserve fractional or variable source cadence exactly.

Changing rate on an edited sequence keeps source in-points in seconds. FRAME rounds cut boundaries, markers, fades, active transitions, animation keys and playheads to the new grid. The change is one undo step. FRAME rejects settings that would erase clips, merge markers or keys on the same property, exceed the transition limit or invalidate a trim. Undo restores the previous project snapshot. Monitor positions and source marks are session state and may round on each conversion.

Double-click a video in Media to view the original on the left and your edit on the right. The orange border indicates keyboard focus. Click a monitor or press **Tab** to switch. Each has a scrubber and its own playhead. Only one plays at a time. **Solo** expands Source. Switch to Program without losing marks, then use **Source** and **Dual** to restore the split. **Esc** closes Source. In narrow windows, hover over the Source clock for full In and Out timecodes.

## Source and sequence editing

1. Double-click a bin asset to open **Source** in the viewer. The timeline keeps its own playhead. Scrub the source, step with the arrows or use Space. Press **I** and **O** to mark the first and last frames to keep. Both endpoints count. Clear resets to the whole clip.
2. Choose **Both**, **Video** or **Audio** and the destination tracks. Both creates a linked picture and sound pair. Choose the destination time on the timeline. Press **comma** to insert or **period** to overwrite. The sequence playhead advances to the first frame after the edit. Click **Program** to focus timeline playback. Source marks and routing last until you close or replace the source.
3. Select either linked clip to highlight both. Move, trim, slip, stretch, split, duplicate or delete the pair together. Video effects and audio volume remain independent. The Clip inspector offers **Separate audio** for a video with embedded sound. **Unlink** leaves audio on its own track. To link two existing clips, align their starts and lengths and choose **Link aligned A/V**. The audio clip becomes the sole soundtrack for the pair.
4. Choose **Tracks** to add, name, reorder, disable or remove empty tracks. The top video track covers the tracks below it. IDs stay with the track when reordered. Hover over the track ID for its name. Shift+wheel scrolls vertically. The title track stays on top. Keep at least one video and one audio track.
5. Click **Sync** beside any track to include it in time changes. Sync locks start off. Insert splits crossing clips and moves later material right. Extract, ripple delete and silence trimming remove the corresponding time, including material inside the interval on sync-locked tracks. Ripple trims also affect locked tracks. Overwrite and lift leave unrelated tracks alone. Linked partners follow even when their Sync toggle is off. Use Undo to reverse the whole edit.

## Precision edits

Open **Edit** on the timeline toolbar or press **Ctrl+J**. Pick a tool from the top menu. Offsets are signed frame counts. Roll changes the shared cut, slide moves the middle clip and adjusts both neighbors, slip changes only the source in-point, and ripple changes the selected clip’s end and shifts later clips on its track. Stretch preserves source duration by changing speed. Insert makes room, overwrite replaces the destination range, lift leaves a gap and extract closes it. The target, its linked clips and any applicable sync locks determine which tracks change. Existing media bounds and overlap checks apply.

**Ctrl+M** adds a marker. Use Edit to name or remove one. Up and Down jump between cuts. Shift+Up and Shift+Down jump between markers. Markers are fixed in timeline time. Save older projects as new copies. FRAME 0.8.2 reads schemas 1–7 and saves schema 7. Schemas 1–4 open at 30 fps with a 1080-pixel short edge. Each of schemas 5 and 6 retains its sequence settings. FRAME 0.8.1 also reads schema 7. Versions through 0.8.0 cannot open schema 7 saves.

MCP exposes these edits through **frame_precision**. Use frame_status to read project.markers, frame_transport to seek and frame_history to undo. All v0.2 tools remain available.

Windows x64 desktop editor and local MCP server. Open **FRAME.exe** in its current folder. Keep **FrameRender.dll**, **MediaTools** and **Example** beside it. The app needs write access to this folder to store projects, renders and recovery data.

## Motion and examples

Press **Space** to play *Adrift*. Select the first V1 clip, then **Motion** or **K** to see the animated scale. The gold diamonds on a clip mark its keyframes. The second shot uses an automatic track of the balloon to animate the Aurora title. Select that title and choose **Position X** or **Position Y** to inspect the result. Choose the third V1 clip and open **Transitions** to see the incoming iris. Both example projects can be reopened with **F1**.

### Keyframes

1. Choose a clip and press **K**. Pick a property at the top of the Motion tab.
2. Scrub to a frame inside the clip. Adjust the value and click **Add key**. Move to another frame and repeat. Double-click inside the graph to create a key at that exact position. Drag existing dots to adjust time and value.
3. Choose the easing on the starting key of a segment. Linear, smooth, ease in, ease out, hold and custom cubic Bézier curves are available. Bézier handles use normalized time and progress. The graph shows the resulting curve.
4. Use the diamond arrows to visit the next and previous keys. Delete a single key or clear a property. The first and last keys hold outside their range. Keyed values override static clip settings. Trimming and splitting retain out-of-range keys as anchors so the original curve continues across the cut.

**Effects** offers seven looks plus Clean. Combine warmth, contrast, sepia, invert, sharpening, blur, glow, vignette, grain, mosaic, shake, mirroring and a rectangular blur. Clean resets the static look. The Inspector reset button also removes animation and transitions from the clip. Undo restores it.

**Transitions** applies to the start of an incoming clip. Pick a style and use Apply timing to change duration and easing. The outgoing shot uses any available extra source footage and holds its last frame when the footage runs out. No timeline time is removed. On an empty cut the incoming shot transitions over the lower layer. Transitions affect the picture. Use the audio fades or gain keys for sound.

### Tracking

Select a clip on a video track, seek to the first tracking frame and click **Motion track** in the timeline toolbar. Draw a close box with a recognizable edge. Choose a blur, a new label or an existing title or video overlay, then choose a duration. Tracking starts at the current playhead if inside the clip. One pass can cover 2–1800 frames. For longer shots, run another pass on the next range. A new label needs a free section of the title track. Following an existing layer replaces its X and Y keys within the tracked interval.

Tracking uses local OpenCV template matching, with bounded scale changes. It works best on high-contrast subjects that stay visible. Rapid movement, similar-looking objects, scene changes and occlusion can cause drift or a partial result. Review the entire range, especially before using blur for privacy. Correct positions in Motion. A tracked path is baked into editable keys, so rerun it after changing the footage, timing, framing or aspect ratio. The tracking view isolates the chosen clip from other layers and transitions.

## First edit

1. Open the simpler *Afterglow* project with **F1 → Afterglow** to practice on the original landscapes and music.
2. Press **Ctrl+N** for a blank project. Use **Ctrl+I** or drop files into the media bin. Double-click for Source or use **+** to append the full asset. Drag media from the bin to position it on a specific track.
3. Use **V1** for the main edit, **V2** for overlays, **T** for titles and captions, and **A1/A2** for audio. Appended videos keep their embedded sound. A video with audio can also be dragged from the bin onto an audio track to use just its sound.
4. Select a clip, scrub the ruler and press **S** to split. Drag the center to move it or either edge to trim. Overlaps on the same track are rejected. Hold **Alt** while dragging to ignore snapping.
5. In **Inspector**, adjust scale, position, color, volume, speed or fades. Click a number to type an exact value and press **Enter**. Use **Edit in-point and duration** for precise timing in seconds. Leave extra space after a clip before slowing it down.
6. Use **T** to add a title at the playhead. Select it to change the words, font, color, size, background or placement. Click **Apply text** after typing.
7. Choose the aspect ratio above the preview. Landscape, portrait, square and 4∶5 are supported. Clips fit inside the canvas by default. Increase Scale to fill it.
8. Save with **Ctrl+S**. A project stores references to original files. Keep source media at the same paths. The app keeps two generations of unsaved edits and one session of undo history.
9. Use **Ctrl+E** to render an MP4 with H.264 video and stereo AAC audio. NVIDIA NVENC uses your graphics card. CPU x264 is available as a fallback. Click the progress button to cancel.

## Speech

Select a clip with sound and click **Speech**. For automatic captions choose a language code such as `en` or `ar`, or use `auto`. FRAME runs multilingual Whisper base locally on the CPU. Keep the timeline unchanged until it finishes. Leave room on T for the new titles. Review wording and timing before export, especially for short, noisy or multilingual recordings. Captions are burned into the picture.

**Remove silence** shortens the selected clip and moves later clips on the same track. It keeps about 0.1 seconds on either side of each cut. Linked clips and sync-locked tracks follow each cut. Check Sync before trimming. Ctrl+Z undoes the entire operation.

## Keyboard

| Key | Action |
| --- | --- |
| Space, F, M | Play or pause, enlarge preview, mute preview |
| Left / Right, Shift + arrow | Step a frame or a second |
| Home / End | Start or end |
| Ctrl + wheel, wheel, `\` | Zoom, scroll, fit timeline |
| S, T, N | Split, add title, toggle snapping |
| Delete, Shift+Delete | Delete, ripple delete with links and sync locks |
| Ctrl+D | Duplicate selected clip or pair at the end |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+N / O / S | New, open, save |
| Ctrl+Shift+S | Save a copy |
| Ctrl+I / Ctrl+E | Import, export |
| K | Motion curves on selected clip |
| F1 | Shortcuts and example |

Click the eye or audio symbol beside a track to disable that track for both playback and export. The speaker below Program affects playback only.

## Codex and MCP

The stdio server is built into the executable. It connects to the desktop app via a Windows named pipe for the current account. It does not start a web server. The server can read local media that a client requests, return frames and transcripts, modify the open timeline and create files. Use it with trusted clients. Speech processing and rendering are local. When using an AI client, any preview images, paths or transcript text requested by that client can be sent to the client's model.

For this installation the executable is `E:\FRAME\outputs\v0.8.2\FRAME.exe`. If registering it on another machine, change the path as needed.

```powershell
codex mcp add frame -- "E:\FRAME\outputs\v0.8.2\FRAME.exe" --mcp
codex mcp get frame
```

Open a new Codex session after registering the server. If tools are missing, restart the client. To disconnect, run `codex mcp remove frame`. If the client cannot launch Windows apps, open FRAME.exe manually before using the tools.

Try asking Codex to “Use FRAME to inspect my current timeline. Show me frames at the start, middle and end. Wait for my feedback before making edits.”

| Tool | Purpose |
| --- | --- |
| frame_licenses | Report the project license, source link and external FFmpeg setup before launch |
| frame_launch | Open or focus the editor |
| frame_status | Get project, revision, media, clips, selection, playhead and export state |
| frame_project | Create, open, save a new copy or open the example |
| frame_import | Probe local media and optionally append it |
| frame_bins | Organize and filter the media library |
| frame_relink | Inspect offline assets, replace a file or match a folder |
| frame_proxy | Generate, retry, attach, detach or toggle proxies and inspect or cancel a job |
| frame_nest | Create, edit, place, resize and unpack child timelines |
| frame_multicam | Sync, measure drift, group cameras, monitor live or preview angles, cut, switch and flatten |
| frame_engine | Inspect GPU, cache and playback counters, configure rendering, warm a playback range, cancel warming or clear the cache |
| frame_sequence | Inspect settings, change frame rate, ratio and default export size or match a video |
| frame_monitors | Switch layout and focus or request Source and Program PNGs together |
| frame_source | Open, play, pause, seek, mark, patch and place source ranges |
| frame_tracks | List, add, rename, reorder, mute, sync and remove empty tracks |
| frame_link | Separate embedded sound, link or unlink aligned clips |
| frame_precision | Markers, roll, slip, slide, ripple, stretch and range edits |
| frame_edit | Apply up to 150 operations as one undoable change |
| frame_motion_info | Inspect all 26 parameter ranges, available easing modes, looks, transitions, keys and sampled values |
| frame_motion | Set, move or delete keyframes, apply and reset effects, looks and transitions as one undo step |
| frame_track | Preview, start, poll, cancel or apply a tracking pass |
| frame_history | Undo or redo |
| frame_preview | Request up to six rendered PNGs from a project or visual asset |
| frame_transport | Select, seek, play, pause |
| frame_speech | Transcribe, create captions, locate silence or trim pauses. Poll status for results |
| frame_export | Start a background render of a snapshot |
| frame_cancel_export | Cancel the active render |

### Engine control over MCP

Use `frame_engine` with the arguments below. Read `frame_status.revision` before making changes. Session configuration leaves the timeline and its undo history intact.

| Purpose | Arguments |
| --- | --- |
| Check renderer, active project route and performance | `{"action":"status"}` |
| Set automatic rendering and preview memory | `{"action":"configure","mode":"auto","cacheMB":256,"readAhead":8}` |
| Cache 90 frames (three seconds at 30 fps) | `{"action":"warm","startFrame":105,"lengthFrames":90}` |
| Stop the warm job | `{"action":"cancel"}` |
| Evict cached frames | `{"action":"clear"}` |

Use `auto`, `cpu` or `gpu`, 0–1024 MiB and 1–24 read-ahead frames. Warm accepts 1–240 frames within the timeline and cache budget. Poll `warm.state` for completion. Then call `frame_transport` with `{"action":"play","startFrame":105}`. Check `playback.presented`, `playback.skipped` and `renderer.cache.rawHits` in `frame_engine` status. The same report is available in `frame_status.engine`.

### MCP sequence example

Call `frame_launch` then `frame_status`. Read `project.tracks` in display order, `trackNames`, `syncLocks`, clip `link` IDs and `videoOnly`. Use the latest `revision` on each project change. Substitute an imported audiovisual asset ID and the track ID returned by add. The example starts with the default tracks.

| Tool | Arguments |
| --- | --- |
| frame_tracks | `{"action":"add","kind":"audio","name":"Dialogue"}` |
| frame_tracks | `{"action":"sync","track":"T","enabled":true}` |
| frame_source | `{"action":"open","assetId":"ASSET_ID"}` |
| frame_source | `{"action":"patch","mode":"both","videoTrack":"V1","audioTrack":"A3","inFrame":15,"outFrame":44}` |
| frame_source | `{"action":"insert","assetId":"ASSET_ID","startFrame":0}` |
| frame_edit | `{"operations":[{"op":"duplicate","clipId":"VIDEO_CLIP_ID"}]}` |
| frame_link | `{"action":"unlink","clipId":"VIDEO_CLIP_ID"}` |
| frame_link | `{"action":"link","clipId":"VIDEO_CLIP_ID","otherClipId":"AUDIO_CLIP_ID"}` |

The insert returns both clip IDs and places 30 frames. Use `seek` with `frame`, then `markIn` or `markOut` for interactive marks. The other source actions are `status`, `play`, `pause`, `clear`, `overwrite` and `close`. Use `frame_preview` with `assetId` and `frames` for source PNGs. Monitor changes live outside undo history. Check `frame_status.source` or supply explicit marks, routes and asset ID before placement. Send `frame_link` action `separate` with `clipId` and an empty destination range on `audioTrack` for appended video. Set `frame_tracks` action to `list`, `add`, `rename`, `up`, `down`, `mute`, `sync` or `remove`. Use `track` for existing IDs and `enabled` for switches.

Call **frame_motion_info** to discover parameter names and limits. **frame_motion** accepts up to 1,000 operations. Keyframe times are relative to the clip start. Transition lengths are 1–300 frames and are capped to the incoming clip length during rendering. Gain supports 40 keys per clip, evaluated in 10 ms audio blocks with nonlinear segments approximated by eight linear steps.

Replace each clip ID with one from **frame_status**. The following example expects a video at least 61 frames long.

```json
{"operations":[
  {"op":"key","clipId":"VIDEO_ID","property":"zoom","frame":0,"value":1,"ease":"bezier","x1":0.25,"y1":0,"x2":0.5,"y2":1},
  {"op":"key","clipId":"VIDEO_ID","property":"zoom","frame":60,"value":1.3},
  {"op":"effect","clipId":"VIDEO_ID","property":"vignette","value":0.35},
  {"op":"transition","clipId":"VIDEO_ID","style":"dissolve","lengthFrames":15,"ease":"smooth"}
]}
```

For tracking, use **frame_track** with action `reference` for the exact isolated canvas. Then use `start` with clipId, absolute timeline startFrame, lengthFrames, mode and a box with normalized left, top, width and height. Poll `status` with includePoints set to true for center coordinates. The `analyze` mode lets you review the path before calling `apply` with mode `blur`, `label` or `follow`. Supply targetClipId for follow. A project change invalidates unapplied tracking results. **frame_project** supports `showcase` for Adrift and `example` for Afterglow.

### Media and assembly commands

Use `frame_status` to read `revision`, `library`, `proxyJob` and `project.editingNest`. Use current IDs and send the latest revision on changes. The rows are individual examples. Run media commands after importing, and create multicam on free tracks. Frame offsets count from each source's beginning. Camera numbers start at 1.

| Tool | Example arguments |
| --- | --- |
| `frame_bins` | `{"action":"create","name":"Interviews"}` |
| `frame_bins` | `{"action":"create","name":"Day 1","parentId":"bin1"}` |
| `frame_bins` | `{"action":"reparent","binId":"bin2","parentId":"bin3"}` |
| `frame_bins` | `{"action":"move","assetIds":["a","b"],"binId":"bin1"}` |
| `frame_bins` | `{"action":"select","binId":"offline"}` |
| `frame_relink` | `{"action":"folder","path":"D:/Footage","recursive":true}` |
| `frame_relink` | `{"action":"replace","assetId":"a","path":"D:/Footage/A.mp4"}` |
| `frame_proxy` | `{"action":"generate","assetId":"a","maxEdge":960}` |
| `frame_proxy` | `{"action":"generate","assetIds":["a","b"],"maxEdge":640}` |
| `frame_proxy` | `{"action":"status"}` |
| `frame_proxy` | `{"action":"retry"}` |
| `frame_multicam` | `{"action":"drift","angles":[{"assetId":"a"},{"assetId":"b","offsetFrames":5}]}` |
| `frame_proxy` | `{"action":"enable","enabled":true}` |
| `frame_multicam` | `{"action":"sync","angles":[{"assetId":"a"},{"assetId":"b"}]}` |
| `frame_multicam` | `{"action":"create","angles":[{"assetId":"a"},{"assetId":"b","offsetFrames":8}],"angle":1,"audioAngle":1,"track":"V1","audioTrack":"A1","startFrame":0,"lengthFrames":120}` |
| `frame_multicam` | `{"action":"live","clipId":"segment1","startFrame":0}` |
| `frame_multicam` | `{"action":"liveStatus"}` |
| `frame_multicam` | `{"action":"liveFrame"}` |
| `frame_multicam` | `{"action":"stop"}` |
| `frame_multicam` | `{"action":"preview","clipId":"segment1","startFrame":48}` |
| `frame_multicam` | `{"action":"cut","clipId":"segment1","angle":2,"startFrame":48}` |
| `frame_nest` | `{"action":"create","name":"Interview","clipIds":["segment1","segment2","sound"],"track":"V1"}` |
| `frame_nest` | `{"action":"open","nestId":"child1"}` |
| `frame_nest` | `{"action":"close"}` |
| `frame_nest` | `{"action":"place","nestId":"child1","startFrame":180,"track":"V2"}` |

- `frame_bins` also accepts list, rename and delete. Select uses optional search and a bin ID, loose, offline or no filter. Omit binId on move to unfile. Omit parentId on reparent to move to the root. `frame_relink` status lists online and proxy availability.
- Poll `frame_proxy` until job.state is complete, cancelled or error. Retry takes no target or size arguments. Check job.canRetry first. The job includes maxEdge, queue, prepared count, current assetId and overall progress. Cancel stops the batch. Attach takes assetId and path. Detach takes assetId. The job describes the last generation. Check report.assets for current routing.
- `frame_multicam` list returns segment IDs. Sync returns angles and scores without editing. Pass the returned angles to create or drift. Drift returns reference and readings with assetId, startMs, endMs, changeMs and score. A change is measured relative to camera 1 after offsets. Live opens the desktop grid. Poll liveStatus until presented is positive, then request liveFrame for the labelled time and a PNG mosaic. LiveStatus reports the selected angle, cuts, presented and skipped grid frames. Cut without startFrame uses the displayed frame. Refresh the segment ID and revision after every cut. Stop closes the grid and pauses playback. Close it before unrelated edits. Preview returns labeled PNGs. Cut returns the right segment ID. Switch takes clipId and angle. Flatten takes clipId.
- `frame_nest` list returns child IDs and placements. Rename and resize take nestId with name or lengthFrames. Unpack takes clipId. Remove takes an unused nestId. During child edits project.clips is the active child, project.parent holds the main timeline, project.nestPath lists earlier child IDs, and the child's stored slot holds the outer markers until close.

### Sequence and monitor commands

The server exposes 27 tools. Call `frame_launch` and `frame_status` first. Read `fps`, `sequence`, `source` and `monitors`. Each row below gives the arguments for one call. Replace example IDs and revisions with current values.

| Tool | Example arguments |
| --- | --- |
| `frame_project` | `{"action":"new","name":"Portrait","fps":25,"ratio":"9:16","shortEdge":1080}` |
| `frame_sequence` | `{"action":"status"}` |
| `frame_sequence` | `{"action":"set","fps":60,"shortEdge":720,"ratio":"16:9","revision":4}` |
| `frame_sequence` | `{"action":"match","assetId":"video1","revision":5}` |
| `frame_source` | `{"action":"open","assetId":"video1"}` |
| `frame_monitors` | `{"action":"set","layout":"dual","focus":"program"}` |
| `frame_transport` | `{"action":"seek","startFrame":12}` |
| `frame_source` | `{"action":"seek","frame":24}` |
| `frame_monitors` | `{"action":"compare"}` |

After creating a project, import video before matching. Add a timeline clip before comparing. Sequence status includes supported presets, dimensions, timecode and audio samples per frame. Omitted fields in `set` retain their values. Refresh the revision and frame numbers after a change. `frame_export.height` optionally overrides the short edge.

Monitor `status` returns layout, focus, visibility and playheads. Set `layout` to `dual` or `single` and `focus` to `source` or `program`. Compare returns labeled Source and Program PNGs from a single snapshot of both heads without seeking. It requires a visual source and a nonempty sequence. At the sequence end it returns the last picture. Monitor state is independent of the project revision.

Use integer frames at the sequence rate for timeline positions and lengths. The sourceSeconds field uses seconds. Source monitor marks use integer frames. Read the latest revision before editing. Example arguments for `frame_edit` on a blank timeline follow.

```json
{
  "operations": [
    {"op":"title","text":"First cut","startFrame":0,"lengthFrames":90,"size":104,"fadeOut":12}
  ]
}
```

MCP saves and exports use new names under **Studio/Projects** and **Studio/Exports**. The desktop app also offers a Windows save dialog. Unsaved work blocks project replacement over MCP. Preview and playback use reduced resolution. Full output uses the selected export dimensions. Very high-resolution media, many cuts, or heavily layered projects can slow live playback. Export requires free space for temporary segments. This version uses one title track and up to 64 combined video and audio tracks, a selectable constant frame rate and SDR MP4 export.

## Build and tests

Building the renderer requires Visual Studio C++ x64 build tools and a Windows SDK with FXC. Source and scripts live in the project root. From the project root, run `./build.ps1` for the debug build and `./build.ps1 -Publish` to refresh the portable release with the editor and MCP server closed. The local SDK is in tools/dotnet. On a clean checkout, `./bootstrap.ps1` downloads pinned dependencies, restores NuGet packages and generates the sample media. Use a fresh disposable test folder under work. The tests drive the desktop over stdio and save test projects and renders. Keep them separate from your editing session.

```powershell
Copy-Item outputs/v0.8.2 work/qa082 -Recurse
python tests/licensing.py qa082
python tests/library.py qa082
python tests/stability.py qa082
python tests/engine.py qa082
python tests/sequence.py qa082
python tests/precision.py qa082
python tests/integration.py qa082
python tests/motion.py qa082
```

The stability suite creates another disposable copy in work, forces two exits of that test desktop and uses only generated media. It never targets the installed editor.

Use `python tests/benchmark.py qa082` for the Adrift preview and 1080p/4K NVENC export benchmark on compatible NVIDIA hardware. The optional speech checks require a prepared work/voice.wav fixture. The debug-only `--ui-test` uses the sample projects and writes captures to Studio/tests under the debug build. Run it in an isolated build.

## Components

The Windows build includes FRAME, its native renderer, the .NET runtime, OpenCvSharp, NAudio and local speech tools. The external FFmpeg package keeps its own license and build notes in the user profile. See [licensing and distribution](LICENSING.md) for the full inventory and installation checks. Local builds are unsigned.

