# FRAME 0.8.2 and the Premiere 27.0.1 manual

Scope is the supplied desktop manual and the editor source. This is a capability comparison, not an independent test of Premiere or a claim of equivalent rendering. The reference directory links were not audited individually.

## FRAME advantages in this comparison

The manual does not document FRAME’s local MCP contract. A client can read project revisions, request rendered frames, submit atomic batches, inspect curve values, track a region, retrieve its coordinates and apply the results as editable keys. Whisper captions and rendering run locally after setup. FFmpeg is installed separately. These are specific FRAME workflows. The manual cannot establish their absence from every Premiere extension or integration.

## Workflow coverage

| Manual area | Available or related | Remaining work |
|---|---|---|
| First edit | Cutaway, source patching, nearest-preset source matching, title and music workflow | Fractional rate matching and automatic ducking |
| Panels | Bin, dual or single Source and Program monitors, timeline, inspector and effect controls | Docking, scopes, history panel and workspaces |
| Tools | Selection, split, roll, ripple, slip, slide, stretch and title tools | Track selection, freehand graphics, Remix, generative extension and object segmentation |
| Timeline | Snap, markers, trims, mute, sync locks, linked A/V pairs and dynamic tracks | Solo, record, multi-clip groups and independent edit locks |
| Rendering and playback | Native Direct3D 11 motion compositing, CPU fallback, memory cache, read-ahead and MCP playback counters, selectable H.264 preview proxies | GPU decoding, disk preview files and wider GPU effect coverage |
| Monitors | Dual monitors, paired PNG comparisons over MCP, I/O marks, frame stepping, cut navigation, playback, preview PNG over MCP and range edits | Loop ranges, wipe comparison and safe margins |
| Media | Import, hierarchical bins, search, offline status, file and folder relink, proxies, thumbnails, waveform and file metadata | Verified ingest verification and metadata editing |
| Advanced editing | Speed, opacity, keyframes, overwrite, insert, eight-level editable nests, live 2–8 camera grid and audio offset and drift estimation | Clock drift correction, timecode sync, time remapping and text-based cuts |
| Effects and masks | Motion curves, layer effects, tracked rectangle blur | Arbitrary mask shapes, effect order, blending modes, matte routing and stabilization |
| Color | Contrast, saturation, warmth, brightness and presets | Color space management, HDR, scopes, LUTs, secondary corrections and curves |
| Sound | Clip gain curves, fades, mixing, silence cuts and output limiter | Mixer buses, routing, EQ, reverb, audio repair and loudness targets |
| Graphics and captions | Editable titles and local automatic captions | Dedicated subtitle tracks, caption sidecars, shapes and template authoring |
| Plugins | MCP controls the editor externally | No Adobe plugin host, After Effects link, VST hosting or extension marketplace |
| Export | MP4 H.264/AAC at 720, 1080 and 2160 short edge with NVENC or CPU | Codec profiles, bitrate choices, queue, stems, HDR, alpha and interchange |
| Troubleshooting | Two-generation recovery, renderer diagnostics, RAM cache management and validation errors | Media diagnostics and crash reporting |
| Video effects | See inventory below | Many specialized effects remain |
| Video transitions | 14 styles including geometric reveals | Specialized transitions remain |
| Animation presets | Manual keyframe curves | No matching named animation preset library |
| Shortcut atlas | Core editing shortcuts plus precision menu | Custom shortcut mapping and most panel-specific commands |
| Documentation directory | Local Windows desktop workflows | Adobe cloud collaboration, Productions, review, libraries, VR, generative tools and integrations |

## Suggested implementation order

See the [roadmap](ROADMAP.md) for current priorities and the [matrix](FEATURE_MATRIX.md) for individual status.

1. Version 0.7 added simultaneous Source and Program views and variable sequence presets, following v0.4 source marks, linked A/V pairs, sync locks and dynamic tracks. Exact fractional rates and custom raster sizes remain open.
2. Version 0.8 added bins, relink, proxies, reusable nested sequences and multicam with manual sync. Version 0.8.1 adds bin trees, recursive search, batch proxies, deeper nests, audio sync and live monitoring.
3. Color scopes, LUTs, audio processors, caption exchange and expanded export.
4. Shape masks, stabilization, effect stacks and further transitions.
5. Collaboration and plugin interfaces. Adobe-hosted services need separate access and compatibility work.

## Catalog index

A related control may only approximate the named feature. A dash means no direct counterpart identified. Counts refer to named catalog rows, not the whole application.

### Video effects · 100 entries

