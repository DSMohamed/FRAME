# FRAME roadmap

[Feature matrix](FEATURE_MATRIX.md) · [MCP coverage](MCP_COVERAGE.md) · [Performance](PERFORMANCE.md) · [Release history](CHANGELOG.md)

FRAME 1.0 aims to let a Windows editor finish a professional project end to end, with the same operations available to a local MCP client. The comparison baseline is the supplied Premiere desktop 27.0.1 manual. Version numbers are milestones. A milestone can span several releases, and 0.10 follows 0.9.

## Release plan

| Milestone | Work | Evidence needed to move on |
| --- | --- | --- |
| 0.8.1 | Bin trees, recursive relink, proxy batches, nested editing, audio sync and live angle cuts | Reopen an edit inside a child, check original-only export, reject cycles and ambiguous matches, verify live cuts and undo through MCP |
| 0.8.2 | Recovery and continuity | Force two test desktop exits, recover a damaged snapshot, retry a failed batch, measure drift and switch eight mixed-rate angles with the grid clock running |
| 0.8.x | Longer stress trials | Run sustained HD and 4K multicam sessions, verify recorded audio output, test drive reconnection during encoding and interrupted exports, and measure memory over long edits |
| 0.9 | Timeline and trim | Independent edit locks, selection groups, J/L cuts, time remapping, fractional rates and custom raster sizes. Check frame and sample boundaries |
| 0.10 | Playback and render engine | GPU decode, disk previews and effect coverage. Measure playback gaps and CPU fallback on HD and 4K sources |
| 0.11 | Color | Scopes, curves, LUTs, input transforms, secondaries and HDR. Compare measured patches and export tags |
| 0.12 | Audio | Channel routing, buses, processors, repair, ducking, metering and loudness. Verify reference signals and stems |
| 0.13 | Effects and masks | Reorderable stacks, shapes, feathering, keys, mattes and blend modes. Compare edge pixels and alpha |
| 0.14 | Graphics | Typography, shapes, templates, animation paths and text layout. Round-trip editable templates |
| 0.15 | Motion analysis | Stabilization, multi-point tracking, segmentation and rotoscoping. Measure drift and recovery after occlusion |
| 0.16 | Catalog | Resolve each effect, transition and preset in the matrix. Save, share and recall custom presets |
| 0.17 | Text | Subtitle tracks, timing, sidecars, speaker review and transcript edits. Round-trip timed text |
| 0.18 | Delivery | Profiles, bitrate, queue, alpha, stems and interchange. Validate output with a second reader |
| 0.19 | Workspaces | Docking, keyboard mapping, panel focus and history. Test accessibility and layouts across displays |
| 0.20 | Advanced assembly | Independent child settings, longer multicam sessions, timecode, drift correction and multichannel audio |
| 0.21+ | Ecosystem and remaining gaps | Plugin API, collaboration, review, VR, automation, specialized tools and service integrations. Document data flows and access needs |
| 1.0 beta | Editing trials | Complete the acceptance projects below on real footage. Publish reproducible defects, fixes and retest results |

## 1.0 acceptance

- Audit every reference row, shortcut and linked workflow. Resolve each open item with an implemented and tested workflow or an explicit, reviewed exception. A workaround or a third-party service dependency stays visible. Never claim exact parity for an exception.
- Complete an interview with mixed-rate cameras and independent audio, a layered graphics sequence, a captioned vertical cut and a long-form 4K delivery. Repeat the same projects through MCP. Compare rendered frames, audio, timing, media recovery and editable project state.
- Test migrations from historical schemas, autosave recovery after interruption, undo, redo and cancellation. Block release on known data loss, incorrect delivery or reproducible critical crashes.
- Record reference hardware, media, startup, frame gaps, memory and render times across CPU and GPU paths. Publish measurable budgets after representative trials. Investigate regressions before sign-off.
- Require current documentation, operation-level MCP tests, an audited source archive and release notes. Keep FFmpeg external. Binary publication requires its own review.

## Updating the plan

For each change update the affected matrix rows and MCP contract, add positive and negative tests, and log failures and limitations. Record comparable measurements for performance-sensitive changes. Changes to the manual baseline or acceptance criteria belong in a reviewed commit. No calendar deadline overrides these checks.
