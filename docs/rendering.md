# Web rendering: High and Classic

Menu, Settings, **Graphics**. Both keep the painted PSX textures with square texels. Display only: no rule, hash or record changes.

**Classic** is the look before 2026-12-23: the PSX figure shader and flat-lit terrain. Backup of that code: commit
`03f91ca` (a tag push was refused by the cloud session's git proxy, so there is no remote tag).

**High** (`web/src/high.ts`):

| Asked for | What is there | Limit |
| --- | --- | --- |
| HDRI image lighting | An HDR sky generated in code (overcast, low sun), prefiltered and used for light and reflections | Not a photographed HDRI |
| PBR with normal and roughness maps | Every lit surface; maps derived from the painted textures, grain for unpainted pieces | Derived, not authored, maps |
| Contact shadows | Soft sun shadow map and screen-space ambient occlusion | |
| Atmosphere | Exponential haze | No volumetrics |
| Reflections | Image-based reflection of the sky, by roughness | No mirroring of nearby objects (no screen-space or planar reflections) |
| Tone mapping | ACES filmic | |
| Bloom | Low strength, bright things only | |
| Temporal anti-aliasing | Jittered frames, history followed by velocity, clamped to neighbouring colours | |
| Velocity motion blur | Velocity pass for camera and moving objects, capped short | A skinned limb's own swing is not tracked |
| Other | Vignette, fine film grain | |

The PSX shader's vertex wobble, affine texture warp and colour stepping are Classic only.

Shadows and velocities are redrawn only while something moves. The default is High, except on a touch screen or where the
browser draws in software.

## Performance

**Measure graphics cost** (in the same Settings) draws the table now on screen 40 times in each mode, with the view
drifting, waits for the graphics chip each frame, and says milliseconds a frame. Under 16.7 ms holds 60 fps.

| Machine | Classic | High |
| --- | --- | --- |
| Cloud test machine, software drawing (no graphics chip), 1366 x 768, 2026-12-23 | 114 ms | 439 ms |
| Jason's PC | not measured yet | not measured yet |

The software figures say High does about four times the work there. They do not say what a graphics chip will do.
