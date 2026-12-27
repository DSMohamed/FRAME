# Feature matrix · FRAME 0.8.2

[Roadmap](ROADMAP.md) · [MCP operations](MCP_COVERAGE.md) · [Comparison notes](COMPARISON.md)

Baseline **Premiere Pro desktop 27.0.1**, from the supplied manual. This is a tracking list based on the local code and tests. It does not establish identical output in Premiere. Control names identify the reference. No third-party manual is bundled.

**Tested** means the named scope has automated evidence. **Partial** means a related operation has boundaries or lacks a matching interface. **Open** means no implementation identified for the requested workflow. **Review** means the command, binding or linked guide still needs a focused audit. **External** indicates a service or interoperability dependency. Never count a related control or a review item as parity.

## End-to-end acceptance

| Area | State | Scope or next check | Evidence or target |
| --- | --- | --- | --- |
| First edit | Partial | Assemble an interview, cutaway, title, fades and mix. Add automatic ducking and run a full trial | [Integration](tests/integration.py) |
| Import and inspect | Partial | Local probing, thumbnail and waveform. Add source overrides, ingest checksums and metadata editing | [Media](src/Media.cs) |
| Bin hierarchy | Tested | Parent filters, sibling collisions, reparent and deletion. Up to 16 levels | [Library](tests/library.py) |
| Relink | Tested | Single file or folder, optional recursive search, reject ambiguous matches | [Library](tests/library.py) |
| Proxy management | Tested | Attach, generate in batches, detach, cancel, undo and export from original | [Library](tests/library.py) |
| Batch retry | Tested | Failed second encode, rollback, repair and retry at the same size | [Stability](tests/stability.py) |
| Proxy presets | Open | Configurable ingest, per-item retries, queue persistence and watermark | 0.8.x |
| Nested timeline editing | Tested | Two-level save and reopen, cycle rejection and an eight-level preview | [Library](tests/library.py) |
| Independent child settings | Open | Separate tracks, rates, effects on the container and mixed rasters | 0.20 |
| Multicam cuts | Tested | Three- and eight-camera live grids, displayed-frame cut, PNG snapshot, switch and flatten | [Library](tests/library.py) |
| Audio sync | Tested | Short shared audio, known delays and rejected ambiguous match | [Library](tests/library.py) |
| Long multicam session | Partial | Mixed-rate cuts and separate master audio checked. Sustained HD and 4K trials remain open | 0.8.x |
| Clock drift measurement | Tested | Two-window comparison detects a known delay. Automatic rate correction remains open | [Stability](tests/stability.py) |
| Timecode sync | Open | Match timecode metadata across cameras | 0.20 |
| J and L cuts | Partial | Separate audio and trim independently. Add linked asymmetric trim | [Sequence](tests/sequence.py) |
| Time controls | Partial | Constant speed and stretch. Freeze, speed ramps, frame blending and optical flow remain open | 0.9 |
| Sequence matching | Partial | Six integer rates and presets. Fractional rates and custom dimensions remain open | [Sequence](tests/sequence.py) |
| CPU and GPU render | Tested | D3D11 and CPU spot comparisons on sample frames | [Engine](tests/engine.py) |
| Hardware decode | Open | Hardware input decode, device recovery and disk preview caching | 0.10 |
| Color adjustments | Partial | Brightness, warmth, contrast, saturation and presets | [Motion](tests/motion.py) |
| Color scopes | Open | Waveform, parade, histogram and vectorscope | 0.11 |
| Color management | Open | Input profiles, working spaces, display transform, HDR and tone mapping | 0.11 |
| Grading | Open | Curves, wheels, LUTs, secondary selection, matching and shot navigation | 0.11 |
| Mix automation | Partial | Clip gain curves, fades and limiter. Add buses, sends, meters and loudness normalization | 0.12 |
| Effect stack | Partial | Fixed effect pipeline. Add reordering, bypass, matte routing and arbitrary blend modes | 0.13 |
| Text and graphics | Partial | Editable titles. Add custom fonts, paths, shapes and layers | 0.14 |
| Graphics templates | Open | Author, expose parameters and reuse | 0.14 |
| Stabilization | Open | Motion smoothing and edge handling | 0.15 |
| Tracking | Partial | Region tracking, blur, follow and labels. Add segmentation and rotoscoping | [Motion](tests/motion.py) |
| Speech | Partial | Local transcription, silence cuts and title captions. Add transcript-based selection | [Integration](tests/integration.py) |
| Subtitles | Open | Dedicated tracks, styling and sidecar exchange | 0.17 |
| Outputs | Partial | H.264/AAC at three sizes. Add profiles, queue, stems, HDR, alpha and interchange | [Benchmark](tests/benchmark.py) |
| Recovery | Tested | Forced desktop exits, nested timeline recovery and damaged primary fallback | [Stability](tests/stability.py) |
| Offline drive | Tested | Missing drive, proxy preview and original relink after a two-hour gap | [Stability](tests/stability.py) |
| Workspaces | Open | Docking, keyboard mapping and workspace persistence | 0.19 |
| Productions and collaboration | External | Shared ownership, locking, libraries and review services | 0.21+ |
| Dynamic Link | External | Separate host integration and access review | 0.21+ |
| Generative services | External | Establish local equivalents or authorized providers | 0.21+ |
| VR editing | Open | Immersive viewing, projections and metadata | 0.21+ |
| MCP automation | Tested | Tool discovery and action inventory, plus per-workflow smoke tests | [Contract](tests/licensing.py) |