| Manual name | Related FRAME control |
|---|---|
| Bokeh Blur | — |
| Channel Blur | — |
| Compound Blur | — |
| Directional Blur | — |
| Focus Blur | — |
| Gaussian Blur | Blur |
| Radial Blur | — |
| Reduce Interlace Flicker | — |
| Sharpen | Sharpen |
| Unsharp Mask | Sharpen approximation |
| Zoom Blur | — |
| ASC CDL | — |
| Alpha Adjust | Opacity |
| Black & White | Saturation zero |
| Brightness & Contrast | Brightness and contrast |
| Color Mixer | — |
| Color Pass | — |
| Color Replace | — |
| Gamma Correction | — |
| Gradient Tint | — |
| Hue / Saturation | Saturation only |
| Invert | Invert |
| Levels | — |
| Lumetri Color | — |
| ProcAmp | — |
| Tint | — |
| Video Limiter | — |
| Vignette | Vignette |
| Corner Pin | — |
| Lens Distortion | — |
| Magnify | — |
| Mirror | Whole-layer flip only |
| Spherize | — |
| Turbulent Displace | — |
| Twirl | — |
| Warp Stabilizer | — |
| Wave Warp | — |
| 4-Color Gradient | — |
| Fill | — |
| Gradient | — |
| VR Blur | — |
| VR Chromatic Aberration | — |
| VR Color Gradients | — |
| VR De-Noise | — |
| VR Digital Glitch | — |
| VR Fractal Noise | — |
| VR Glow | — |
| VR Plane to Sphere | — |
| VR Projection | — |
| VR Rotate Sphere | — |
| VR Sharpen | — |
| Color Key | — |
| Extract | — |
| Logo Cutout | — |
| Luma Key | — |
| Track Matte Key | — |
| Ultra Key | — |
| Echo Glow | — |
| Edge Glow | — |
| Glint | — |
| Lens Flare | — |
| Light Leaks | — |
| Lighting Effects | — |
| RGB Split | — |
| Volumetric Rays | — |
| Wonder Glow | — |
| Noise | Grain |
| Basic 3D | — |
| Bevel Alpha | — |
| Drop Shadow | — |
| Long Shadow | — |
| Mosaic | Pixelate |
| Brush Strokes | — |
| Find Edges | — |
| Posterize | — |
| Roughen Edges | — |
| Strobe Light | — |
| Emboss | — |
| Bevel & Emboss | — |
| Posterize Time | — |
| 3D Rotate | — |
| Spin | Rotation curve |
| Spacer | — |
| Shrink | Zoom curve |
| Move | X/Y curves |
| Grow | Zoom curve |
| Wiggle | Shake |
| Camera Shake | Shake |
| Auto Reframe | — |
| Offset | — |
| Transform | Position, rotation, zoom, opacity |
| Horizontal Flip | Flip X |
| Vertical Flip | Flip Y |
| Auto Align | — |
| Cineon Converter | — |
| Metadata & Timecode Burn-in | — |
| Motion Tile | — |
| Rounded Crop | — |
| Simple Text | Title |
| Stroke | — |

### Video transitions · 84 entries

| Manual name | Related FRAME control |
|---|---|
| Block Motion | — |
| Flip Motion | — |
| Fold Motion | — |
| Pop Motion | — |
| Pull Motion | — |
| Spin Motion | Spin |
| Spring Motion | — |
| Travel Motion | — |
| Additive Dissolve | — |
| Blur Dissolve | — |
| Burn Alpha | — |
| Cross Dissolve | Dissolve |
| Dip To Black | Dip black |
| Dip To Color | — |
| Dip To White | Flash approximation |
| Film Dissolve | — |
| Luma Fade | — |
| Morph Cut | — |
| Mosaic | — |
| Chaos | — |
| Earthquake | — |
| Flicker | — |
| Glass | — |
| Glitch | — |
| Grunge | — |
| Kaleidoscope | — |
| Liquid Distortion | — |
| TV Power | — |
| VHS Damage | — |
| VR Chroma Leaks | — |
| VR Gradient Wipe | — |
| VR Iris Wipe | — |
| VR Light Leaks | — |
| VR Light Rays | — |
| VR Mobius Zoom | — |
| VR Random Blocks | — |
| VR Spherical Blur | — |
| Burn Chroma | — |
| Chroma Leaks | — |
| Cross Zoom | Zoom |
| Directional Blur | — |
| Flare | — |
| Flash | Flash |
| Glow | — |
| Lens Blur | — |
| Light Leak | — |
| Light Sweep | — |
| Phosphor | — |
| Radial Blur | — |
| Ray | — |
| Solarize | — |
| Stripe | — |
| Zoom Blur | — |
| 3D Roll | — |
| Film Roll | — |
| Push | Slide |
| Roll | — |
| Slide | Slide |
| Split | — |
| Stretch | — |
| Whip | — |
| Motion Camera | — |
| Motion Tween | — |
| Shape Dissolve | — |
| Shape Flow | — |
| Text Animator | — |
| Typewriter | — |
| 3D Spin | — |
| 3D Spinback | — |
| Frame | — |
| Louver | Blinds |
| Mirror | — |
| Page Peel | — |
| Slice | — |
| Wave | — |
| Clock Wipe | — |
| Linear Wipe | Directional wipes |
| Neon Wipe | — |
| Panel Wipe | — |
| Plateau Wipe | — |
| Radial Wipe | — |
| Soft Wipe | — |
| Star Wipe | — |
| Stretch Wipe | — |

### Animation presets · 9 entries

| Manual name | Related FRAME control |
|---|---|
| Pull Motion Impacts | — |
| Block Motion Impacts | — |
| Travel Motion Impacts | — |
| Spin Motion Impacts | — |
| Flip Motion Impacts | — |
| Spring Motion Impacts | — |
| Pop Motion Impacts | — |
| Fold Motion Impacts | — |
| Typewriter Impacts | — |

