# Web rendering: High and Classic

Menu, Settings, **Graphics**. Both keep the painted PSX textures with square texels. Display only: no rule, hash or record changes.

**Classic** is the look before 2026-12-23: the PSX figure shader and flat-lit terrain. Backup of that code: commit
`03f91ca` (a tag push was refused by the cloud session's git proxy, so there is no remote tag).

**High** (`web/src/high.ts`):

| Asked for | What is there | Limit |
| --- | --- | --- |
| HDRI image lighting | A photographed overcast sky (Poly Haven, CC0, `web/art/`), turned to the shadow sun, graded brown, shown behind the table fading into the haze, prefiltered and used for light and reflections; a generated sky stands in until it loads or if it cannot | The shadow sun stands higher than the photograph's brightest cloud; reflections use a gentler grade than the sky you see |
| PBR with normal and roughness maps | Every lit surface; maps derived from the painted textures, grain for unpainted pieces | Derived, not authored, maps |
| Contact shadows | Soft sun shadow map and screen-space ambient occlusion | |
| Atmosphere | Exponential haze | No volumetrics |
| Reflections | Image-based reflection of the sky, by roughness | No mirroring of nearby objects (no screen-space or planar reflections) |
| Tone mapping | ACES filmic | |
| Bloom | Low strength, bright things only | |
| Temporal anti-aliasing | Jittered frames, history followed by velocity, clamped to neighbouring colours | |
| Velocity motion blur | Velocity pass for camera and moving objects, capped short | A skinned limb's own swing is not tracked |
| Depth of field | Aim view only, fading with it: sharp at the target, soft beyond, the shooter's shoulder slightly soft; no cost otherwise | Gathered at half size; no bokeh shapes |
| Other | Vignette, fine film grain | |

**Phone tier** (High on a touch screen, `phoneTier` in `high.ts`): the same sky, materials, glow and sun shadow, drawn
straight to the screen. No velocity, occlusion, anti-aliasing, motion blur, bloom or depth of field passes, no derived normal
and roughness maps, a 1024 px shadow map with plain filtering.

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
| Jason's phone, 2026-12-23 | 15.2 ms | 24.1 ms |

The software figures say High does about four times the work there. They do not say what a graphics chip will do.
Jason's phone times are for the full High, before the phone tier; the tier has not been timed on a phone.

Phone-shaped page (390 x 844 touch, pixel ratio 1.5), software drawing, on a heavily loaded 4-core machine (2026-12-23):
compare the columns with each other, not with other rows.

| | Classic | High |
| --- | --- | --- |
| Before the phone tier | 287 ms | 1089 ms |
| Phone tier | 210 ms | 541 ms |

Per pass, full High there (ms a frame): scene and shadows 513, anti-aliasing 168, motion blur 98, velocity 97, bloom 80,
occlusion 42, tone, vignette and grain 40. The phone tier keeps only the first.

## Terrain kit

Ruins, sandbags, broken ground, towers, and the near ruins and dead trees round the table are modelled pieces from
`client/assets/terrain/kit.glb` (both graphics modes). `tools/art/make_terrain.py` builds it in Blender (bpy 5.1) and
paints its textures; `web/src/kit.ts` loads it and joins what is placed into one mesh a terrain piece; `web/src/dress.ts`
places it. Decoration only: pieces stay inside the rules' footprint and height (as before, a tower's rail and ladder and
the wire on low ground stand a little higher), and the pointer still lands on the same unseen boxes. Posts of sandbags are
hollow, because models in Cover stand on the ground. If the file does not load, the plain boxes are drawn.

After rebuilding the kit, delete `web/.assets-cache/terrain/kit.glb` so `prepare.mjs` copies the new one.