## Individual controls

Each ID follows the source section and row order. A partial entry points to a related FRAME workflow. A comparable action can have a different shortcut or layout.


### Panels

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| P01 | Home / Import | Partial | 0.19 |
| P02 | Edit | Partial | 0.19 |
| P03 | Color | Open | 0.19 |
| P04 | Export | Partial | 0.19 |
| P05 | Project | Partial | 0.19 |
| P06 | Media Browser | Open | 0.19 |
| P07 | Source Monitor | Partial | 0.19 |
| P08 | Program Monitor | Partial | 0.19 |
| P09 | Timeline | Partial | 0.19 |
| P10 | Properties | Partial | 0.19 |
| P11 | Effects | Partial | 0.19 |
| P12 | Effect Controls | Partial | 0.19 |
| P13 | Info / Metadata | Partial | 0.19 |
| P14 | History | Open | 0.19 |
| P15 | Markers | Partial | 0.19 |
| P16 | Text | Partial | 0.19 |
| P17 | Graphics Templates | Open | 0.19 |
| P18 | Essential Sound | Open | 0.19 |
| P19 | Audio Clip Mixer | Open | 0.19 |
| P20 | Audio Track Mixer | Open | 0.19 |
| P21 | Audio Meters | Open | 0.19 |
| P22 | AI Assistant | Partial | 0.19 |

### Tools

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| T01 | Selection V | Partial | 0.9 |
| T02 | Track Select Forward A | Open | 0.9 |
| T03 | Track Select Backward Shift+A | Open | 0.9 |
| T04 | Ripple Edit B | Partial | 0.9 |
| T05 | Rolling Edit N | Partial | 0.9 |
| T06 | Rate Stretch R | Partial | 0.9 |
| T07 | Razor C | Partial | 0.9 |
| T08 | Slip Y | Partial | 0.9 |
| T09 | Slide U | Partial | 0.9 |
| T10 | Pen P | Open | 0.9 |
| T11 | Rectangle / Ellipse / Polygon | Open | 0.9 |
| T12 | Hand H | Partial | 0.9 |
| T13 | Zoom Z | Partial | 0.9 |
| T14 | Type T / Vertical Type | Partial | 0.9 |
| T15 | Remix | Open | 0.9 |
| T16 | Generative Extend | External | 0.9 |
| T17 | Object Mask | Open | 0.9 |

### Timeline

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| TL01 | Source patch V1 / A1 | Partial | 0.9 |
| TL02 | Track targeting | Partial | 0.9 |
| TL03 | Sync Lock | Partial | 0.9 |
| TL04 | Padlock | Open | 0.9 |
| TL05 | Eye | Partial | 0.9 |
| TL06 | M / S | Partial | 0.9 |
| TL07 | Microphone | Open | 0.9 |
| TL08 | Magnet S | Partial | 0.9 |
| TL09 | Linked Selection | Partial | 0.9 |
| TL10 | Wrench | Open | 0.9 |
| TL11 | FX badge / rubber band | Partial | 0.9 |
| TL12 | Ruler / time display | Partial | 0.9 |
| TL13 | Bottom navigation bar | Partial | 0.9 |
| TL14 | M marker | Partial | 0.9 |

### Monitors

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| M01 | Play / Stop | Partial | 0.10 |
| M02 | Step Back / Forward | Partial | 0.10 |
| M03 | Mark In / Out and Go to In / Out | Partial | 0.10 |
| M04 | Play In to Out / Loop | Open | 0.10 |
| M05 | Previous / Next Edit | Partial | 0.10 |
| M06 | Insert / Overwrite | Partial | 0.10 |
| M07 | Drag Video Only / Audio Only | Partial | 0.10 |
| M08 | Lift / Extract | Partial | 0.10 |
| M09 | Export Frame | Partial | 0.10 |
| M10 | Toggle Proxies | Partial | 0.10 |
| M11 | Global FX Mute | Open | 0.10 |
| M12 | Comparison View | Partial | 0.10 |
| M13 | Multi-Camera View | Partial | 0.10 |
| M14 | Safe Margins / Guides | Open | 0.10 |
| M15 | Transparency Grid / Alpha | Open | 0.10 |
| M16 | Overlays | Open | 0.10 |
| M17 | Fit / 100% | Partial | 0.10 |
| M18 | Playback / Paused Resolution | Partial | 0.10 |
| M19 | Dropped Frame Indicator | Partial | 0.10 |

### Effects and masks

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| FX01 | Stopwatch | Partial | 0.13 |
| FX02 | Diamond | Partial | 0.13 |
| FX03 | Left and right key arrows | Partial | 0.13 |
| FX04 | Numeric field | Partial | 0.13 |
| FX05 | Reset arrow | Partial | 0.13 |
| FX06 | FX toggle | Open | 0.13 |
| FX07 | Position / Anchor Point | Partial | 0.13 |
| FX08 | Scale / Rotation | Partial | 0.13 |
| FX09 | Opacity / Blend Mode | Partial | 0.13 |
| FX10 | Mask path / Feather / Expansion | Open | 0.13 |
| FX11 | Mask Opacity / Inverted | Open | 0.13 |
| FX12 | Track forward / backward | Partial | 0.13 |

