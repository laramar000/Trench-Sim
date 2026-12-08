# Rules 1.1: what changed and what the build does about it

The owner asked on 2026-12-08 for every change from rules 1.0.2 to 1.1 to go into the build, one stage at a time, each
stage passing the essential checks before the next starts. The source is a community changelog (version 1, 30 Nov
2026, rulebook only; changes to warband variants are not in it yet). Everything below is in our own words; the
public repo holds no rule text.

Status words: **Done** (built and tested), **Data** (changed in the roster data only: the engine does not play it, so
a match names it as played without), **Not modelled** (the build has no such system: campaigns, Infection Markers,
deployment rules and so on; nothing to change until that system exists), **Blocked** (needs the owner).

Page references in the engine still point at the 1.0.2 books, which is where the rule text the code follows was read;
a rule that 1.1 changed names this file instead.

## Stage 1: core rules (engine)

| Change | What the build does | Status |
|---|---|---|
| Shaken no longer makes every Success Roll Risky; it only makes the warband test again at the end of the next turn and flee on a failure | Shaken attacks and Laying on of Hands are no longer Risky; the end-of-turn check and fleeing are unchanged (U127) | Done |
| Most negative Injury Modifier -3 is applied after adding all modifiers | Modifiers are summed first, then floored at -3 (U128) | Done |
| A Bloodbath Roll never needs fewer than 2 BLOOD MARKERS | Floor kept in the engine; nothing lowers the threshold yet | Done |
| Interposing model within 1" of a charge's path: the charge is redirected to it, even out of sight | A charge whose route meets another enemy first is turned on that enemy (U129) | Done |
| Free strikes: one Melee Attack with one weapon (CLEAVE X gives X), made when the moving model gets just outside 1"; any move but a fall | Free attacks were already one weapon with CLEAVE; now they come in the order the path leaves each striker, stop once the model is down, and a model taken Down ends where it left the striker's 1" (U130). Retreat is the only move here that leaves an enemy's 1" | Done |
| PISTOL: in a Fight or a free strike, a single Ranged Attack at a target within 1" instead of a Melee Attack | The pistol attack uses the Ranged Characteristic and no melee-only modifiers (U131) | Done |
| Dual-purpose battlekit: melee rules only for its melee attacks, ranged rules only for its ranged ones | Already so (each attack uses its own weapon's keywords) | Done |
| SHOTGUN at Long Range: -1 INJURY DICE, not -1 DICE | Already so (U98) | Done |
| FEAR also gives NEGATE FEAR | Already so | Done |
| FUMBLE (new): a Success Roll of exactly 2 hits the attacker instead | Played for grenades and Jaws of Iron (U132) | Done |
| Grenades with BLAST cannot target a point | A grenade must target a model (U105 changed) | Done |
| Climbing: only the vertical part counts against Movement | A ladder or side climb costs the height only (U66 changed) | Done |
| Openings at least half the base wide can be passed through in one move | Not built yet: bases still need the full width to pass. It touches the charge route planner (corners, contact points, charges that stop short inside a gap) and its reference checker; left for the owner to choose | Blocked |
| Jumping over gaps wider than the base and 1" deep | Not modelled (no jumping) | Not modelled |
| Forced moves defined; out-of-activation actions (no once-per-activation effects, no markers spent against forced rolls) | No such abilities are played yet | Not modelled |
| "Placed Down" equals "taken Down" | Already one status | Done |
| INFILTRATOR can always deploy up to 6" outside its zone | Deployment rules not built | Not modelled |
| PILGRIM: a Dash without ELITE must move towards a visible enemy | PILGRIM is not played yet | Data |
| CONSUMABLE, INFECTION MARKERS, INNATE, LIMITED POTENTIAL, MERCENARY, SIN MARKERS, UNPROMOTABLE | Keyword list updated | Data |

## Stage 2: terrain

| Change | What the build does | Status |
|---|---|---|
| Smoke (new): blocks Line of Sight at any height, does not affect movement | A map piece can be Smoke: it blocks every sight line over it, even from a tower, gives no cover, and models walk through it; drawn as a see-through grey cloud. No content map has smoke yet (U133) | Done |
| No 3" minimum between terrain pieces | The layout check no longer asks 3" between pieces; Trench Lines' 1" from trenches and the ruins' own 3" to 9" stay. Generated maps keep 3" as a choice, so old map ids still make the same maps (U133) | Done |
| Players alternate placing terrain; golden rules of set-up; boundaries; moving and removing pieces | Our maps are fixed layouts | Not modelled |
| Hills replaced by raised ground; steep sides over 3" are sheer | No hills on our maps | Not modelled |
| A trench is a 2" to 4" corridor between raised ground | Our trench sections are drawn as trenches | Not modelled |

## Stage 3: scenarios

| Change | What the build does | Status |
|---|---|---|
| Claim No Man's Land: being within 1" of an objective no longer gives control | Only models on or in the objective count, the most wins (U134) | Done |
| Claim No Man's Land: Sniper and Cast Them Down deeds removed | Neither was built; the scenario card now says they are gone | Done |
| Bloodletting also counts an INFECTION MARKER | Infection Markers not built | Not modelled |
| Trench Warfare: 6 duds | 6 of the 12 Mine Markers are duds (our 1.0.2 reading had 4) (U134) | Done |
| Trench Warfare: 5 turns, a 6th on a 3+ | Length roll at the end of Turn 5; Turn 6 on a 3+ (U134) | Done |
| Trench Warfare: the defender chooses half ducats or half Field Strength | Forces are not built | Not modelled |
| Victory or Death deed in every scenario | Campaign games only | Not modelled |
| Scenarios II, III, V to XII | Not built | Not modelled |

## Stage 4: battlekit and warbands (roster data)

Filled in as the data is changed.

## Stage 5: campaigns

Patrons, the Campaign Phase, promotions, skills and campaign glory-item rules are not modelled (the build plays single
games). Glory items that a single game uses keep their entries in the roster data, changed in stage 4.
