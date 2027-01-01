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

Everything on and round the table is put together from the named shapes of `client/assets/terrain/kit.glb` (both graphics
modes), modelled and painted by `tools/art/make_terrain.py` (bpy 5.1). `prepare.mjs` picks a rebuilt kit
up by itself. If the file does not load, plain boxes are drawn
(`dress.ts`).

- `sets.ts`: the ways a piece can be built, by class: 11 walls, 15 covers, 8 low floors, 10 rough grounds,
  9 towers, 8 platforms, 6 smokes. A set fills any footprint, L shapes too (`site.ts` finds the open sides and lays rows along
  them). Its `fits` may prefer a piece by its id (`grave-2` likes the graveyard); a new set only needs a new entry.
- `build.ts`: picks a set for every piece from its id and the table's layout, so both players and every redraw see the
  same table, and neighbours differ. The whole table is one mesh, one instanced mesh of sandbags, one of water and the
  smoke's points.
- `trench.ts`: the trenches, a whole network at a time (below).
- `theme.ts`: a table's land is mud, flooded, ash or scorched, also from its layout; the weather (below) lies over it.
  Water, snow and ash are decoration, never terrain. Classic's land is always mud.
- `scenery.ts`: the shelled country behind and beside the table; the front stays low so the view is open.

Decoration only: every piece stays inside the rules' footprint and height (a ladder, a wire belt and smoke stand a
little higher, `spare` in `build.ts`), and the pointer still lands on the same unseen boxes. Posts in Cover are open
inside, with a floor and stores, because models in Cover stand on the ground.

### Weather

Each match is clear (40%), rain (22%), snow (20%) or fog (18%): `skyOf` in `theme.ts` works it out from the match's own name, its
seed in hot-seat and its code online, so both players, every redraw and a rejoin agree and nothing is sent or recorded.
Settings, **Weather** turns it off (then the match is clear, for this player only); High contrast does too. `?weather=rain` (snow,
fog, clear) shows one kind. No rule reads any of it.

- Rain (`weather.ts`): darker shining ground with more puddles, pools on trench floors, splashes, mud prints and kicked mud.
- Snow: ground, spoil, sandbags, terrain tops and scenery are white, prints stay for the match; zone tints and labels are stronger.
- Fog: thin sheets of mist, evenly over the table and thicker beyond it, so it never looks like something that blocks sight. In weather
  the haze does not thicken as the camera stands back.
- Sounds (when on) are made in code: rain, and boots in mud or snow. High and Classic both show all of it; phones draw fewer drops.

### Air, wear and colour grade

- Ash, dust and a few embers drift on dry and foggy days, wisps rise from the shell holes round the table (Weather off stops these too).
  A smoke column that would stand between the camera and the table sinks away, so the table is clear from every side.
- `noise.ts`: in High, ground and terrain vary by place (light, rust, mud up the foot), so tiles do not show; `ground/relief.png`
  (Poly Haven, CC0) gives the painted mud its clods and cracks.
- High's haze (`high.ts`, "the air") cools with distance and lies thicker near the ground, starting past the table; `lid` in the theme
  is how evenly grey the sky is.
- High's grade (`grade` in the theme, `graded` in `high.ts`): earth is drained and tinted for each sky, with dark corners and grain; plain red,
  blue, gold and fire keep their colour, so team marks and zones stay readable. Phones get one setting inside the tone curve. High
  contrast has none. The curve under it is ACES: AgX washed out the darks and the reds, Neutral lost the terrain in the dark.

### Trenches

`trench.ts` joins every trench piece that touches another, whatever their depths, and draws the network as one: earth sides
with a lip, spoil trodden flat round it, a dark floor, then its works (one of six linings, posts, sandbags, duckboards, ladders).
Sides are offset from the joined outline and meet in mitres, so bends, junctions and joined rectangles have no seam and no
wall between. Depths come from the scene; where a shallower floor (a fire step) meets a deeper one there is a boarded riser.

- The hole and its lining lie **outside** the footprint, so a base against the side does not cut into them. The pointer
  lands on unseen surfaces that keep the rules' exact edges and floors.
- On the ground beside a trench, and on its floor, nothing is higher than a base is thick (0.06"): nothing there may look
  like cover. Nothing spans a trench, so a figure in one is never hidden from above. `terrain-check` tests both.
- Pieces called `parapet-` (a low sandbag lip) and `collapse-` (a fallen-in passage) have looks of their own in `sets.ts`.
- A zone's colour is laid down into a trench, fainter, rather than over it.

What a figure holds is kept out of the sides of a trench, the sandbags and the low walls (`web/src/anim/brink.ts` `overEdges`, `web/src/anim/body.ts` `over`): the end
that would go in is tipped up about the hand, no faster than an arm turns, then the hand is lifted and drawn back; a shield is only moved. It
begins before the edge is reached, holds at rest too, and costs nothing where no edge is near. The check measures it for twelve kits in every
motion: points of all it carries against the ground as it is drawn, its own body and the other's, the line of the shot, and how fast a weapon turns
(`--kits rifle,shield`, `--only out,in`; with `--shots <dir>` the worst moment of each from two sides, or `--watch 10` ten moments of the whole).

`node tools/web/trench-check.mjs` stages moves in, out and along a trench, shots over its edge and fights across it on the page's
own board (`--shots <folder>` for frames, `--deep 1.25`, `--figures`, `--classic`, `--close` for a near side view).

`node tools/web/terrain-check.mjs` dresses every map in `content/maps` and six made-up tables and checks footprint,
height and repeatability; `--maps <folder>` adds generated ones, `--shots <folder>` (with `--close`, `--turn`) takes
pictures, `--classic` draws Classic, `--sky rain` (snow, fog) puts weather over it.

What a frame costs (High, the whole table in view, 2026-12-23; the sun's shadow, redrawn only when something moves,
doubles the triangles). Before is the same check on the old dressing code.

| Table | Draw calls before | after | Triangles before | after |
|---|---|---|---|---|
| ruined-village (9 pieces) | 67 | 36 | 180,000 | 191,000 |
| trench-warfare (11) | 56 | 39 | 146,000 | 204,000 |
| great-war (12) | 54 | 40 | 132,000 | 212,000 |
| supply-raid (9) | 62 | 36 | 187,000 | 220,000 |
| made-3 (36) | 117 | 39 | 321,000 | 275,000 |
| made-6 (36) | 117 | 38 | 318,000 | 300,000 |
