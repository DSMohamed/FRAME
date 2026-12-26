# FRAME • Video Studio 0.1

Windows x64 desktop editor and local MCP server. Open **FRAME.exe** in its current folder. Keep **MediaTools** and **Example** beside it. The app needs write access to this folder to store projects, renders and recovery data.

## First edit

1. Press **Space** to preview *Afterglow*. The example includes original landscapes, music and two editable titles. Open it again with **F1 → Open Afterglow example**.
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
| F1 | Shortcuts and example |

Click the eye or audio symbol beside a track to disable that track for both playback and export. The speaker below Preview affects playback only.

## Codex and MCP

The stdio server is built into the executable. It connects to the desktop app via a Windows named pipe for the current account. It does not start a web server. The server can read local media that a client requests, return frames and transcripts, modify the open timeline and create files. Use it with trusted clients. Speech processing and rendering are local. When using an AI client, any preview images, paths or transcript text requested by that client can be sent to the client's model.

For this installation the executable is `E:\FRAME\outputs\FRAME.exe`. If registering it on another machine, change the path as needed.

```powershell
codex mcp add frame -- "E:\FRAME\outputs\FRAME.exe" --mcp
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
| frame_history | Undo or redo |
| frame_preview | Request up to six rendered PNGs from a project or visual asset |
| frame_transport | Select, seek, play, pause |
| frame_speech | Transcribe, create captions, locate silence or trim pauses. Poll status for results |
| frame_export | Start a background render of a snapshot |
| frame_cancel_export | Cancel the active render |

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

Source and scripts live one level above this folder. From the project root, run `./build.ps1` for the debug build and `./build.ps1 -Publish` to refresh the portable release with the editor and MCP server closed. The local SDK is in tools/dotnet. On a clean checkout, `./bootstrap.ps1` downloads pinned dependencies, restores NuGet packages and generates the sample media. The tests in tests/integration.py exercise the stdio protocol and actual media output in a disposable copy under work. Do not point the tests at projects you are editing.

## Components

The Windows runtime, FFmpeg and whisper.cpp notices are in MediaTools. Media processing uses Gyan FFmpeg Essentials 9.0.2 as separate command-line programs. Speech uses ggml-org/whisper.cpp build b5907 and the multilingual ggml-base.bin model from ggerganov/whisper.cpp. Audio playback uses NAudio.Core and NAudio.WinMM 2.2.1. See the included notices. This is a local unsigned build for personal use.
