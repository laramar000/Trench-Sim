# The animation suite

How the battlefield's figures move, how good each motion is today, and how to make it better. The owner's aim: a grim,
grounded suite, quality over quantity, where **only motions graded 8 or more out of 10 stay** (the owner
lowered the bar from 9 on 2026-12-24; the grading stays just as strict). Phase 1 (2026-12-24) looked
at everything, graded it, and built the system the rest is made on. It did not try to raise the grades: **no motion was at
8 then** (section 2 has the grades now).

Only the web page is animated (`web/src/anim`). Animation is decorative: it never changes a rule, a path, a die, a hash or
when a result is known. Everything it plays comes from the server's events.

## 1. The bench: looking at motions

`node tools/web/anim-bench.mjs <mode>` stages any motion on any figure in headless Chromium, through the page's own code.
The scenes are in `web/dev/scenes.ts`. It needs `web/public` filled (`node web/scripts/prepare.mjs <published host>`).

| Mode | Gives |
|---|---|
| `sheet <folder>` | a contact sheet a motion: a row a figure, frames left to right |
| `measure` | how far planted feet slide, how far soles sink, how far the mesh is pulled apart |
| `kit` | arms and carried weapons that cannot be seen, or hang off the body (`--pairs`) |
| `snap` | the worst jump of a joint between two frames (a pose that pops) |
| `record <file>`, `compare <file>` | every bone at 30 frames a second, and the same again after a change |
| `cost` | milliseconds a figure costs a frame |

Useful options: `--figures a,b` or `all`, `--motions walk,strike` or `all`, `--frames 12`, `--from 0.2 --to 0.6`, `--view 0..180`
(the side it is seen from), `--tag`. **Record before changing shared code, compare after**: what you did not mean to change
must be the same. `audit` looks for an animator's faults on the pose as played: a jump going in or out (SEAM), a planted foot that
hovers or sinks (HOVER, BELOW), hands that mirror each other (TWIN; right for a two-handed weapon) and every part at its quickest at
once (LOCKSTEP). `slide` cannot see the beast's soles; `audit` can. Look at the sheets too; numbers do not see a dull pose.

## 2. The audit

Graded from sheets of ten figures of every kind (rifle, pistol, shield, great hammer, heavy armour, robe, floating caster,
four legs, claws, the walking shrine), from two angles, and the measurements. 9 is a motion one would keep in a good
commercial tactics game.

