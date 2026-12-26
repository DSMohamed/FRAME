# FRAME • Video Studio 0.3

[Release history](CHANGELOG.md) · [Feature comparison](COMPARISON.md) · [MIT license](LICENSE)

Open **Edit** on the timeline toolbar or press **Ctrl+J**. Pick a tool from the top menu. Offsets are signed frame counts. Roll changes the shared cut, slide moves the middle clip and adjusts both neighbors, slip changes only the source in-point, and ripple changes the selected clip’s end and shifts later clips on its track. Stretch preserves source duration by changing speed. Insert makes room, overwrite replaces the destination range, lift leaves a gap and extract closes it. All affect a single track. Existing media bounds and overlap checks apply.

**Ctrl+M** adds a marker. Use Edit to name or remove one. Up and Down jump between cuts. Shift+Up and Shift+Down jump between markers. Markers are fixed in timeline time. Save older projects as new copies. Version 0.3 reads v1 and v2 project schemas and writes v3.

MCP exposes these edits through **frame_precision**. Use frame_status to read project.markers, frame_transport to seek and frame_history to undo. All v0.2 tools remain available.

Windows x64 desktop editor and local MCP server. Open **FRAME.exe** in its current folder. Keep **MediaTools** and **Example** beside it. The app needs write access to this folder to store projects, renders and recovery data.

## Try the new tools

Press **Space** to play *Adrift*. Select the first V1 clip, then **Motion** or **K** to see the animated scale. The gold diamonds on a clip mark its keyframes. The second shot uses an automatic track of the balloon to animate the Aurora title. Select that title and choose **Position X** or **Position Y** to inspect the result. Choose the third V1 clip and open **Transitions** to see the incoming iris. Both example projects can be reopened with **F1**.

Version 0.2 reads 0.1 projects. Use **Save as** on older projects to keep a copy that still opens in v0.1. A project saved by 0.2 includes the new format.

### Keyframes

1. Choose a clip and press **K**. Pick a property at the top of the Motion tab.
2. Scrub to a frame inside the clip. Adjust the value and click **Add key**. Move to another frame and repeat. Double-click inside the graph to create a key at that exact position. Drag existing dots to adjust time and value.
3. Choose the easing on the starting key of a segment. Linear, smooth, ease in, ease out, hold and custom cubic Bézier curves are available. Bézier handles use normalized time and progress. The graph shows the resulting curve.
4. Use the diamond arrows to visit the next and previous keys. Delete a single key or clear a property. The first and last keys hold outside their range. Keyed values override static clip settings. Trimming and splitting retain out-of-range keys as anchors so the original curve continues across the cut.

**Effects** offers seven looks plus Clean. Combine warmth, contrast, sepia, invert, sharpening, blur, glow, vignette, grain, mosaic, shake, mirroring and a rectangular blur. Clean resets the static look. The Inspector reset button also removes animation and transitions from the clip. Undo restores it.

**Transitions** applies to the start of an incoming clip. Pick a style and use Apply timing to change duration and easing. The outgoing shot uses any available extra source footage and holds its last frame when the footage runs out. No timeline time is removed. On an empty cut the incoming shot transitions over the lower layer. Transitions affect the picture. Use the audio fades or gain keys for sound.

### Tracking

Select a V1 or V2 video, seek to the first tracking frame and click **Track** in the timeline toolbar. Draw a close box with a recognizable edge. Choose a blur, a new label or an existing title or V2 overlay, then choose a duration. Tracking starts at the current playhead if inside the clip. One pass can cover 2–1800 frames. For longer shots, run another pass on the next range. A new label needs a free section of the title track. Following an existing layer replaces its X and Y keys within the tracked interval.

Tracking uses local OpenCV template matching, with bounded scale changes. It works best on high-contrast subjects that stay visible. Rapid movement, similar-looking objects, scene changes and occlusion can cause drift or a partial result. Review the entire range, especially before using blur for privacy. Correct positions in Motion. A tracked path is baked into editable keys, so rerun it after changing the footage, timing, framing or aspect ratio. The tracking view isolates the chosen clip from other layers and transitions.

## First edit

1. Open the simpler *Afterglow* project with **F1 → Afterglow** to practice on the original landscapes and music.
2. Press **Ctrl+N** for a blank project. Use **Ctrl+I** or drop files into the media bin. Double-click a file or use **+** to append it. Drag media from the bin to position it on a specific track.
3. Use **V1** for the main edit, **V2** for overlays, **T** for titles and captions, and **A1/A2** for audio. Video clips keep their sound. A video with audio can also be dragged from the bin onto an audio track to use just its sound.
4. Select a clip, scrub the ruler and press **S** to split. Drag the center to move it or either edge to trim. Overlaps on the same track are rejected. Hold **Alt** while dragging to ignore snapping.
5. In **Inspector**, adjust scale, position, color, volume, speed or fades. Click a number to type an exact value and press **Enter**. Use **Edit in-point and duration** for precise timing in seconds. Leave extra space after a clip before slowing it down.
6. Use **T** to add a title at the playhead. Select it to change the words, font, color, size, background or placement. Click **Apply text** after typing.
7. Choose the aspect ratio above the preview. Landscape, portrait, square and 4∶5 are supported. Clips fit inside the canvas by default. Increase Scale to fill it.
8. Save with **Ctrl+S**. A project stores references to original files. Keep source media at the same paths. The app keeps a recovery copy of unsaved changes and one session of undo history.
9. Use **Ctrl+E** to render an MP4 with H.264 video and stereo AAC audio. NVIDIA NVENC uses your graphics card. CPU x264 is available as a fallback. Click the progress button to cancel.

