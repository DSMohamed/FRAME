# FRAME 0.5 rendering and playback

## Where each frame goes

1. The project owns the timebase. Each supported frame rate divides 48,000 evenly, so the audio decoder reads exactly 48,000 / fps stereo sample frames per video frame. Trimming, delay, gain curves, speech, tracking, playback deadlines and both video render paths use the snapshot rate. Segmented exports use a 120,000 Hz video timescale, divisible by every preset. FFmpeg handles decoding, source timestamps, audio and encoding. Simple timelines keep the existing FFmpeg filter graph. A visual key, transition or entry in a visual clip’s effect dictionary selects the motion compositor for that project.
2. For motion, C# evaluates clip-local curves, computes layer order and prepares inverse transforms. The native C++ sidecar submits one Direct3D 11 compute dispatch per visible layer. The shader samples BGRA source pixels, applies the transform and color controls, and blends the incoming and outgoing clips over earlier layers. A packed 32-bit canvas stays on the GPU between layers. One readback returns each finished frame to the editor or encoder.
3. Spatial filters, mask blur, sharpening, glow, mosaic and seeded grain use the reference CPU transform, filtering and grading path for that layer. The GPU still handles its transition and blend. WPF rasterizes text. OpenCV handles object analysis. NVENC is selected separately and only controls encoding.
4. The native DLL requires Direct3D feature level 11.0 on a hardware adapter. Automatic falls back to the reference renderer if the DLL, adapter or device fails. GPU mode checks availability when selected. A runtime failure discards the partial composite and retries the same frame on CPU. Restart the editor after repairing the driver or restoring the DLL.

The renderer uses the default Direct3D hardware adapter. Transfers between system RAM and GPU memory, decoding and CPU filters can still dominate on some clips. The GPU does not decode video in this version. CPU and GPU pixels can differ slightly due to interpolation and rounding.

## Frame reuse and playback

Paused previews cache PNGs at the requested size. The playback cache stores 360-line base-resolution BGRA frames. Entries use an immutable project snapshot identity, a source file size and timestamp fingerprint, renderer state, frame number, resolution and format. Asset previews reuse a one-clip source snapshot per asset and sequence rate. The default cache warm range covers two seconds at that rate. A cache generation prevents older in-flight requests from writing back after a clear. Clear manually after an external media change that preserves both length and modification time.

The least recently used entries are evicted at the configured byte limit or 4,096 entries. A 640 × 360 BGRA frame takes 921,600 bytes. The default 256 MiB fits approximately 291 such frames before other entries. The limit counts retained payloads. Decoder buffers, queued frames, WPF images, the existing title-image disk cache and GPU textures consume additional memory. Under high reported system memory load, export preparation releases the frame cache and requests a compacting collection. Extremely large projects can still exhaust memory.

A worker feeds a bounded queue in presentation order. It reads the cached prefix from the requested start, then starts a forward-only decoder at the first miss. To review a difficult cut, warm a range starting a few frames before it and play **from that same start**. The queue applies backpressure to the producer. The presentation clock makes small adjustments toward the audio device clock to reduce timing jumps. If playback falls more than two frames behind, it can skip presentation of intermediate frames to catch up. Export does not use playback frames or skip late frames.

## Diagnostics

Use `frame_engine` with action `status` or inspect `frame_status.engine`. Configuration belongs to the current editor session. It does not alter the project schema or revision.

| Field | Meaning |
|---|---|
| `renderer.backend` and `renderer.route` | Selected motion backend and actual project route. A basic sequence can report d3d11 and ffmpeg respectively. |
| `renderer.adapter`, `gpuAvailable`, `error` | Hardware name, initialization result and fallback reason |
| `renderer.gpuFrames`, `cpuFrames` | Session counts for motion composites, including previews, warming and export. Plain FFmpeg graphs bypass these counters. |
| `renderer.cache` | Current payload bytes and entries, session hits, raw playback hits, misses, evictions and memory-pressure clears. Forward decoding after the first miss bypasses lookups. |
| `playback`, `sourcePlayback` | Per-play counters for presented, skipped and late frames, empty-queue observations, startup and maximum measured presentation gap in milliseconds |
| `warm` | Last cache job state, progress and error message. A completed job can later be evicted. |

## Building and testing

Install the external media tools with `./Install-FFmpeg.ps1` or use the full `./bootstrap.ps1` setup. Use the root build script with the MSVC x64 toolchain and Windows SDK installed. The build compiles `native/composite.hlsl` with FXC, embeds the shader bytecode into a C++17 DLL and places it next to FRAME.exe. Generated objects and headers stay in work/native06. See [README](README.md) for build commands, MCP arguments and the isolated test procedure.

