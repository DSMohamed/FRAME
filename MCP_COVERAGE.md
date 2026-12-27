# MCP coverage · v0.8.2

[Examples](README.md#media-and-assembly-commands) · [Feature matrix](FEATURE_MATRIX.md) · [Schemas](src/Mcp.cs)

The executable exposes 27 tools over stdio. Each row lists public actions or batch operations. The last column identifies the relevant test area. Individual parameter combinations may still need testing. [Contract checks](tests/licensing.py) compare the inventory and guide against the running server.

| Tool | Actions or operations | Workflow | Test area |
| --- | --- | --- | --- |
| `frame_licenses` | direct call | Report the project license, source link and external FFmpeg setup before launch | [licensing](tests/licensing.py) |
| `frame_launch` | direct call | Open or focus the editor | [library](tests/library.py) |
| `frame_status` | direct call | Get project, revision, media, clips, selection, playhead and export state | [library](tests/library.py) |
| `frame_project` | new, open, save, example, showcase | Create, open, save a new copy or open the example | [sequence](tests/sequence.py) |
| `frame_import` | direct call | Probe local media and optionally append it | [library](tests/library.py) |
| `frame_bins` | list, create, rename, move, delete, select, reparent | Organize and filter the media library | [library](tests/library.py) |
| `frame_relink` | status, replace, folder | Inspect offline assets, replace a file or match a folder | [library](tests/library.py) |
| `frame_proxy` | status, generate, attach, detach, enable, cancel, retry | Generate, attach, detach or toggle proxies and inspect or cancel a job | [library](tests/library.py) |
| `frame_nest` | list, create, open, close, place, unpack, rename, resize, remove | Create, edit, place, resize and unpack child timelines | [library](tests/library.py) |
| `frame_multicam` | list, sync, drift, live, liveStatus, liveFrame, stop, create, preview, cut, switch, flatten | Sync, group cameras, monitor live or preview angles, cut, switch and flatten | [library](tests/library.py) |
| `frame_engine` | status, configure, warm, cancel, clear | Inspect GPU, cache and playback counters, configure rendering, warm a playback range, cancel warming or clear the cache | [engine](tests/engine.py) |
| `frame_sequence` | status, set, match | Inspect settings, change frame rate, ratio and default export size or match a video | [sequence](tests/sequence.py) |
| `frame_monitors` | status, set, compare | Switch layout and focus or request Source and Program PNGs together | [sequence](tests/sequence.py) |
| `frame_source` | open, status, seek, play, pause, markIn, markOut, clear, patch, insert, overwrite, close | Open, play, pause, seek, mark, patch and place source ranges | [sequence](tests/sequence.py) |
| `frame_tracks` | list, add, up, down, rename, remove, sync, mute | List, add, rename, reorder, mute, sync and remove empty tracks | [sequence](tests/sequence.py) |
| `frame_link` | separate, link, unlink | Separate embedded sound, link or unlink aligned clips | [sequence](tests/sequence.py) |
| `frame_precision` | marker, unmark, roll, slip, slide, ripple, stretch, insert, overwrite, lift, extract | Markers, roll, slip, slide, ripple, stretch and range edits | [precision](tests/precision.py) |
| `frame_edit` | add, title, update, duplicate, split, delete, mute, format, remove_asset | Apply up to 150 operations as one undoable change | [integration](tests/integration.py) |
| `frame_motion_info` | direct call | Inspect all 26 parameter ranges, available easing modes, looks, transitions, keys and sampled values | [motion](tests/motion.py) |
| `frame_motion` | key, moveKey, removeKey, clearKeys, effect, clearEffect, preset, resetEffects, transition | Set, move or delete keyframes, apply and reset effects, looks and transitions as one undo step | [motion](tests/motion.py) |
| `frame_track` | reference, start, status, apply, cancel | Preview, start, poll, cancel or apply a tracking pass | [motion](tests/motion.py) |
| `frame_history` | undo, redo | Undo or redo | [precision](tests/precision.py) |
| `frame_preview` | direct call | Request up to six rendered PNGs from a project or visual asset | [library](tests/library.py) |
| `frame_transport` | seek, play, pause, select | Select, seek, play, pause | [engine](tests/engine.py) |
| `frame_speech` | transcribe, captions, silence, trim, status, cancel | Transcribe, create captions, locate silence or trim pauses. Poll status for results | [integration](tests/integration.py) |
| `frame_export` | direct call | Start a background render of a snapshot | [integration](tests/integration.py) |
| `frame_cancel_export` | direct call | Cancel the active render | [integration](tests/integration.py) |

## Editing protocol

1. Initialize `FRAME.exe --mcp`, inspect `tools/list`, call `frame_launch` then `frame_status`. Read revision, active timeline, IDs and frame rate.
2. Send the current revision on edits. Check `isError` and refresh after conflicts, background attachments, saves and undo. Avoid blindly retrying a mutation.
3. Use sequence frames for cuts, clip-local frames for motion and inclusive source marks. Inspect both sides of a cut. Save a separate copy when converting a project.
4. Verify export streams and reopen the project. Proxies can differ from the master.

## v0.8.2 acceptance checks

| Desktop task | MCP sequence | Evidence in [library tests](tests/library.py) |
| --- | --- | --- |
| Organize a shoot | bins create with parentId, move, select, reparent, delete | Descendant filters, rejected cycles and sibling collisions |
| Recover a folder | relink folder with recursive true | Two candidate files abort the scan. Unique matches restore the edit |
| Prepare proxies | proxy generate with assetIds, status, history undo and redo | Attachments survive a bin move and roll back together |
| Edit inside two children | nest create, open, project save and open, close twice | Return path and export survive reopening. A circular placement fails |
| Estimate sync | multicam sync then create using returned angles | Three known offsets and ambiguous audio |
| Monitor and cut | multicam live, liveStatus, liveFrame, cut, stop | PNG mosaic, advancing clock and correct right segment after a cut |

## Stability checks

[Stability suite](tests/stability.py) uses private desktop and MCP processes under a temporary work directory.

| Workflow | Request | Expected result |
| --- | --- | --- |
| Recover unsaved work | frame_status after restarting the interrupted editor | recovery.source identifies current or previous, dirty remains true and nested edits survive |
| Retry a proxy batch | frame_proxy status then retry | Original IDs and maxEdge, atomic attachment and no cross-project reuse |
| Check audio drift | frame_multicam drift with angles | Per-camera residual lags and changeMs against the first camera, no revision change |
| Cut during playback | frame_multicam liveStatus, cut and stop | Presented count continues, cuts increase, the master remains one clip |
| Reconnect a missing drive | frame_preview, frame_relink folder and frame_status | Proxy available offline, current original used after relink |

## Remaining coverage

- Window sizing, full screen, timeline zoom, snap preferences, file pickers and unsaved-change prompts remain desktop controls. MCP can place clips at explicit frames and request rendered PNGs.
- MCP provides revision checks, atomic operation arrays, raw tracking data and engine counters. Live monitoring opens a desktop grid. MCP clients pull PNGs on demand.
- While the grid is open, use liveStatus, liveFrame, cut and stop. General status and preview remain available. Stop before unrelated edits. Cuts on the displayed frame preserve the live session. Explicit off-frame cuts leave it.
- Pending trials include sustained eight-stream monitoring, long-duration drift, every preset combination, device loss, accessibility and interrupted exports.