### Sound

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| A01 | Channel Mixer / Channel Volume | Open | 0.12 |
| A02 | DeEsser | Open | 0.12 |
| A03 | Dynamics | Open | 0.12 |
| A04 | Dynamics Processing | Open | 0.12 |
| A05 | Hard Limiter | Partial | 0.12 |
| A06 | Multiband Compressor | Open | 0.12 |
| A07 | Single-band Compressor | Open | 0.12 |
| A08 | Tube-modeled Compressor | Open | 0.12 |
| A09 | Analog Delay / Delay / Multitap Delay | Open | 0.12 |
| A10 | Bandpass / Highpass / Lowpass | Open | 0.12 |
| A11 | Bass / Treble | Open | 0.12 |
| A12 | FFT Filter | Open | 0.12 |
| A13 | Graphic Equalizer | Open | 0.12 |
| A14 | Notch Filter | Open | 0.12 |
| A15 | Parametric Equalizer | Open | 0.12 |
| A16 | Scientific Filter | Open | 0.12 |
| A17 | Chorus/Flanger / Flanger / Phaser | Open | 0.12 |
| A18 | Automatic Click Remover | Open | 0.12 |
| A19 | DeHummer | Open | 0.12 |
| A20 | DeNoise / DeReverb | Open | 0.12 |
| A21 | Convolution Reverb | Open | 0.12 |
| A22 | Studio Reverb / Surround Reverb | Open | 0.12 |
| A23 | Distortion | Open | 0.12 |
| A24 | Fill Left with Right / Fill Right with Left | Open | 0.12 |
| A25 | Guitar Suite | Open | 0.12 |
| A26 | Invert | Open | 0.12 |
| A27 | Loudness Radar / Loudness Meter | Open | 0.12 |
| A28 | Mastering | Open | 0.12 |
| A29 | Swap Channels | Open | 0.12 |
| A30 | Vocal Enhancer | Open | 0.12 |
| A31 | Stereo Expander | Open | 0.12 |
| A32 | Pitch Shifter | Open | 0.12 |

### Plugins

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| PL01 | Native video effect or transition | Open | 0.21+ |
| PL02 | Audio processor | Open | 0.21+ |
| PL03 | UXP panel | Open | 0.21+ |
| PL04 | Effect preset | Open | 0.21+ |
| PL05 | LUT | Open | 0.21+ |
| PL06 | I/O hardware or codec | Partial | 0.21+ |

### Export

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| E01 | Destination and Range | Partial | 0.18 |
| E02 | Format and preset | Partial | 0.18 |
| E03 | Size, aspect and fields | Partial | 0.18 |
| E04 | Frame rate | Partial | 0.18 |
| E05 | Profile, level and encoding | Partial | 0.18 |
| E06 | Bitrate | Open | 0.18 |
| E07 | Maximum Depth and Maximum Render Quality | Open | 0.18 |
| E08 | Use Previews / Use Proxies | Open | 0.18 |
| E09 | Alpha | Open | 0.18 |
| E10 | Audio | Partial | 0.18 |
| E11 | Captions and effects | Partial | 0.18 |
| E12 | Export / Send to Media Encoder | Open | 0.18 |

### Troubleshooting

| ID | Control or check | State | Review milestone |
| --- | --- | --- | --- |
| D01 | Media Offline | Partial | 0.8.x |
| D02 | Black picture | Partial | 0.8.x |
| D03 | No audio | Partial | 0.8.x |
| D04 | Playback stutters | Partial | 0.8.x |
| D05 | Ripple blocked | Partial | 0.8.x |
| D06 | Shortcut types a letter | Partial | 0.8.x |
| D07 | Missing effect | Partial | 0.8.x |
| D08 | Mask drifts | Partial | 0.8.x |
| D09 | Export fails at one frame | Partial | 0.8.x |
| D10 | Color differs | Partial | 0.8.x |
| D11 | Crash on open | Partial | 0.8.x |
| D12 | Storage fills | Partial | 0.8.x |

## Named effects, transitions and animations