The engine test exercises CPU and GPU routes, six preview comparisons, repeat hits, asset caching, edit and undo isolation, eviction, disabled cache, warming, cancellation, playback and rapid seeks. To test fallback, prepare a fresh isolated copy with the executable, Example and MediaTools folders only. Run the same suite against that copy. The test requires a reported error and rejection of explicit GPU mode when no hardware backend is available.

## Local measurements

The benchmark uses the bundled 360-frame Adrift project on Windows x64 with a Ryzen 7 5800X and RTX 3070. Run `python tests/benchmark.py qa082` on an isolated build. It excludes the first request, reports the median of seven additional MCP requests for frame 130 and times 1080p and 4K NVENC exports including completion polling. It verifies the frame count. These are end-to-end observations from this PC. Caching, other applications, source format, drivers and project complexity affect results.


| Adrift workload | v0.4.0 | v0.5.0 |
|---|---:|---:|
| Repeated frame 130, MCP median | 358.7 ms | 26.3 ms |
| 360 frames, 1080p NVENC export | 11.90 s | 6.37 s |

The first uncached preview on the v0.5 run took 330.2 ms. The repeated-request improvement includes reuse of a cached PNG. With an eight-frame queue, the cold playback sample from frame 105 started in 295.6 ms. Warming 90 frames first reduced measured startup to 57.8 ms, excluding the time spent warming. The warm sample presented 68 frames with zero skipped frames and a maximum presentation gap of 46.2 ms. CPU and GPU comparisons used 80 × 46 RGB samples of six rendered PNGs. Their largest per-frame mean absolute channel difference was 0.0019 on a 0–255 scale. This check does not establish bit-for-bit equivalence or sustained playback speed on other media.

## Media and sequence rendering in v0.8.2

- Project schema 7 stores named bins, file references, proxy paths and original modification times, child sequences, placements and camera choices. Source snapshots are keyed by asset, fps and proxy mode. Preview cache stamps include the chosen path, size and write time. A change in a linked original's timestamp disables its old proxy when the original is online.
- Playback, source previews, cache warming and program stills resolve proxies on a temporary project view. Export resolves originals before the render starts. The view preserves the timeline length across missing and muted layers. Unavailable media leaves the underlying picture or black and no sound from that layer. A missing unmuted original in the export range blocks the job. A proxy can be the wrong shot despite matching shape and duration. Verify attachments visually.
- Each nest instance maps its trimmed child range onto private render tracks at the container's layer position. It keeps separate decoder IDs and shared child content. The render view expands at most 20,000 clip references. The project itself accepts up to 5,000 clips across timelines and 128 children. A bounded traversal rejects cycles and paths over eight levels, even among unplaced children. Editing a child temporarily exchanges the visible clip list and markers, including for recovery and undo.
- A multicam segment is a picture-only video clip with an ordered list of source IDs and sync offsets. Switching computes the difference between the old and new camera offsets at the project rate. Cutting splits first and switches the right segment. Only the chosen camera is decoded in normal playback. The optional master sound occupies its own track. No proxy, camera or nested render requires a separate plugin.

- Live monitoring combines scaled streams in one FFmpeg grid and reads bounded BGRA frames against the Program clock. Displayed frame numbers are in sequence time. A cut at the live frame only changes picture choices. The grid and original playback worker keep their clocks, with the selected tile shown behind the grid. Exiting restores full compositing. An off-frame edit ends live playback. Paused stills use a separate full-frame request per angle.
- Audio alignment compares 5 ms RMS windows of mono PCM at 8 kHz. It rejects low variation, correlations below 0.55 and peaks within 0.08 of a rival more than 100 ms away. Offsets shift together until the earliest is zero. Scores describe the match and cannot certify alignment.
- See [current performance measurements](PERFORMANCE.md) for the release comparison.

## Stability in v0.8.2

Recovery replaces a current snapshot with a completed temporary file and keeps the preceding version. On startup an unreadable snapshot is quarantined before another is tried. Restarting a recovered current project does not rotate the backup until the next edit. A failed quarantine prevents automatic overwrites.

Proxy jobs capture a project generation. An old job cannot report completion, publish a retry or attach a result into a replacement project. Retry uses the stored ordered IDs and original maximum edge, probes the current sources and rebuilds the entire batch. The queue is session-local.

Drift compares two disjoint 10-second energy envelopes after the specified offsets. The lag search spans ±2 seconds per window. Change equals final lag minus starting lag, sampled in 5 ms increments. The lower correlation is returned. Discontinuities can also change lag, so the result alone cannot identify the cause or a corrective speed.
