# FRAME performance log

[Roadmap](ROADMAP.md) · [Engine design and earlier observations](ENGINE.md) · [Benchmark script](tests/benchmark.py)

## Adrift baseline · Windows x64

Reference PC with Ryzen 7 5800X and NVIDIA GeForce RTX 3070. Both builds used the D3D11 renderer and the same 360-frame Adrift sample. The comparison used an isolated v0.8.0 release copy and an optimized v0.8.1 development candidate before the final grid layout correction. Runs were sequential.

| End-to-end workload | v0.8.0 | v0.8.1 candidate |
| --- | ---: | ---: |
| First Program preview, frame 130 | 627.6 ms | 541.1 ms |
| Repeated frame 130, median of seven | 51.0 ms | 38.4 ms |
| 1920 × 1080 NVENC export | 15.40 s | 9.18 s |
| 3840 × 2160 NVENC export | 31.03 s | 26.28 s |
| Verified frames per export | 360 | 360 |

Each export produced H.264 video and AAC audio. Preview times include MCP transport and PNG handling. Repeated requests can hit the frame cache. The first request in an app session can still benefit from the operating system cache. Export times include job startup and polling at 250 ms intervals.

These measurements cover one run per build. Background load, driver state and caching can change the results. No speedup guarantee follows from them. A 4K output from this sample does not establish realtime playback of 4K source footage.

## Reproduce

1. Build with `./build.ps1 -Publish`. Keep the desktop session separate and copy `outputs/v0.8.2` into a fresh folder under `work`, for example `work/qa082`.
2. With NVENC and external FFmpeg available, run `python tests/benchmark.py qa082`. Confirm the renderer and adapter printed at the end. Run the same script on the earlier isolated folder to compare.
3. Check the stream dimensions, frame counts and codecs. Record individual repeated preview times, median, export times, CPU, GPU, OS, driver, source properties and any competing jobs. Repeat at least three times before drawing a regression conclusion.
4. For playback, run `python tests/engine.py qa082`. Compare startup, presentation gaps, skips, cache hits, eviction and CPU/GPU frame differences separately from export time.

## Live editing targets and gaps

The grid requests 12 updates per second at 240 × 136 per angle. This is a target. Inspect `frame_multicam` action `liveStatus` for the presented count and displayed sequence frame. The library suite verifies advancing frames and cut continuity on three short synthetic videos and checks a two-row live mosaic with eight inputs. The UI walkthrough checks layout for 2–8 angles.

Future baselines need sustained 2/4/8-camera playback, cut latency, 4K input, peak RAM and VRAM, original versus proxy throughput, mixed rates and long-session sync drift. Keep missing measurements open until they have a repeatable fixture.

## v0.8.2 mixed-rate trial

Run `python tests/stability.py qa082` on a disposable build. The test starts its own additional desktop copy, writes generated media beneath work and interrupts only that copy to check recovery.

| Workload | Development build observation |
| --- | --- |
| Live cuts | Eight 192 × 108 inputs at 24, 25, 30, 48, 50, 60, 30000/1001 and 24000/1001 fps. Two proxy inputs. Timeline at 25 fps |
| Seven displayed cut positions | 70, 141, 210, 281, 350, 420 and 491 |
| Grid through final cut | 237 mosaics presented, 0 skipped by the grid scheduler in about 20 seconds |
| Drift fixture | Measured +80 ms after inserting an 80 ms delay midway. Unmodified control measured 0 ms |
| Long seek | Previewed frame 180010 on a sparse timeline, first with an offline original and then after relinking |

Counts are from one development run. Grid skips count discarded mosaics, independent of Program playback counters. The test checks that the clock advances and that all cuts preserve a single continuous master audio clip. It does not measure speaker dropouts, certify sustained full-resolution playback or cover two hours of decoded footage.