Names and related controls follow the [catalog](COMPARISON.md#catalog-index). Compare parameter ranges, time behavior and rendered frames before upgrading any row. Target 0.16.

### Video effects · 100 entries

| ID | Reference | State | Closest control |
| --- | --- | --- | --- |
| V001 | Bokeh Blur | Open | — |
| V002 | Channel Blur | Open | — |
| V003 | Compound Blur | Open | — |
| V004 | Directional Blur | Open | — |
| V005 | Focus Blur | Open | — |
| V006 | Gaussian Blur | Partial | Blur |
| V007 | Radial Blur | Open | — |
| V008 | Reduce Interlace Flicker | Open | — |
| V009 | Sharpen | Partial | Sharpen |
| V010 | Unsharp Mask | Partial | Sharpen approximation |
| V011 | Zoom Blur | Open | — |
| V012 | ASC CDL | Open | — |
| V013 | Alpha Adjust | Partial | Opacity |
| V014 | Black & White | Partial | Saturation zero |
| V015 | Brightness & Contrast | Partial | Brightness and contrast |
| V016 | Color Mixer | Open | — |
| V017 | Color Pass | Open | — |
| V018 | Color Replace | Open | — |
| V019 | Gamma Correction | Open | — |
| V020 | Gradient Tint | Open | — |
| V021 | Hue / Saturation | Partial | Saturation only |
| V022 | Invert | Partial | Invert |
| V023 | Levels | Open | — |
| V024 | Lumetri Color | Open | — |
| V025 | ProcAmp | Open | — |
| V026 | Tint | Open | — |
| V027 | Video Limiter | Open | — |
| V028 | Vignette | Partial | Vignette |
| V029 | Corner Pin | Open | — |
| V030 | Lens Distortion | Open | — |
| V031 | Magnify | Open | — |
| V032 | Mirror | Partial | Whole-layer flip only |
| V033 | Spherize | Open | — |
| V034 | Turbulent Displace | Open | — |
| V035 | Twirl | Open | — |
| V036 | Warp Stabilizer | Open | — |
| V037 | Wave Warp | Open | — |
| V038 | 4-Color Gradient | Open | — |
| V039 | Fill | Open | — |
| V040 | Gradient | Open | — |
| V041 | VR Blur | Open | — |
| V042 | VR Chromatic Aberration | Open | — |
| V043 | VR Color Gradients | Open | — |
| V044 | VR De-Noise | Open | — |
| V045 | VR Digital Glitch | Open | — |
| V046 | VR Fractal Noise | Open | — |
| V047 | VR Glow | Open | — |
| V048 | VR Plane to Sphere | Open | — |
| V049 | VR Projection | Open | — |
| V050 | VR Rotate Sphere | Open | — |
| V051 | VR Sharpen | Open | — |
| V052 | Color Key | Open | — |
| V053 | Extract | Open | — |
| V054 | Logo Cutout | Open | — |
| V055 | Luma Key | Open | — |
| V056 | Track Matte Key | Open | — |
| V057 | Ultra Key | Open | — |
| V058 | Echo Glow | Open | — |
| V059 | Edge Glow | Open | — |
| V060 | Glint | Open | — |
| V061 | Lens Flare | Open | — |
| V062 | Light Leaks | Open | — |
| V063 | Lighting Effects | Open | — |
| V064 | RGB Split | Open | — |
| V065 | Volumetric Rays | Open | — |
| V066 | Wonder Glow | Open | — |
| V067 | Noise | Partial | Grain |
| V068 | Basic 3D | Open | — |
| V069 | Bevel Alpha | Open | — |
| V070 | Drop Shadow | Open | — |
| V071 | Long Shadow | Open | — |
| V072 | Mosaic | Partial | Pixelate |
| V073 | Brush Strokes | Open | — |
| V074 | Find Edges | Open | — |
| V075 | Posterize | Open | — |
| V076 | Roughen Edges | Open | — |
| V077 | Strobe Light | Open | — |
| V078 | Emboss | Open | — |
| V079 | Bevel & Emboss | Open | — |
| V080 | Posterize Time | Open | — |
| V081 | 3D Rotate | Open | — |
| V082 | Spin | Partial | Rotation curve |
| V083 | Spacer | Open | — |
| V084 | Shrink | Partial | Zoom curve |
| V085 | Move | Partial | X/Y curves |
| V086 | Grow | Partial | Zoom curve |
| V087 | Wiggle | Partial | Shake |
| V088 | Camera Shake | Partial | Shake |
| V089 | Auto Reframe | Open | — |
| V090 | Offset | Open | — |
| V091 | Transform | Partial | Position, rotation, zoom, opacity |
| V092 | Horizontal Flip | Partial | Flip X |
| V093 | Vertical Flip | Partial | Flip Y |
| V094 | Auto Align | Open | — |
| V095 | Cineon Converter | Open | — |
| V096 | Metadata & Timecode Burn-in | Open | — |
| V097 | Motion Tile | Open | — |
| V098 | Rounded Crop | Open | — |
| V099 | Simple Text | Partial | Title |
| V100 | Stroke | Open | — |

### Video transitions · 84 entries

| ID | Reference | State | Closest control |
| --- | --- | --- | --- |
| X001 | Block Motion | Open | — |
| X002 | Flip Motion | Open | — |
| X003 | Fold Motion | Open | — |
| X004 | Pop Motion | Open | — |
| X005 | Pull Motion | Open | — |
| X006 | Spin Motion | Partial | Spin |
| X007 | Spring Motion | Open | — |
| X008 | Travel Motion | Open | — |
| X009 | Additive Dissolve | Open | — |
| X010 | Blur Dissolve | Open | — |
| X011 | Burn Alpha | Open | — |
| X012 | Cross Dissolve | Partial | Dissolve |
| X013 | Dip To Black | Partial | Dip black |
| X014 | Dip To Color | Open | — |
| X015 | Dip To White | Partial | Flash approximation |
| X016 | Film Dissolve | Open | — |
| X017 | Luma Fade | Open | — |
| X018 | Morph Cut | Open | — |
| X019 | Mosaic | Open | — |
| X020 | Chaos | Open | — |
| X021 | Earthquake | Open | — |
| X022 | Flicker | Open | — |
| X023 | Glass | Open | — |
| X024 | Glitch | Open | — |
| X025 | Grunge | Open | — |
| X026 | Kaleidoscope | Open | — |
| X027 | Liquid Distortion | Open | — |
| X028 | TV Power | Open | — |
| X029 | VHS Damage | Open | — |
| X030 | VR Chroma Leaks | Open | — |
| X031 | VR Gradient Wipe | Open | — |
| X032 | VR Iris Wipe | Open | — |
| X033 | VR Light Leaks | Open | — |
| X034 | VR Light Rays | Open | — |
| X035 | VR Mobius Zoom | Open | — |
| X036 | VR Random Blocks | Open | — |
| X037 | VR Spherical Blur | Open | — |
| X038 | Burn Chroma | Open | — |
| X039 | Chroma Leaks | Open | — |
| X040 | Cross Zoom | Partial | Zoom |
| X041 | Directional Blur | Open | — |
| X042 | Flare | Open | — |
| X043 | Flash | Partial | Flash |
| X044 | Glow | Open | — |
| X045 | Lens Blur | Open | — |
| X046 | Light Leak | Open | — |
| X047 | Light Sweep | Open | — |
| X048 | Phosphor | Open | — |
| X049 | Radial Blur | Open | — |
| X050 | Ray | Open | — |
| X051 | Solarize | Open | — |
| X052 | Stripe | Open | — |
| X053 | Zoom Blur | Open | — |
| X054 | 3D Roll | Open | — |
| X055 | Film Roll | Open | — |
| X056 | Push | Partial | Slide |
| X057 | Roll | Open | — |
| X058 | Slide | Partial | Slide |
| X059 | Split | Open | — |
| X060 | Stretch | Open | — |
| X061 | Whip | Open | — |
| X062 | Motion Camera | Open | — |
| X063 | Motion Tween | Open | — |
| X064 | Shape Dissolve | Open | — |
| X065 | Shape Flow | Open | — |
| X066 | Text Animator | Open | — |
| X067 | Typewriter | Open | — |
| X068 | 3D Spin | Open | — |
| X069 | 3D Spinback | Open | — |
| X070 | Frame | Open | — |
| X071 | Louver | Partial | Blinds |
| X072 | Mirror | Open | — |
| X073 | Page Peel | Open | — |
| X074 | Slice | Open | — |
| X075 | Wave | Open | — |
| X076 | Clock Wipe | Open | — |
| X077 | Linear Wipe | Partial | Directional wipes |
| X078 | Neon Wipe | Open | — |
| X079 | Panel Wipe | Open | — |
| X080 | Plateau Wipe | Open | — |
| X081 | Radial Wipe | Open | — |
| X082 | Soft Wipe | Open | — |
| X083 | Star Wipe | Open | — |
| X084 | Stretch Wipe | Open | — |

### Animation presets · 9 entries

| ID | Reference | State | Closest control |
| --- | --- | --- | --- |
| AN001 | Pull Motion Impacts | Open | — |
| AN002 | Block Motion Impacts | Open | — |
| AN003 | Travel Motion Impacts | Open | — |
| AN004 | Spin Motion Impacts | Open | — |
| AN005 | Flip Motion Impacts | Open | — |
| AN006 | Spring Motion Impacts | Open | — |
| AN007 | Pop Motion Impacts | Open | — |
| AN008 | Fold Motion Impacts | Open | — |
| AN009 | Typewriter Impacts | Open | — |

## Shortcut audit

Track each command separately from its keyboard binding. Partial rows identify a local binding or related shortcut. Review rows need a panel-level check before 0.19. The desktop reference includes macOS keys outside FRAME’s Windows scope.

| ID | Context | Command | State | FRAME key or follow-up |
| --- | --- | --- | --- | --- |
| K001 | File menu | New Project … | Partial | Ctrl+N |
| K002 | File menu | New Sequence… | Review | Check focus and binding |
| K003 | File menu | Open Project... | Partial | Ctrl+O |
| K004 | File menu | Close | Review | Check focus and binding |
| K005 | File menu | Close Project | Review | Check focus and binding |
| K006 | File menu | Save | Partial | Ctrl+S |
| K007 | File menu | Save As... | Partial | Ctrl+Shift+S |
| K008 | File menu | Save a Copy... | Review | Check focus and binding |
| K009 | File menu | Import from Media Browser | Review | Check focus and binding |
| K010 | File menu | Import... | Partial | Ctrl+I |
| K011 | File menu | Export Media | Partial | Ctrl+E |
| K012 | File menu | Send to Media Encoder | Review | Check focus and binding |
| K013 | File menu | Get Media File Properties for Selection... | Review | Check focus and binding |
| K014 | File menu | Exit | Review | Check focus and binding |
| K015 | Edit menu | Undo | Partial | Ctrl+Z |
| K016 | Edit menu | Redo | Partial | Ctrl+Y |
| K017 | Edit menu | Cut | Review | Check focus and binding |
| K018 | Edit menu | Copy | Review | Check focus and binding |
| K019 | Edit menu | Paste | Review | Check focus and binding |
| K020 | Edit menu | Paste Attributes | Review | Check focus and binding |
| K021 | Edit menu | Clear | Review | Check focus and binding |
| K022 | Edit menu | Ripple Delete | Review | Check focus and binding |
| K023 | Edit menu | Duplicate | Partial | Ctrl+D |
| K024 | Edit menu | Select All | Review | Check focus and binding |
| K025 | Edit menu | Deselect All | Review | Check focus and binding |
| K026 | Edit menu | Find... | Review | Check focus and binding |
| K027 | Edit menu | Edit Original | Review | Check focus and binding |
| K028 | Edit menu | Keyboard Shortcuts | Review | Check focus and binding |
| K029 | Clip menu | Make Subclip... | Review | Check focus and binding |
| K030 | Clip menu | Audio Channels... | Review | Check focus and binding |
| K031 | Clip menu | Audio Gain… | Review | Check focus and binding |
| K032 | Clip menu | Speed/Duration... | Review | Check focus and binding |
| K033 | Clip menu | Insert | Review | Check focus and binding |
| K034 | Clip menu | Overwrite | Review | Check focus and binding |
| K035 | Clip menu | Enable | Review | Check focus and binding |
| K036 | Clip menu | Link | Review | Check focus and binding |
| K037 | Clip menu | Group | Review | Check focus and binding |
| K038 | Clip menu | Ungroup | Review | Check focus and binding |
| K039 | Sequence menu | Render Effects In to Out | Review | Check focus and binding |
| K040 | Sequence menu | Match Frame | Review | Check focus and binding |
| K041 | Sequence menu | Reverse Match Frame | Review | Check focus and binding |
| K042 | Sequence menu | Add Edit | Partial | S |
| K043 | Sequence menu | Add Edit to All Tracks | Review | Check focus and binding |
| K044 | Sequence menu | Trim Edit | Review | Check focus and binding |
| K045 | Sequence menu | Extend Selected Edit to Playhead | Review | Check focus and binding |
| K046 | Sequence menu | Apply Video Transition | Review | Check focus and binding |
| K047 | Sequence menu | Apply Audio Transition | Review | Check focus and binding |
| K048 | Sequence menu | Apply Default Transitions to Selection | Review | Check focus and binding |
| K049 | Sequence menu | Lift | Review | Check focus and binding |
| K050 | Sequence menu | Extract | Review | Check focus and binding |
| K051 | Sequence menu | Zoom In | Partial | + |
| K052 | Sequence menu | Zoom Out | Partial | − |
| K053 | Sequence menu | Next in Sequence | Review | Check focus and binding |
| K054 | Sequence menu | Previous in Sequence | Review | Check focus and binding |
| K055 | Sequence menu | Snap in Timeline | Partial | N |
| K056 | Sequence menu | Make Subsequence | Review | Check focus and binding |
| K057 | Sequence menu | Add new caption track | Review | Check focus and binding |
| K058 | Sequence menu | Add caption at playhead | Review | Check focus and binding |
| K059 | Sequence menu | Go to the next caption segment | Review | Check focus and binding |
| K060 | Sequence menu | Go to the previous caption segment | Review | Check focus and binding |
| K061 | Markers menu | Mark In | Partial | I in Source |
| K062 | Markers menu | Mark Out | Partial | O in Source |
| K063 | Markers menu | Mark Clip | Review | Check focus and binding |
| K064 | Markers menu | Mark Selection | Review | Check focus and binding |
| K065 | Markers menu | Go to In | Review | Check focus and binding |
| K066 | Markers menu | Go to Out | Review | Check focus and binding |
| K067 | Markers menu | Clear In | Review | Check focus and binding |
| K068 | Markers menu | Clear Out | Review | Check focus and binding |
| K069 | Markers menu | Clear In and Out | Review | Check focus and binding |
| K070 | Markers menu | Add Marker | Partial | Ctrl+M |
| K071 | Markers menu | Go to Next Marker | Partial | Shift+Down |
| K072 | Markers menu | Go to Previous Marker | Partial | Shift+Up |
| K073 | Markers menu | Clear Selected Marker | Review | Check focus and binding |
| K074 | Markers menu | Clear All Markers | Review | Check focus and binding |
| K075 | Graphics and Titles menu | Text | Review | Check focus and binding |
| K076 | Graphics and Titles menu | Rectangle | Review | Check focus and binding |
| K077 | Graphics and Titles menu | Ellipse | Review | Check focus and binding |
| K078 | Graphics and Titles menu | Bring to Front | Review | Check focus and binding |
| K079 | Graphics and Titles menu | Bring Forward | Review | Check focus and binding |
| K080 | Graphics and Titles menu | Send Backward | Review | Check focus and binding |
| K081 | Graphics and Titles menu | Send to Back | Review | Check focus and binding |
| K082 | Graphics and Titles menu | Select Next Layer | Review | Check focus and binding |
| K083 | Graphics and Titles menu | Select Previous Layer | Review | Check focus and binding |
| K084 | Window menu | All Panels | Review | Check focus and binding |
| K085 | Window menu | Assembly | Review | Check focus and binding |
| K086 | Window menu | Audio | Review | Check focus and binding |
| K087 | Window menu | Captions and Graphics | Review | Check focus and binding |
| K088 | Window menu | Color | Review | Check focus and binding |
| K089 | Window menu | Editing | Review | Check focus and binding |
| K090 | Window menu | Effects | Review | Check focus and binding |
| K091 | Window menu | Essential | Review | Check focus and binding |
| K092 | Window menu | Learning | Review | Check focus and binding |
| K093 | Window menu | Reset to Saved Layout | Review | Check focus and binding |
| K094 | Window menu | Maximize Frame | Review | Check focus and binding |
| K095 | Window menu | Audio Clip Mixer | Review | Check focus and binding |
| K096 | Window menu | Audio Track Mixer | Review | Check focus and binding |
| K097 | Window menu | Effect Controls | Review | Check focus and binding |
| K098 | Window menu | Effects | Review | Check focus and binding |
| K099 | Window menu | Media Browser | Review | Check focus and binding |
| K100 | Window menu | Program Monitor | Review | Check focus and binding |
| K101 | Window menu | Projects | Review | Check focus and binding |
| K102 | Window menu | Source Monitor | Review | Check focus and binding |
| K103 | Window menu | Timeline | Review | Check focus and binding |
| K104 | Audio Track Mixer panel | Show/Hide Tracks | Review | Check focus and binding |
| K105 | Audio Track Mixer panel | Loop | Review | Check focus and binding |
| K106 | Audio Track Mixer panel | Meter Input(s) Only | Review | Check focus and binding |
| K107 | Effect Controls panel | Remove Selected Effect | Review | Check focus and binding |
| K108 | Effect Controls panel | Loop During Audio-Only Playback | Review | Check focus and binding |
| K109 | Effects panel | New Custom Bin | Review | Check focus and binding |
| K110 | Effects panel | Delete Custom Item | Review | Check focus and binding |
| K111 | History panel | Step Backward | Review | Check focus and binding |
| K112 | History panel | Step Forward | Review | Check focus and binding |
| K113 | History panel | Delete | Review | Check focus and binding |
| K114 | Media Browser panel | Open in Source Monitor | Review | Check focus and binding |
| K115 | Media Browser panel | Select Directory List | Review | Check focus and binding |
| K116 | Media Browser panel | Select Media List | Review | Check focus and binding |
| K117 | Metadata panel | Loop | Review | Check focus and binding |
| K118 | Metadata panel | Play | Review | Check focus and binding |
| K119 | Program Monitor panel | Show Rulers | Review | Check focus and binding |
| K120 | Program Monitor panel | Show Guides | Review | Check focus and binding |
| K121 | Program Monitor panel | Snap in Program Monitor | Review | Check focus and binding |
| K122 | Program Monitor panel | Lock Guides | Review | Check focus and binding |
| K123 | Program Monitor panel | Nudge Selected Object up by five frames | Review | Check focus and binding |
| K124 | Program Monitor panel | Nudge Selected Object right by five frames | Review | Check focus and binding |
| K125 | Program Monitor panel | Nudge Selected Object left by five frames | Review | Check focus and binding |
| K126 | Program Monitor panel | Nudge Selected Object down by five frames | Review | Check focus and binding |
| K127 | Program Monitor panel | Nudge Selected Object up by one frame | Review | Check focus and binding |
| K128 | Program Monitor panel | Nudge Selected Object right by one frame | Review | Check focus and binding |
| K129 | Program Monitor panel | Nudge Selected Object left by one frame | Review | Check focus and binding |
| K130 | Program Monitor panel | Nudge Selected Object down by one frame | Review | Check focus and binding |
| K131 | Project panel | New Bin | Review | Check focus and binding |
| K132 | Project panel | Delete | Review | Check focus and binding |
| K133 | Project panel | List | Review | Check focus and binding |
| K134 | Project panel | Icon | Review | Check focus and binding |
| K135 | Project panel | Hover Scrub | Review | Check focus and binding |
| K136 | Project panel | Delete Selection with Options | Review | Check focus and binding |
| K137 | Project panel | Extend Selection Down | Review | Check focus and binding |
| K138 | Project panel | Extend Selection Left | Review | Check focus and binding |
| K139 | Project panel | Extend Selection Right | Review | Check focus and binding |
| K140 | Project panel | Extend Selection Up | Review | Check focus and binding |
| K141 | Project panel | Move Selection Down | Review | Check focus and binding |
| K142 | Project panel | Move Selection End | Review | Check focus and binding |
| K143 | Project panel | Move Selection Home | Review | Check focus and binding |
| K144 | Project panel | Move Selection Left | Review | Check focus and binding |
| K145 | Project panel | Move Selection Page Down | Review | Check focus and binding |
| K146 | Project panel | Move Selection Page Up | Review | Check focus and binding |
| K147 | Project panel | Move Selection Right | Review | Check focus and binding |
| K148 | Project panel | Move Selection Up | Review | Check focus and binding |
| K149 | Project panel | Next Column Field | Review | Check focus and binding |
| K150 | Project panel | Next Row Field | Review | Check focus and binding |
| K151 | Project panel | Open in Source Monitor | Review | Check focus and binding |
| K152 | Project panel | Previous Column Field | Review | Check focus and binding |
| K153 | Project panel | Previous Row Field | Review | Check focus and binding |
| K154 | Project panel | Thumbnail Size Next | Review | Check focus and binding |
| K155 | Project panel | Thumbnail Size Previous | Review | Check focus and binding |
| K156 | Project panel | Toggle View | Review | Check focus and binding |
| K157 | Project panel | Zoom In | Review | Check focus and binding |
| K158 | Project panel | Zoom Out | Review | Check focus and binding |
| K159 | Timeline panel | Clear Selection | Review | Check focus and binding |
| K160 | Timeline panel | Decrease Audio Tracks Height | Review | Check focus and binding |
| K161 | Timeline panel | Decrease Video Tracks Height | Review | Check focus and binding |
| K162 | Timeline panel | Increase Audio Tracks Height | Review | Check focus and binding |
| K163 | Timeline panel | Increase Video Tracks Height | Review | Check focus and binding |
| K164 | Timeline panel | Nudge Clip Selection Left Five Frames | Review | Check focus and binding |
| K165 | Timeline panel | Nudge Clip Selection Left One Frame | Review | Check focus and binding |
| K166 | Timeline panel | Nudge Clip Selection Right Five Frames | Review | Check focus and binding |
| K167 | Timeline panel | Nudge Clip Selection Right One Frame | Review | Check focus and binding |
| K168 | Timeline panel | Ripple Delete | Review | Check focus and binding |
| K169 | Timeline panel | Set Work Area Bar In Point | Review | Check focus and binding |
| K170 | Timeline panel | Set Work Area Bar Out Point | Review | Check focus and binding |
| K171 | Timeline panel | Show Next Screen | Review | Check focus and binding |
| K172 | Timeline panel | Show Previous Screen | Review | Check focus and binding |
| K173 | Timeline panel | Slide Clip Selection Left Five Frames | Review | Check focus and binding |
| K174 | Timeline panel | Slide Clip Selection Left One Frame | Review | Check focus and binding |
| K175 | Timeline panel | Slide Clip Selection Right Five Frames | Review | Check focus and binding |
| K176 | Timeline panel | Slide Clip Selection Right One Frame | Review | Check focus and binding |
| K177 | Timeline panel | Slip Clip Selection Left Five Frames | Review | Check focus and binding |
| K178 | Timeline panel | Slip Clip Selection Left One Frame | Review | Check focus and binding |
| K179 | Timeline panel | Slip Clip Selection Right Five Frames | Review | Check focus and binding |
| K180 | Timeline panel | Slip Clip Selection Right One Frame | Review | Check focus and binding |

## Linked documentation backlog

The supplied directory groups links to external guides. Titles below identify groups awaiting review. Linked pages have not been independently audited. Each review should add any missing operations above with tests and a release target.

| ID | Topic | State |
| --- | --- | --- |
| R001 | Desktop / Whats New | Review |
| R002 | Get Started / Technical Requirements | Review |
| R003 | Get Started / Download And Install | Review |
| R004 | Get Started / Preferences And Settings | Review |
| R005 | Get Started / Set Up Accessibility Features | Review |
| R006 | Get Started / Keyboard Shortcuts | Review |
| R007 | Get Started / Set Up Directx Hdr For Windows | Review |
| R008 | Get Started / Use Touch And Gesture Controls | Review |
| R009 | Get Started / Tour The Workspace | Review |
| R010 | Get Started / Customize The Project Panel | Review |
| R011 | Get Started / Source And Program Monitor Adjustments | Review |
| R012 | Organize Media / Create Projects | Review |
| R013 | Organize Media / Import Files | Review |
| R014 | Organize Media / File Organization | Review |
| R015 | Organize Media / Apply Labeling | Review |
| R016 | Organize Media / Transfer Files | Review |
| R017 | Organize Media / Ingest Proxy Workflow | Review |
| R018 | Organize Media / Edit Metadata | Review |
| R019 | Edit Projects / Intro To Editing | Review |
| R020 | Edit Projects / Edit Video Using Text Based Editing | Review |
| R021 | Edit Projects / Trim Clips | Review |
| R022 | Edit Projects / Change Clip Speed | Review |
| R023 | Edit Projects / Change Clip Sequence | Review |
| R024 | Edit Projects / Modify Clip Properties | Review |
| R025 | Edit Projects / Set Up Multi Camera Sequences For Editing | Review |
| R026 | Edit Projects / Compare Edits To Source Clips | Review |
| R027 | Edit Projects / Correct Mistakes | Review |
| R028 | Edit Projects / Edit Vr Content | Review |
| R029 | Edit Projects / Edit With Generative Ai | Review |
| R030 | Edit Projects / Edit Nested Sequences | Review |
| R031 | Add Text Images / Use Motion Graphics Templates | Review |
| R032 | Add Text Images / Stylize Text | Review |
| R033 | Add Text Images / Insert Images And Graphics | Review |
| R034 | Add Text Images / Draw Objects | Review |
| R035 | Add Text Images / Align And Distribute Objects | Review |
| R036 | Add Text Images / Insert Captions | Review |
| R037 | Add Video Effects / Types Of Effects | Review |
| R038 | Add Video Effects / Apply Video Effects | Review |
| R039 | Add Video Effects / Effects And Transitions Library | Review |
| R040 | Add Video Effects / Control Effects And Transitions Using Keyframes | Review |
| R041 | Add Video Effects / Create Masks And Composites | Review |
| R042 | Add Video Effects / Commonly Used Effects | Review |
| R043 | Add Video Effects / Apply Video Transitions | Review |
| R044 | Add Video Effects / Work With Masks | Review |
| R045 | Add Video Effects / Work With Composites | Review |
| R046 | Add Audio Effects / Basic Audio Editing | Review |
| R047 | Add Audio Effects / Advanced Audio Techniques | Review |
| R048 | Add Audio Effects / Adjust Volume And Levels | Review |
| R049 | Add Audio Effects / Apply Audio Effects | Review |
| R050 | Add Audio Effects / Apply Audio Transitions | Review |
| R051 | Add Audio Effects / Use Adobe Stock Audio | Review |
| R052 | Correct Color / Color Correction Fundamentals | Review |
| R053 | Correct Color / Add Color Effects | Review |
| R054 | Correct Color / Set Up Color Management | Review |
| R055 | Correct Color / Color Mode Fundamentals | Review |
| R056 | Render And Export / Render Sequences For Playback | Review |
| R057 | Render And Export / Export Files | Review |
| R058 | Render And Export / Stream Video | Review |
| R059 | Collaborate With Others / Collaborate Using Team Projects | Review |
| R060 | Collaborate With Others / Share For Review Using Frame Io | Review |
| R061 | Collaborate With Others / Collaborate Using Creative Cloud Libraries | Review |
| R062 | Collaborate With Others / Collaborate Using Productions | Review |
| R063 | Desktop / Collaborate With Others | Review |
| R064 | Desktop / Premiere Ai Assistant | Review |
| R065 | Troubleshooting / Limitations And Known Issues | Review |
| R066 | Troubleshooting / Media Issues | Review |
| R067 | Troubleshooting / Crash Issues | Review |
| R068 | Troubleshooting / Preferences And Settings Issues | Review |
| R069 | Troubleshooting / Export Issues | Review |
| R070 | Troubleshooting / Audio Issues | Review |
| R071 | Troubleshooting / Playback Issues | Review |
| R072 | Desktop / Use Premiere With Other Apps | Review |
| R073 | Use Premiere With Other Apps / Working With Other Adobe Applications | Review |