| Motion | Grade | What is wrong |
|---|---|---|
| Standing (breathing) | 4 | One pose for ever; the breath can hardly be seen; no shift of weight, no look round |
| Walk, dash | 4 | Feet hold the ground well (slide under 0.06"), but it is a bounding squat at about 14 m/s; stiff torso; coats balloon; a walk and a dash are the same |
| Round a corner | 4 | The body does not turn to the new leg |
| Turning on the spot | 5 | Steps round, but quick and even, like a machine |
| Charge | 4 | Good lean; the attacker ends inside the victim |
| Charge that falls short | 3 | Stops dead |
| Blow | 5 to 6 | Bayonet and hammer read; the hips do little; the return is abrupt |
| Blow that misses | 3 | The weapon passes through; the defender does nothing |
| Shot from the shoulder | 6 | Clear aim and kick; no settling in, no breath held |
| Pistol, hip gun | 5 to 6, 5 | As above; the free hand idles |
| Cast, stone thrown for a shot | 3 to 4 | A shooter without a gun modelled throws a pebble; casts are one arm wave |
| Flame jet | 5 | Holds steady; no sweep, no brace against it |
| Throw | 5 | Fair wind-up; no step through; the grenade is a large floating octagon |
| Flinch and wound, every strength | 2 to 3 | The figure tips a few degrees as one stiff piece, whatever hit it |
| Aim, treat itself (brace) | 1 to 2 | The figure is squashed and stretched |
| Fortify (dig in) | 1 to 2 | The same squash, with dust |
| Rally | 1 | The figure is stretched taller |
| Treat a friend (reach) | 2 | The whole figure tips; the arms do not move |
| Fall, casualty | 6 | A believable collapse, but the same for every cause; plays slow, fast, slow; weapons stay in dead hands |
| Casualty by a blast | 6 to 7 | Thrown well |
| Out of Action while Down | was 1 | It sprang upright and fell again. Now it only lies still, which is true but no motion: a jolt is wanted |
| Getting up | 2 | The fall, backwards |
| Burning | 3 | Flames beside a statue |
| Walking shrine | 2 to 3 | Wheels do not turn, they slide; tips as one piece |
| Floating figures on the move | 3 | Glide like a chess piece |
| Muzzle flash and smoke | 6 | Fits the look |
| Tracer, spent case | 4 | A thick white bar; a yellow box |
| Blood | 5 | Coarse |
| Explosion | 7 | The best of the effects |

**Movement after phase 2** (2026-12-24, the same strict eye; graded from still sheets and numbers, never yet watched moving on
a real screen, so a grade may drop when it is). "Foot soldiers" are the rifle, pistol, shield, great hammer, robe and claws.

| Motion | Was | Now | What still holds it back |
|---|---|---|---|
| Walk (a jog at this pace) | 4 | **8** foot soldiers | about 5 steps a second is quick; a long coat pulls up to 0.2". Heavy armour 7 (feet slide 15%), beast 7, floating 7, shrine 5 |
| Dash | 4 | **8** foot soldiers | heavy 7, beast 6 (starts with a lurch) |
| Retreat | none | 6 | only a dash with another name: no look back, no haste of its own |
| Round a corner | 4 | **8** foot soldiers | heavy 7, beast 7 |
| Charge | 4 | **8** foot soldiers | stops before the other's chest now; the blow itself is work D. Heavy 7, beast 6, shrine 5 |
| Charge that falls short | 3 | 7 | pulls up properly, but shows no frustration |
| Turning | 5 | 7 | head, shoulders, hips in that order; still quick for a half turn; heavy boots slide |
| Standing | 4 | 7 | breath, weight shifts and looks; quiet at table distance, and every faction stands alike |
| Slope, ditch | none | 7 | the lower leg can pop up to 0.28" on a steep bank |
| Jump, drop | none (it snapped) | 7 | a run-up, crouch, flight and landing; everything lands on one beat; hands stay stiff |
| Climb, up and down | none (it snapped) | 6 | reads, but hands do not hold real rungs and a two-handed weapon stays in one; beast 4 |
| Walking shrine | 2 to 3 | 5 | rolls level; the wheels do not turn (no bones for them) |

So the walk, dash, corner and charge of foot soldiers pass the bar of 8; the rest of the group does not yet. None is taken
out: without them a figure would jump to its place.

**In and out of trenches** (2026-12-26, still frames from `trench-check` only, close from both sides; never watched on a real
screen). `Stretch.low` marks a climb no higher than the figure and a drop into a trench; `Frame.grip` holds a hand at a point in the world.

| Motion | Now | What still holds it back |
|---|---|---|
| Climbing out (`vault`) | 8 | a free hand on the lip, a toe on the side, a knee over; the base still goes through the edge with it |
| Dropping in (`stepDown`) | 8 | one foot out, the other last, a hand reaching back to the lip; quick in Fast |
| Up on a fire step | 8 | |
| Shooting over the edge | 8 | from the floor it steps up on the foot of the side and lays the barrel level over the bags; a shot at one down in a trench goes to the part that shows over the edge |
| Blow down into a trench | 8 | |
| Blow up out of one | 8 | it steps up on the side (`Bout.side`) and strikes the body; its base stays on the floor, empty for that moment |

Beasts and those that float keep the older climb and drop; one as tall as the Praetor strides out without its hands. Any climb now
ends with the free hand on the edge.

In real matches (`trench-match-check`, 2026-12-26: the engine's own moves, every picture measured, strips of frames looked at; the video it records was not): each climb and
drop on the way has time of its own (`Choreography.EdgeSeconds`: 0.4 s an inch up, 0.34 down, half in Fast). The rules let a base's middle stand
on the very line of a wall; its disc is drawn there and still goes into the wall, but the figure stands clear of it (`web/src/anim/brink.ts`), evened out
along a move (`asideOn`). Also mended there: one who had been Down and went Down again fell where it first lay; a move halted by a mine and
gone on with was drawn at the last height.

**Ranged combat after phase 2** (2026-12-24, still sheets and numbers only, never watched on a real screen; the sounds were not
listened to).

| Motion | Was | Now | What still holds it back |
|---|---|---|---|
| Taking aim | 1 to 2 | **8** long guns, pistols, hip guns | eyes, hips, chest, hands in turn; one with no gun only stands |
| Shot from the shoulder | 6 | **8** | the bolt is a hand's movement, no bolt moves |
| Pistol, gun at the hip | 5 to 6, 5 | **8** | the pistol's free hand still idles |
| Burst, shotgun, heavy gun | none of their own | **8** | the figure shows the gun it was made with, whatever class it fires |
| Shot by one whose figure shows no gun | 3 to 4 | 7 | it draws a plain gun; its own weapon stays in the other hand |
| The same behind a shield | 3 to 4 | 6 | gun and mace share a hand |
| Cast for a shot; the beast's stone | 3 to 4 | see spells below | made with work F |
| Flame jet | 5 | **8** | the figures shown with it carry rifles |
| Throw | 5 | **8** foot soldiers | heavy armour 7, shield 6 (the mace is in the throwing hand), beast 4 |
| Loading | none | **8** long guns | pistol 7, hip gun 7, drawn gun 6: no magazine or round is seen |
| Muzzle flash | 6 | **8** | |
| Smoke | 6 | 7 | few, large puffs seen close |
| Tracer, pellets, spent case | 4 | **8** | |
| Shell in flight | none | 7 | seen for two or three frames only |
| Stray shot into the ground | none (dust at the target's chest) | **8** | into a wall or parapet: made, not looked at |

What is under 8 stays: without it a shot, a throw or a loading would show nothing.

**Melee and reactions after phase 2** (2026-12-24, graded the same way: ten sample figures, mostly from one side, and the
blow and the ward on all 32; never watched moving on a real screen, the sounds never listened to).

| Motion | Was | Now | What still holds it back |
|---|---|---|---|
| Blow: bayonet, hammer, blade, claws | 5 to 6 | **8** foot soldiers | drawn back, hips first, stops where the other stands, pulled out again. Heavy armour 7 (its gun runs over a small foe), beast 7, floating 7, shrine 6 |
| Blow with a rifle's butt (no weapon) | none | **8** | only long guns have it; the rest strike a lighter blow of their own |
| Blow at one an inch or more off | none | 6 | short weapons stop visibly short, and the blood comes all the same |
| Blow at one lying down | none | **8** foot soldiers | heavy armour 6: the gun points over the body |
| Charge arriving | 4 | **8** foot soldiers | shoulder, shield or haft into the other, who is shoved. Heavy 7, beast 7 (a jerk at the start of the charge), shrine 5 |
| Block with a shield | 3 (nothing) | **8** | |
| Parry | 3 (nothing) | **8** | hands, chest and hips still peak within a frame or two of each other |
| Sway from it | 3 (nothing) | 7 | always to the same side; small on the beast |
| Taken on the plate (hip guns, shrine) | 3 (nothing) | 7, shrine 5 | quiet |
| Flinch, shove | 2 to 3 | **8** foot soldiers | beast 7, floating 7, shrine 5 |
| Wound, light to blast, from before and behind | 2 to 3 | **8** foot soldiers | knock, stagger, fold, a hand to the wound, up again. The fold is one pose for all strengths. Heavy 7, beast 7, floating 7, shrine 5 |
| Wound from the side | 2 to 3 | 7 | after the first knock it looks like one from the front |
| Blood, from a shot or a blow | 5 | 7 | goes the way of the hit and lies on the ground; still plain squares |

None is taken out: the ones under 8 are the same motions on figures whose rig or shape does less with them, and without them
those figures would stand like statues again. Finishing blows are not made.

**States after phase 2** (2026-12-24, graded the same way: ten sample figures, some from a second side; never watched moving on a
real screen).

| Motion | Was | Now | What still holds it back |
|---|---|---|---|
| Standing: breath, weight, looks, by weapon and faction | 7 | 7 | the feet never shift, and it stays quiet at table distance. The Sultanate's bearing has no figure to show it |
| Standing wounded | none | **8** | bent, weapon low, breathing hard; by BLOOD MARKERS. Floating 7 (its bomb stays raised) |
| Fall | 6 | **8** | true speed, from the pose and pace it was in; what it holds falls from its hands |
| Down, waiting | none (lay as dead) | **8** | props itself up, sinks back, works a leg. Beast 7 |
| Struck, or dying, while Down | was 1 | **8** struck, 7 dying | dying is only a sinking back and a jolt |
| Getting up | 2 | **8** | on a hand, a knee, a foot; takes up its weapon. Floating 7, beast 7 |
| Casualty by shot, blade, crush, fire, gas, rite, nothing named, blast | 6 to 7 | **8** | each its own way down. Heavy armour 7 (a heap from most sides), floating 7 |
| Drop from a height, landed, Down or dead | none | **8** | |
| Shaken; flight | none | **8** | flight is a cringe turned away: the match ends in that same update, so nobody can be seen to leave |
| Steadied | none | 7 | a breath drawn and let go; small at table distance |
| Victory; defeat | none | **8** | the shield's cheer is modest (7) |
| Ducking from a blast near by | none | **8** | whoever stands within 7" |
| Looking round at a friend who falls | none | 7 | a turn of head and chest only |
| Any of these on the walking shrine | none | 5 to 6 | it has nothing to act with: it falls as a wreck and otherwise rocks |

What is under 8 stays: without it the same figures would stand like statues, or the shrine would vanish from its own fall.
Spirits are what the page has heard since it was opened: after a reload a shaken warband stands as if it were calm.

**Spells, prayers and actions after phase 2** (2026-12-24, still sheets of the ten sample figures from two sides, and numbers; never
watched moving on a real screen, the sounds never listened to). The grade is for foot soldiers. Unless said otherwise heavy armour
and floating figures are 7, the beast 6 (its paw does what a hand would, and it overlaps one it stands beside) and the walking shrine
4 to 5: it has no arms, so the effects carry it.

| Motion | Was | Now | What still holds it back |
|---|---|---|---|
| Cast: gathering, sending, what flies, where it breaks | 3 to 4 | **8** | |
| A rite as an attack | 3 to 4 | **8** | |
| The beast's thrown stone | 3 to 4 | 7 | taken up, swung, let go; the paw jumps 0.20" at the release |
| Cast that fails, a RISKY ACTION that fails | none | **8** | |
| Prayer, sacraments, hands laid on | none | **8** | the three sacraments look alike |
| Command, the voice, rallying | 1 | **8** | |
| Hexed; scorched; a ward that holds; vanishing | none | **8** | |
| Blessed, mended | none | 7 | quiet: a breath and a few motes, easily missed |
| Rained on with blood | none | 7 | a shudder under thin drops |
| Driven against its will | none | 7 | the legs scrabble more than they drag |
| Hide | 1 to 2 | **8** | goes down and comes up again; it does not stay down while hidden |
| Fortify (dig in) | 1 to 2 | **8** | a shield bearer 6: no free hand, so no spade is shown |
| Lay a mine; a barricade | none | **8** | |
| Make a mine safe; ram; other work | none | 7 | small, or a mime of nothing in particular |
| Treat a friend, standing or Down (medicine, cure, revive) | 2 | **8** | great hammer 7: its haft is in the way on one knee |
| Treat itself | 1 to 2 | 7 | the dressing can hardly be seen |
| Torture | none | 7 | two figures close together hide the hand |
| Set off what it carries | none | 7 | a small gesture before a large blast |
| Guard a friend | none | 7 | steps across and braces, but does not cover the other; the beast braces where it stands |

Switched off in `director.ts` for grading under 8 (effects and sound still play): treating itself, blessed, mended, rained on,
defuse, ram, other work, torture, detonate, guard, and (states) steadied and looking round. What else is under 8 stays, because
without it something would snap or show nothing; the old squash and stretch (brace, rally, reach) is taken out.

**Improvement pass** (2026-12-24; the same strict eye, still sheets and numbers, never watched moving on a real screen). This
table wins over the ones above where they differ.

| Motion | Was | Now | What changed; what still holds it back |
|---|---|---|---|
| Standing | 7 | **8** | the feet come in under the hips and shift now and then. Still quiet at table distance |
| Turning | 7 | **8** | the foot that jumped 0.5" at the end of a half turn is planted (0.02") |
| Retreat, foot soldiers | 6 | **8** | first steps backwards, facing the enemy, then round, a low run and a look back. Heavy, beast, shrine 7 |
| Jump, drop | 7 | 7 | better, not there: the knees give by how hard it lands, head and hands come late, and the worst jolt of the rifleman went from 0.34" to 0.20"; but 30 of 32 figures are still over the 0.15" allowed as they land |
| Climb, foot soldiers | 6 | **8** | a hand holds while the body comes up past it; weight in each pull. A two-handed weapon still keeps one hand. The warlock and the blind marksman 7: an elbow or a knee jumps up to 0.25" |
| Climb, heavy | 6 | 7 | one arm does all of it |
| Heavy armour: walk, dash, corner, charge | 7 | **8** | feet slide 3 to 8% (walk was 17%), flat treads, less heel |
| Heavy armour: blow | 7 | **8** | the great gun is pulled back past a small foe |
| Heavy armour: blow at one lying down | 6 | 6 | not worked on |
| Heavy armour: casualty by a shot | 7 | **8** | rocked, the knees go, then down. The biggest suit 7: its foot swings out 0.49" in one picture |
| Heavy armour: wound | 7 | 7 | the gun stays off the ground; the fold is the same |
| Beast: climb | 4 | 7 | paws on the face and then over the edge, no longer upright; a hind foot jumps 0.23" at the top |
| Beast: walk, dash, charge | 7, 6, 6 | 7 | the first steps still have a small lurch (up to 0.19") |
| Beast: stone | 7 | 7 | the paw still jumps 0.22" at the release |
| Beast: wound, getting up, actions | 7, 7, 6 | the same | not worked on |
| Floating: move, dash, climb, idle, wound, rise, casualty | 7 | **8** | it rides higher, leans into its way, its feet and arms trail |
| Walking shrine: walk, dash, charge | 5 | 7 | it has two iron legs and now walks on them; they are short and half hidden, and the great wheel (its shield) does not turn |
| Walking shrine: blow, wound, block, climb | 4 to 6 | 7 | mace and wheel are used as weapon and shield; the hull bends little |
| Hidden | none | **8** | stays crouched while Hidden, up again as soon as it is not |

The sheets of falls made before this pass were drawn with an older rules build and showed a body hopping up as it went limp. With
a fresh publish it does not. **Publish `Web.Host` again and run `prepare.mjs` before judging falls.**

What the shrine needs from its model: a bone for the wheel, and longer or freer legs. The switched-off extras (below) were not
worked on and stay off.

**Beasts, shrine and heavy armour** (2026-12-31; sheets, `snap` and `audit` only, never watched moving on a real screen). This table wins
over those above. "Jump" is what `snap` gives.

| Motion | Was | Now | What changed; what still holds it back |
|---|---|---|---|
| Beast: flinch, wound | 7 | **8** | back on its haunches, the struck shoulder gives, that paw held up, the head round to the wound, then it shakes itself; deeper by strength |
| Beast: stone, grenade | 7, 4 | **8** | the grenade goes like the stone now, not over the shoulder like a man's; jump 0.38" to 0.10" |
| Beast: walk, dash, charge | 7 | **8** | paws drawn up softly (charge 0.19" to 0.13"); shoulders and head roll; it stops before the other, not in it. The Pit Locust's elbow still jumps 0.23" in a charge |
| Beast: blow | 7 | **8** | it draws back to have room; its head no longer goes through the one it strikes |
| Beast: climb, getting up | 7 | **8** | a short step is a low one (0.23" to 0.15"); a heave that fails, the haunches first, a shake |
| Beast: actions | 6 | 7 | stands off and noses the one it tends; still no hand to do it with |
| Shrine: walk, dash, charge | 7 | **8** | waddles from leg to leg, drops on each, spire and mace sway after. The wheel is a shield held askew: it does not turn |
| Shrine: flinch, wound | 7 | **8** | rocks like a tower that is hit |
| Shrine: blow, climb | 7 | 7 | the wheel no longer goes into the ground |
| Shrine: fall | 5 to 6 | 7 | the legs no longer fly out (0.65" to 0.18"); still a wreck in a heap |
| Heavy: wound | 7 | **8** | sinks over the struck side, by strength, and is up again in two goes |
| Heavy: casualty, fall | 8, biggest 7 | 8, biggest 7 | feet stay under it as the knees go (`heavyLegs`): 0.42" to 0.10"; the Brazen Bull 0.69" to 0.26", but 0.42" shot from behind, and struck down in its own blow 0.38" to 0.17" (a knee may only swing so far round its leg in one picture, `SWING`) |
| Heavy: blow at one lying down | 6 | 7 | the great gun points at the body (`Frame.down`); it is drawn out sideways over it |
| Heavy: climb | 7 | 7 | heavier pulls; one arm still does all of it |

**The last sevens** (2027-01-01; sheets from two sides, `snap`, `audit` and `compare` only, never watched moving on a real screen). This
table wins over those above.

| Motion | Was | Now | What changed; what still holds it back |
|---|---|---|---|
| Beast: actions | 7 | **8** | scores of its own (`clips/beast.ts`), with muzzle, two paws and weight: it digs paw over paw, buries a mine, drags a barricade in its jaws, licks and nudges the one it tends, bows and bares its throat in prayer, bays an order. Jump 0.08" at most. Nothing is seen in its jaws; the Pit Locust moves all at once as it draws back from a friend |
| Shrine: blow | 7 | **8** | it stands off as far as its mace is long, rears and brings it down on the other, standing or lying; the hull no longer stands over them |
| Shrine: climb | 7 | **8** | the mace laid over the edge, the hull hauled up after it, swaying at each pull. Down: jump 0.29" to 0.08"; start of a climb 0.13" to 0.03" (SEAM). Its legs are too short to be seen to help |
| Shrine: fall | 7 | **8** | rocked on its heels, it hangs there, one leg gives and it goes over; lies on the ground, not in it (up to 0.31" below, now 0.18" at most). Jump, shot: 0.22" to 0.14"; shot from behind 0.23" (the loose mace). A casualty by a blast stays 7 (an arm, 0.29") |
| Heavy: climb | 7 | **8** | a sink, the free hand out for the edge at arm's length, the great weapon heaved up and laid over it, the trunk down over it, a knee, and up off the hands. The Hell Knight's elbow no longer pops across its body for one picture (0.23" to 0.12"; an off hand a hair out of reach slid the wrong way, `body.ts`); all eight suits 0.14" or less. Still marked: the Amalgam's feet in the ground (0.13"), and a small lurch as it and the Brazen Bull set off (0.13", 0.11") |
| Heavy: blow at one lying down | 7 | **8** | one whose back cannot stoop (Brazen Bull, Amalgam, Fallen Saint) goes down on its knees and lets its arms down, so the blow lands on the body, not over it. Jumps 0.11" or less, as before |

Nothing at all in phase 1: reload, spells as such, dash, retreat, climb, jump, dive, guarding a friend, hiding, mines, shaken
or broken morale, victory and defeat, wounded standing.

Faults found besides the looks, and what became of them:

| Fault | Now |
|---|---|
| A model Down and then Out of Action got up to fall again | fixed |
| A Fall followed by a Casualty (or a Rise by a Fall) in one update hid the first | fixed |
| A body changed its pose at the next redraw of the table | fixed: it keeps the fall it has |
| Getting up began from another pose than it lay in | fixed, once it has lain in this session |
| A fall began from the standing pose, whatever the figure was doing | fixed: from the pose it is in |
| An aim or a wind-up stopped the legs of a walk | fixed: the legs go on |
| Several hits at once knocked a figure far off its place | fixed: little more than the hardest |
| A climb or jump snaps to its final height as it starts | fixed: the page gets the ground's height along the path (`PathHeights.cs`) |
| After a redraw a model faced the way of its whole move, so it never turned before going | fixed: the performer keeps its facing |
| A charge ended inside the victim | fixed: it steps in only as far as there is room |
| Falls play with ease in and out over real physics | fixed: true speed |
| A command sent in the middle of a play cuts it (up to 1.8" of leg jump) | by design: the page never makes a player wait. A short ease could hide it (phase 3) |

Cost: standing 0.01 to 0.05 ms a figure a frame, walking up to 0.14, a fall about 1 with its solving. Resting figures are
posed a third at a time. There is a lot of room.

## 3. What the game really has

A motion may only show what the server says. "Cue" is the `StageAct` (section 4) the page now gets.

| Goal | In the game? | From |
|---|---|---|
| Idle, variations | yes | a model at rest; wounded idle from its BLOOD MARKERS |
| Walk; run | yes | `Move`, `Dash`; `Charge` |
| Retreat | yes | `Retreat` (away from the enemy; may be backwards for the first steps) |
| Climb, jump, dive | yes | `Climb`, `Jump`, `Dive` |
| Fall from a height | yes | the Fall that follows a missed jump, a ledge or a lost climb |
| Get up | yes | `StandUp` |
| Turn, start, stop | yes | the engine's Turn; the ends of any path |
| Crouch | yes, as a stance | `Hide`, `Aim`, `Fortify` |
| Sneak, strafe | **no** | nothing in the rules. A sidestep only in the feet of a short move |
| Aim, shoot, recoil | yes | flash, recoil and `WeaponClass`; `Aim` is an ACTION of its own |
| Reload | yes | `Reload`: the activation that a RELOAD weapon ends |
| Melee, heavy melee | yes | Lunge with `Blade` or `HeavyMelee` |
| Block | yes | a missed blow at one with a shield or a BLOCK weapon; `Guard` when another takes the hit |
| Parry, dodge | **not as moves** | a missed blow is a fact, so the defender may turn it or sway from it *in place*. Never a step or a roll: that would look like a move |
| Hit, stagger, wound | yes | Flinch and Wound, with direction and power |
| Knockback | only in the figure's place | it must be back on its base at the end; rules that really push a model have events |
| Suppression | **no** | leave out. Friends near a blast may duck (decorative, phase 3) |
| Finishing move | yes, modest | a blow whose Injury Roll puts the target Out of Action, or a Bloodbath: a heavier blow, not a scene |
| Downed; recovering | yes | status Down; `StandUp`, `Treat` |
| Crawling while Down | **no** | a model Down cannot move. A slow stir in place is truthful |
| Deaths by damage | yes | Casualty with `WeaponClass`: bullet, blade, crush, fire, blast, fall, gas |
| Exhaustion | **no** | a failed RISKY roll (`Falter`) is a slip, not tiredness |
| Fear, courage | yes | `Shaken`, `Steadied`, `Flee`, for the whole warband |
| Victory, defeat | yes | `Victory`, `Defeat` |
| Spells: prepare, cast, fail | yes | `Cast`, `Rite` attacks; `Falter`. The roll and the effect come after the cast, so preparation is honest |
| Buff, heal, curse | yes | `Blessed`, `LayHands`, `Pray`, `Treat`; `Hexed` |
| Summoning | in part | nothing appears from nowhere; commanding a creature (`Command`, `Driven`) and `Vanish` do happen |
| Area effects, defence | yes | explosions, gas, fire; wards named on the Injury Roll |

## 4. The architecture

```
 server's events
   Client.Core/Choreography.cs   which beats, when (seconds), how hard        <- timing lives here
   Client.Core/StageCues.cs      what the model is really doing, weapon class
   Client.Core/Ragdoll.cs        falls
      v   view.anim (Web.Host)
 web/src/anim
   director.ts     beat + act + weapon  ->  names of motions
   motions/*.ts    the motions, each on one layer (way.ts plans a move: stretches of going, climbing and leaping)
   clips/*.ts      the poses: walk, shoot, strike, ward, react, cast (build.ts measures the figure)
   notice.ts       those near by: who ducks from a blast, who looks round at the fallen; what mood a cue brings
  performer.ts    one a model: runs its motions, layer over layer, into one pose
   body.ts, skin.ts, pose.ts, feet.ts, ../gait.ts, ../cloth.ts, ../rig.ts    pose -> bones, feet, cloth
   profile.ts      who moves how: body and hold; styles.ts a faction's bearing; weapons.ts a weapon class's feel
   clips/act.ts    a score: a few stances on a clock, for all that hands do besides fighting; motions/gesture.ts makes a motion of it
   rites.ts        what is seen of a spell, prayer or ACTION, and what the hands hold, at moments of the same score
   fx.ts           flashes, smoke, blood, flying things (../effects.ts makes them)
   contact.ts      blood, sparks and dust of a blow: at the point it lands, going its way
   cues.ts         which sound, how hard a jolt, on which beat (../sound.ts, shake.ts)
   animator.ts     the clock: schedule, bind, frame, finish
```

**Layers.** Every motion is on one layer, lowest first: `move` (place, facing, legs), `act` (arms and body), `react` (what is
done to it), `state` (falling, lying, rising). A higher layer blends over the lower ones; `state` takes the whole figure and
ends the rest. A motion returns a pose or changes the shared `Frame`; it never touches a bone, so two can never fight.

**Upper and lower body.** `mix(a, b, w, low)` blends the hips and legs by `low` and the rest by `w`. An act over a walk passes
the walk's leftover weight, so a figure aims while its last step lands.

**Timing.** A beat has its engine time. A motion with `times` starts its wind-up before the beat and settles after it, around
`land`, the share of the beat at which it strikes. Sounds, jolts and effects are on the beat, so they fall on the impact
frame. In Fast everything shortens together. Off plays nothing.

**Melee.** The attacker's motion works out a `Bout` once: which way, how far and how high the other is, and how the blow will be
met (`wardOf`: block, parry, sway or stand, by what the figure holds). Both sides use it, so weapon, guard, sparks and sound agree.
Steps are asked for as `tread` on the `Frame`; `feet.ts` plants them, and everyone is back on their base at the end. In Full a blow
gets `WindUpSeconds` (a great weapon `HeavyWindUpSeconds`) before its lunge (`Choreography.cs`); Fast does not wait. Hits go by
`Hurt` in `reactions.ts`: knock, pain, clutch, flail and steps for each strength, scaled by the figure's mass (`give`).

**States.** The engine solves the fall (`Ragdoll.cs`) from the joints and speeds it is given; `causeOf` in `motions/states.ts` picks the
pose that leads into it (`clips/dying.ts`). `clips/lying.ts` makes a few handles of the lying joints, so one who is Down can prop
himself up, be struck or rise from however he fell. `clips/stand.ts` stands by `Bearing`: wounds, mood and habits.
`StageAct.Plunge` tells the page of a drop, and holds the game 0.35 s for it.

**Interruption.** Falls start from the joints as they are. `finish()` (a command, a skip) puts everything at the server's
picture at once. A performer outlives redraws, so a body, a facing or a blow under way survives a new table.

**Profiles, not units.** A figure is one line in `FIGURES`: a body, a hold and a style. Weapon feel (`WEAPONS`) goes by the
class the rules give. Never write a unit's name in a motion.

**Guns.** `weapons.ts` says what each class does: kick, climb, rounds, what flies and drops, its sound. `Choreography.SteadySeconds`
holds the first shot or throw at a target back so that it can be aimed. Flash, smoke and case follow the live muzzle
(`body.ts`: `muzzle`, `barrel`, `pointing`). `sidearm()` picks the hand that draws a plain gun (`arms.ts`) when the figure shows
none. `Pose.loose` lets a hand leave a two-handed weapon (bolt, pouch) or hold its elbow out; `Frame.stance` sets the feet flat.
A shot that misses is followed by a ray to what it strikes, for the look only; the result is the server's.

**Camera.** `shake.ts` turns the camera for the picture only and puts it back after, so clicks and measuring never move. Blasts,
blows that land, shots that hit and a model going Out of Action do it, at most half a degree. A hit also holds the picture for
a split second. Off with the breathing (animations Off, or a system set to less motion).

### Adding things

- *A figure*: a line in `FIGURES` (`profile.ts`), then `sheet` and `measure` for it.
- *A figure armed with what it carries*: `loadout.ts` and `regrip.ts` (docs/art-pipeline.md, "Weapons"); the hold comes from the load, not `FIGURES`. A beat names the weapon it needs and the figure changes to it; the change is one frame, as the hand reaches it.
- *A motion*: a clip in its group's file in `clips/`, a `Motion` in `motions/`, its name in `motions/index.ts`, a rule in
  `director.ts`, a scene in `web/dev/scenes.ts`. Rules go from the most exact key: `Casualty::Flamethrower`,
  `Glide:Dash`, `Act:Reload:Shotgun`, `Glide`.
- *A spell or an ACTION*: a `gesture({...})` with its stances, a line in `ACTS` (`director.ts` for the motion, `cues.ts` for the sound), its
  effect in `rites.ts`. A stance is in shares of the leg and arm, so it fits every figure.
- *An event the page does not hear of*: a case in `StageCues.Next` and a line in `StageCueTests`. When it has no beat, it
  comes as a beat `Act` of no length. If the game must wait for it, it needs a hold in `Choreography.cs`.
- *A sound or a jolt*: `cues.ts`.
- *A weapon class or a faction's bearing*: `WEAPONS` in `weapons.ts`, `STYLES` in `styles.ts`.

## 5. The plan

The quality bar for each motion: a sheet from two sides on the ten sample figures; feet slide under 0.06"; no `snap` over
0.15" but in a blow; nothing through the body; read from the page's usual camera height; a grade written in section 2.
**Under 8: improve it, redesign it or take it out.** Taking out means the figure simply stands.

First, by one owner and before the rest, because every motion leans on it:

**A. Pace: done.** (`Choreography.cs`, its tests; the owner's choice was about twice the time.) In Full on screen 6" takes 1.2 s
(it was 0.5), 12" 2.1 s, a 6" dash 0.9 s, a 6" charge 0.7 s; one update plays 7 s at most. Fast is as quick as before, Off plays nothing.
An `Act` may hold the game (`StageCues.HoldOf`). Why: a walk at 24" a second cannot look like walking. Give movement a believable pace
(about 5 to 7" a second for a move, 9 to 11 for a dash or charge, capped for long paths), a hold for `Act` beats (reload,
cast) and a longer rise. This makes a turn longer to watch, and the owner chose how much. Without it
the walk will not pass 7.

Then in parallel, each with its own files:

| Work | Owns | Makes |
|---|---|---|
| B. Movement (begun: grades in section 2) | `motions/travel.ts`, `motions/way.ts`, `feet.ts`, `gait.ts`, `clips/walk.ts`, `styles.ts` | idle with weight shifts and looks, walk, run, corners, start and stop, retreat, climb, jump, height along the path, faction bearing, floating and wheels |
| C. Ranged (done: grades in section 2) | `motions/ranged.ts`, `clips/shoot.ts`, `weapons.ts`, `fx.ts`, `arms.ts` | aim, breath, shot and recoil a class, reload a class, throw, tracer and case |
| D. Melee and reactions (done: grades in section 2) | `motions/melee.ts`, `motions/reactions.ts`, `clips/strike.ts`, `clips/ward.ts`, `clips/react.ts`, `contact.ts` | blows by hold, contact distance, recovery, block, turned blow, hit reactions by side and power with feet planted |
| E. States (done: grades in section 2) | `motions/states.ts`, `motions/moods.ts`, `clips/lying.ts`, `clips/dying.ts`, `clips/mood.ts`, `clips/stand.ts`, `drop.ts`, `notice.ts`, `performer.ts`, `Ragdoll.cs` | deaths by cause, true speed of falls, dropped weapons, stir while Down, getting up properly, jolt of a body, wounded stance |
| F. Actions, spells (done: grades in section 2; morale is with E) | `motions/actions.ts`, `motions/casting.ts`, `motions/gesture.ts`, `clips/act.ts`, `clips/cast.ts`, `rites.ts`, `StageCues.cs`, new effects in `effects.ts` | aim, hide, dig, treat, mines, prayers, casts by kind, hexed and blessed, shaken, victory, defeat |

Shared, change only by a small commit of its own, with `compare` run: `motion.ts`, `pose.ts`, `skin.ts`, `body.ts`, `profile.ts`'
types, `director.ts` and `motions/index.ts` (one line each), `scenes.ts` (add at the end).

Last, by one owner:

**G. Together**: `cues.ts`, `sound.ts`, `shake.ts`, squad reactions near a blast, easing a cut, many units at once, every
transition, then a last grading and the taking out of what is under 8.

## 6. Limits and choices

- **Rig.** Sixteen bones: no fingers, no shoulder blades, one spine joint, a foot without a toe joint. Enough for this look
  at table distance. It costs: hands cannot open to drop or grip a bolt (the arm mimes it), and a deep twist shears the
  coat. The walking shrine's great wheel cannot turn without a bone of its own (its `.glb` rebuilt).
- **Weapons hang on the hand bones.** `drop.ts` lets the whole hand bone go with the weapon, so a dropped weapon falls and lies by
  itself. A magazine or a bolt would need to be its own part.
- **Cloth** follows the legs (`cloth.ts`); it is pulled up to 0.26" apart on the longest strides. A slower pace helps most.
- Not looked at on a real graphics card or a phone.

## 7. For the owner to check on screen

What still pictures and numbers cannot judge, the riskiest first. Links are the page's address with this on the end; `&bot=40`
plays by itself. Heavy armour, beasts, floating figures and the shrine are not in the ready-made matches: build a roster with them
(Principality: Mechanized Heavy Infantry; Pilgrims: Reliquary Walker; Heretics: Assault Beast, Bombard Witch).

| Look at | How | Watch or listen for |
|---|---|---|
| Heavy armour, the shrine walking | roster match, move and dash 6" or more | weight in each step; no skating; does the shrine's walk suit it? |
| Retreat | `?scenario=melee`, charge, then retreat out of the fight | goes backwards first, then turns and runs; no spin on the spot |
| Falls | `?scenario=ranged&bot=40` | no hop or freeze as a body goes limp; heavy armour sinks before it topples |
| Climb, drop | `?scenario=melee-towers` or `ranged-high-ground`, climb a tower, jump off | hand and feet stay on the wall; the landing is soft, not a bounce |
| Hidden | roster match with a Heretic Night Commando: Hide while touching cover | goes down, stays down, gets up as it moves |
| Standing | any match, leave it alone for half a minute | small foot shifts: alive, or restless? |
| Floating figures | roster match, move one | glides and leans; not sliding on the ground |
| Pace | `?scenario=ranged&bot=40` | is a walk too quick, a turn too long? |
| Sounds | the same, sound on | shot, step, blow and fall land with the picture |
| Camera shake | throw a grenade or fire a heavy gun | felt, not sickening; none with "less motion" set |