## Speech

Select a clip with sound and click **Speech**. For automatic captions choose a language code such as `en` or `ar`, or use `auto`. FRAME runs multilingual Whisper base locally on the CPU. Keep the timeline unchanged until it finishes. Leave room on T for the new titles. Review wording and timing before export, especially for short, noisy or multilingual recordings. Captions are burned into the picture.

**Remove silence** shortens the selected clip and moves later clips on the same track. It keeps about 0.1 seconds on either side of each cut. Other tracks stay in place, so remove pauses before adding captions or synchronized overlays. Ctrl+Z undoes the entire operation.

## Keyboard

| Key | Action |
| --- | --- |
| Space, F, M | Play or pause, enlarge preview, mute preview |
| Left / Right, Shift + arrow | Step a frame or a second |
| Home / End | Start or end |
| Ctrl + wheel, wheel, `\` | Zoom, scroll, fit timeline |
| S, T, N | Split, add title, toggle snapping |
| Delete, Shift+Delete | Delete, close the gap on that track |
| Ctrl+D | Duplicate selected clip at end of track |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+N / O / S | New, open, save |
| Ctrl+Shift+S | Save a copy |
| Ctrl+I / Ctrl+E | Import, export |
| K | Motion curves on selected clip |
| F1 | Shortcuts and example |

Click the eye or audio symbol beside a track to disable that track for both playback and export. The speaker below Preview affects playback only.

## Codex and MCP

The stdio server is built into the executable. It connects to the desktop app via a Windows named pipe for the current account. It does not start a web server. The server can read local media that a client requests, return frames and transcripts, modify the open timeline and create files. Use it with trusted clients. Speech processing and rendering are local. When using an AI client, any preview images, paths or transcript text requested by that client can be sent to the client's model.

For this installation the executable is `E:\FRAME\outputs\v0.3\FRAME.exe`. If registering it on another machine, change the path as needed.

```powershell
codex mcp add frame -- "E:\FRAME\outputs\v0.3\FRAME.exe" --mcp
codex mcp get frame
```

Open a new Codex session after registering the server. If tools are missing, restart the client. To disconnect, run `codex mcp remove frame`. If the client cannot launch Windows apps, open FRAME.exe manually before using the tools.

Try asking Codex to “Use FRAME to inspect my current timeline. Show me frames at the start, middle and end. Wait for my feedback before making edits.”

| Tool | Purpose |
| --- | --- |
| frame_launch | Open or focus the editor |
| frame_status | Get project, revision, media, clips, selection, playhead and export state |
| frame_project | Create, open, save a new copy or open the example |
| frame_import | Probe local media and optionally append it |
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

Use integer frames at 30 fps for timeline positions and lengths. Source in-points use seconds. Read the latest revision before editing. Example arguments for `frame_edit` on a blank timeline follow.

```json
{
  "operations": [
    {"op":"title","text":"First cut","startFrame":0,"lengthFrames":90,"size":104,"fadeOut":12}
  ]
}
```

MCP saves and exports use new names under **Studio/Projects** and **Studio/Exports**. The desktop app also offers a Windows save dialog. Unsaved work blocks project replacement over MCP. Preview and playback use reduced resolution. Full output uses the selected export dimensions. Very high-resolution media, many cuts, or heavily layered projects can slow live playback. Export requires free space for temporary segments. This version uses one title track, two visual tracks, two audio tracks, a fixed 30 fps timeline and SDR MP4 export.

## Build and tests

Source and scripts live in the E:\FRAME project root. From the project root, run `./build.ps1` for the debug build and `./build.ps1 -Publish` to refresh the portable release with the editor and MCP server closed. The local SDK is in tools/dotnet. On a clean checkout, `./bootstrap.ps1` downloads pinned dependencies, restores NuGet packages and generates the sample media. The tests in tests/integration.py and tests/motion.py exercise the stdio protocol and actual media output in a disposable copy under work. Do not point the tests at projects you are editing.

## Components

The Windows runtime, FFmpeg and whisper.cpp notices are in MediaTools. Media processing uses Gyan FFmpeg Essentials 9.0.2 as separate command-line programs. Speech uses ggml-org/whisper.cpp build b5907 and the multilingual ggml-base.bin model from ggerganov/whisper.cpp. Audio playback uses NAudio.Core and NAudio.WinMM 2.2.1. OpenCvSharp and OpenCV are included under Apache 2.0. See the included notices. Original FRAME code is MIT licensed. Dependencies retain their own licenses. Local builds are unsigned.

