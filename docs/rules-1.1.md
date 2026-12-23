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
| Openings at least half the base wide can be passed through in one move | Built (U136, the owner chose "build it now"): while moving, only half the base's radius keeps clear of terrain that cannot be crossed (towers from the ground too), so a gap or doorway half the base wide lets it through; where a move or charge ends the whole base must be clear, and a charge that falls short inside a gap stops before it. The charge planner and its reference checker use the same widths. For the two oval bases the shorter size is used (U195) | Done |
| Jumping over gaps wider than the base and 1" deep | Built (U198): between towers or sheer hills, and over pits | Done |
| Forced moves defined; out-of-activation actions (no once-per-activation effects, no markers spent against forced rolls) | No such abilities are played yet | Not modelled |
| "Placed Down" equals "taken Down" | Already one status | Done |
| INFILTRATOR can always deploy up to 6" outside its zone | Built as the INFILTRATOR setup (U137); Forward Positions too | Done |
| PILGRIM: a Dash without ELITE must move towards a visible enemy | Built (U138) | Done |
| CONSUMABLE, INFECTION MARKERS, INNATE, LIMITED POTENTIAL, MERCENARY, SIN MARKERS, UNPROMOTABLE | Keyword list updated | Data |

## Stage 2: terrain

| Change | What the build does | Status |
|---|---|---|
| Smoke (new): blocks Line of Sight at any height, does not affect movement | A map piece can be Smoke: it blocks every sight line over it, even from a tower, gives no cover, and models walk through it; drawn as a see-through grey cloud. No content map has smoke yet (U133) | Done |
| No 3" minimum between terrain pieces | The layout check no longer asks 3" between pieces; Trench Lines' 1" from trenches and the ruins' own 3" to 9" stay. Generated maps keep 3" as a choice, so old map ids still make the same maps (U133) | Done |
| Players alternate placing terrain; golden rules of set-up; boundaries; moving and removing pieces | Our maps are fixed layouts | Placing in turns Done as an option (U199); moving and removing pieces not modelled |
| Hills replaced by raised ground; steep sides over 3" are sheer | No hills on our maps | Not modelled |
| A trench is a 2" to 4" corridor between raised ground | Our trench sections are drawn as trenches | Not modelled |

## Stage 3: scenarios

| Change | What the build does | Status |
|---|---|---|
| Claim No Man's Land: being within 1" of an objective no longer gives control | Only models on or in the objective count, the most wins (U134) | Done |
| Claim No Man's Land: Sniper and Cast Them Down deeds removed | Neither was built; the scenario card now says they are gone | Done |
| Bloodletting also counts an INFECTION MARKER | Built (U144) | Done |
| Trench Warfare: 6 duds | 6 of the 12 Mine Markers are duds (our 1.0.2 reading had 4) (U134) | Done |
| Trench Warfare: 5 turns, a 6th on a 3+ | Length roll at the end of Turn 5; Turn 6 on a 3+ (U134) | Done |
| Trench Warfare: the defender chooses half ducats or half Field Strength | Forces are not built | Not modelled |
| Victory or Death deed in every scenario | Campaign games only | Not modelled |
| Scenario IX, Fields of Glory | Built (U169): its own map, deeds and points; Death From Above built with the Diving Charge (U173, U174) | Done |
| Scenario XII, Great War | Built (U171): no Objectives or deeds, five Turns, no Morale Checks, VP for enemy models taken Out of Action by Cost (ducats / 10 + Glory / 3, rounded up); playable with rosters | Done |
| Scenario XI, The High Ground | Built (U174): five Objective towers (centre tallest), control by models on or within 1" (models on top win), secret Top Priority picks worth 3 + 3 at the end, 1 VP per Diving Charge kill, deeds Death From Above, Down with You, King of the Hill, and Back to the Mud (U175, the ledge Fall). Not built: Victory or Death (campaign). |
| Roster matches in other scenarios | Built (U171): the scenario chosen in the list (or the map's) is played with rosters: Claim No Man's Land, Trench Warfare, Fields of Glory, Great War, The High Ground, Supply Raid, Relic Hunt, Hunt for Heroes, Don't Breathe | Done |
| Scenario VII Supply Raid | Built (U176): caches, deployment caps, reinforcements each Turn, cache attacks, its deeds | Done |
| Scenario III Relic Hunt | Built (U177): six Reliquaries (two leave after Turn 1, two after Turn 2), Claim Reliquary ACTION, deployment cap 6 (a 40 mm base counts 2) with reinforcements each Turn, no Morale Checks, VP per claim each Turn, its six deeds | Done |
| Scenario II Hunt for Heroes | Built (U178): four ruin Objectives (near and control points each Turn), secret Marks and Asset, Unforeseen Events (fog halves Range, mud -2 DICE in melee), INFILTRATORS 8" from Objectives, deeds Sharp Shooter, Death From Above, High Risk High Reward, Kill their Leaders. Gun Battery and Machine Gun Emplacement built (U190); Deep Craters and Dangerous Fall built (U191) | Partly |
| Scenario X Don't Breathe | Stage A built (U179): the bigger warband attacks, 12 Gas Mine Markers (at least 8 in the 20" Gas Mine Placement Area, up to 4 in the defender's zone, 4 secret duds) halt within 3" like Trench Warfare's mines, a live one explodes and leaves a Gas Cloud (1 BLOOD MARKER on every model within 6" when it appears and on a model within 6" when it activates), deployment caps 6 and 6+D3 with reinforcements each Turn, trench VP each Turn as Trench Warfare, 4 VP per Bunker controlled at the end, attacking INFILTRATORS 8" from the Bunkers, the length roll after Turn 5. Stage B: Gas Clouds in a BLAST radius explode (+2 INJURY DICE, FIRE, survivors blown D3"), Demo Charges (Place and Detonate ACTIONs, 2 VP per Bunker), deeds Burning Sight, Combustive, Iron Lungs, Poisonous Rage. FIRE attack aimed at a cloud built (2026-12-12). Not built: Deep Breaths (cannot be completed), Intact Buildings (Bunkers are ruins) | Partly |
| Scenarios V, VI, VIII | Built (U192-U194, U196), see the end of this file | Done |

## Stage 4: battlekit and warbands (roster data)

New entries cite the changelog as their source; entries that only changed keep their 1.0.2 source with the new values.
Readings are in U135.

| Change | What the build does | Status |
|---|---|---|
| New keywords FUMBLE, INNATE, LIMITED POTENTIAL, MERCENARY, SIN MARKERS, UNPROMOTABLE | In the keyword list; FUMBLE played (U132), INNATE needs nothing in a match | Done |
| FUMBLE on frag, gas, incendiary, molotov, parasite, demonic aura and holy grenades, and Jaws of Iron | Keyword added | Done |
| Machine Gun 40 ducats; Incendiary Grenades 10 ducats; Book of Battle Prayers 4, Great Banner 6, Mobile Grand Cannon 8, Smokescreen 4 Glory | Prices changed, the Envy list's copies too | Done |
| Tormentor Chain is an armoury item (Heretics 3 Glory, Limit 2; Court 3 Glory, Hell Knights and Fallen Saint, Limit 2) | No longer campaign-only; in both armouries | Done |
| Pit Brand INNATE; Trench Dog called Trench Companion; Sniper Scope wording | Data | Done |
| A Bayonet needs a bayonet lug and does not count as a melee weapon | Builder check | Done |
| Principality: Combat Engineer Ranged +1, Melee +0; failing to defuse a mine no longer sets it off (Engineer and Sapper); Trench Mole note | Set Mine and Defuse Mine played (U146): a failed Defuse leaves the mine | Done |
| Pilgrims: War Prophet 90, Stigmatic Nun 60 | Prices | Done |
| Pilgrims: Great Flail/Scourge (15 ducats, Limit 1, 2-handed, +1 DICE, +1 INJURY DICE, CUMBERSOME, HEAVY) | New weapon, played | Done |
| Pilgrims: Nailed Cross becomes the Sanctified Giant's own INNATE equipment, NEGATE FEAR, GAS, SHRAPNEL | Equipment, played as before (U135) | Done |
| Pilgrims: Bodyguard does not work against an attack that hits several models (Sanctified Giant, Corpse Guard) | Played (U142): not against a blast, a scattered attack or Martyrdom | Done |
| Pilgrims: Castigator gains Path of Righteousness | Built: lifts the PILGRIM Dash limit within 6" (U138); its Whip of God part is not played | Done |
| Pilgrims: Martyrdom Device 25 ducats, now equipment with BLAST 3", CONSUMABLE, SHRAPNEL | Price and keywords; the Trigger ACTION is played as before (U115); its SHRAPNEL marker is not added | Data |
| Pilgrims: Minehelm (10 ducats, a Prisoner with a Martyrdom Device) | New equipment | Done (U162) |
| Pilgrims: Reliquary Walker loses Symphony of Slaughter | Ability removed | Done |
| Sultanate: Alaybozan 10 ducats and SHOTGUN | Played | Done |
| Sultanate: Alchemical Ammunition can move between models in a campaign | Wording | Done |
| Sultanate: Alchemical Fire, Al-inbiq Kit | New equipment | Done (U154, U163) |
| Sultanate: Corrosive Ammunition (10 ducats, Limit 5, ARMOUR PIERCING on the four alchemical guns) | Played (U135) | Done |
| Sultanate: Cloak of the Mountain gives -1 DICE more in Cover | Played (U135) | Done |
| Sultanate: Flame Cannon ASSAULT and friends near its targets hit | Data, and the flame line is played (U160) | Built |
| Sultanate: Gas Grenades in the armoury, Limit 4 | Added at 10 ducats, marked unverified: the changelog gives no price | Data |
| Sultanate: Halberd-Gun 30 ducats, ELITE, Limit 2, Shield Combo, +1 INJURY DICE, HEAVY | Played (Envy's copy too) | Done |
| Sultanate: Thunder Bombard +1 DICE | Data (the weapon is not played) | Data |
| Sultanate: Yuzbasi 75 ducats and always STRONG; Janissary Veteran 5 ducats for Mehteran; Janissaries swap Counter-Charge for Mehteran | Played (U135) | Done |
| Sultanate: Lions may buy CLEAVE 2 for 5 ducats | Played | Done |
| Sultanate: Brazen Bull 115 ducats, NEGATE SHRAPNEL, Living Battering Ram ACTION | Price and keyword played; the ACTION is built (U139) | Done |
| Sultanate: Temporal Assassin, Time Slip, Mastery of the Elements wording | Mastery of the Elements built as a roster choice (U140; the Elemental Change ACTION is named); Time Slip played (U143); Temporal Assassin played in the book's order (U149: second target named after the Charge Bonus, reworked 2026-12-12) | Not modelled |
| Heretics: Abyssal Claws once per Turn, its move draws no free strikes | Built (U158), not after a free strike | Data |
| Heretics: second Bombard Witch at a 1,000-ducat Threshold | Wording; not checked by the builder | Data |
| Heretics: Wretched of the Legions; Assault Beast loses its two-weapon rule | Renamed (the figure follows); ability removed | Done |
| Cult: Infested Rifle Semi-Sentient Bullets; Disease Carrier gives 1 marker however many hounds | Infection Markers are built (U144); these two wordings are not | Data |
| Cult: Plague Knight must have armour | Already checked by the builder | Done |
| Cult: Fly Thralls removed; Thralls take strains (Bursting Gut, Swarm Host, Leech Grip, Tapeworm Throng) | Fly Thrall gone; strains are upgrades; Swarm Host refused in matches, the others named | Data |
| Cult: Amalgam reworked (Movement 5", Ranged +0, Melee +1, Armour -1, its own Devouring Arsenal only, Absorb, Bombardment Horde upgrade) | Profile and kit changed; Absorb built (U141); the Arsenal's AUTOMATIC, CLEAVE and markers are named | Data |
| Court: Bound Gatling Gun, Iron Maiden Flail, Jaws of Iron, Sin Vessel | New kit | Data |
| Court: Arquebus 18"/Melee; Forked Abyssal Sword 35; Serpent Assault Gun 45; Ophidian Rifle IGNORE COVER and LONG RANGE; Restraining Muzzle; Torture Instrument 10 ducats, DEMONIC only, Torture ACTION | Data | Done |
| Court: spells paid with SIN MARKERS, Mortal Suffering, Perversion of God's Law, Black Heart and Raining Blood for every list, Slavemaster wording | SIN MARKERS, Mortal Suffering, Perversion, Black Heart, Blood Magic, Raining Blood, Burning Inferno played (U150, U151), Serpent Moon (U152) and Slavemaster (U153) played; the Shadow Hunter and variant spells named, not played | Partly |
| Court: Praetor Beacon of Corruption; Sorcerer 85 ducats, LEADER for 5, Burning Inferno for every Sorcerer; Hell Knight FEAR for 5 and Infernal Challenge | Data; LEADER, FEAR and Infernal Challenge played | Done |
| Court: Shadow Hunter cannot have shields, Bow of Lethe HELD and INNATE, Left-Hand Path reworked | Builder check and data | Done |
| Court: Pit Locust's stingers renamed | Played as before | Done |
| Court: Chain Fiend 35 ducats, Glory Lost instead of Hateful and Torturer | Data (Hateful is no longer on any entry; the engine keeps it, U125) | Done |
| Court: Wretched of the Court, Goaded Forth | Renamed (the figure follows); ability named | Done |
| Court: Fallen Saint Melee +2, NEGATE CUMBERSOME and DIFFICULT TERRAIN, a Tormentor Chain in one arm, Relentless, Totemic, Aura of Sin in place of the sin auras | Data; the chain is allowed by the builder | Data |
| Mercenaries (MERCENARY, INNATE kit, Witchburner, Ammo Monk, Observer, Scripture Guardian, Goetic Warlock) | Nine of the ten 1.0.2 mercenaries entered as Glory-priced entries (U168) | Done in the builder and in matches (stats, fixed kit, natural attacks); most of their own abilities are played without (U168) |

## Stage 5: version and records

| Change | What the build does | Status |
|---|---|---|
| The build plays rules 1.1 | The scenarios' rules version (in every state hash and record) and the roster files say 1.1; a roster saved under 1.0.2 still loads and is saved again as 1.1; records made before stage 1 are Unverifiable (replay version 4); simulation pins and golden records redone | Done |

## Missing content audit (2026-12-10)

The owner asked for the missing rules and content to be filled in from the newest published rules (the 1.1 digital
rulebook first, then the warband books, variant lists and FAQs). The official rules page refuses automated fetches,
and no free 1.1 rulebook text could be read, so the sources used are the summaries in our own roster data (each cites
its book and page: the 1.0.2 warband book or the 1.1 changelog) and pages the owner pasted. Where those are not
enough, the item is flagged, not guessed.

| Item | What the sources give | Status |
|---|---|---|
| Alchemical Fire | Bearer's attacks not affected by NEGATE FIRE (1.1 changelog) | Done (U154) |
| Shadow Hunter: Shadow-walker | Cost 2, before it Retreats no free strikes | Done (U155) |
| Shadow Hunter: Oracle Beast Cloak | Cost 3, once per turn after an Injury Roll for it, the result becomes No Effect | Built (U159): the roll is shown first (`InjuryForeseen`), then its player casts or keeps it; not after a mine (no Injury Roll event there) |
| Shadow Hunter: Left-Hand Path | Cost 2, on a Move or Dash it reappears up to 24" away, over 1" from enemies, "closer to the target if charging" | Built (U161) except the charge clause: the summary does not say how a vanishing charge works, so a vanishing is never a charge |
| Court variant spells (Coveted Position, What is Yours is Mine, Call of the Flesh, Exquisite Pain, Light of the Fallen, Too Proud to Fall, Charm of Acedia, Uncaring Gluttony) | Read from the official 1.0.2 warband book (costs read as SIN in 1.1) | What is Yours is Mine, Exquisite Pain, Coveted Position Done (U166); the five simplest abilities Done (U165); Body of Gold (GOLEM), Too Proud to Fall, Light of Samael, Charge of Hatred, Charm of Acedia, Forbidden Pleasures, Daemonium Meridianum, Call of the Flesh Done (U180-U187); Uncaring Gluttony Not modelled (equipment cannot be switched off mid-game) |
| Elemental Change (Alchemist) | Risky ACTION, on a Success the element becomes one of the other two | Built (U157): +1 DICE from the owner's pasted text; the element in play is `ModelState.Element` |
| Minehelm | Martyrdom Prisoner option (1.1 changelog p. 7) | Built (U162); the earlier "no price" note was wrong: the Pilgrims list sells it at 10 ducats |
| Al-inbiq Kit | Risky ACTION, remove up to D3 BLOOD or INFECTION MARKERS from a friendly ARTIFICIAL model | Built (U163); the range is our reading (1", like a Treat); 15 ducats in the Sultanate list |
| Abyssal Claws | Once per turn after taking a target Down or Out of Action: a 3" move with no free strikes, then may fight again | Built (U158) in the model's own activation, one straight leg; not after a free strike (named as played without) |
| Bursting Gut | A Burst ACTION or when an enemy ends a move within 3": every model within 3" takes a hit, -1 INJURY DICE, GAS and INFECTION, then the Thrall is Out of Action | Done: Burst ACTION (U156) and the reaction to an enemy ending a move within 3" (U164; chosen by the Thrall's player, our reading) |
| Flame Cannon | No Success Roll, a straight 12" line stopped by terrain taller than the firer, an Injury Roll for every other model it touches, friends within 1" of a hit enemy hit as with BLAST | Built (U160): aimed at a point for its direction; the line has no width (it hits a base it touches) |
| Oval bases (Plague Hound, Pit Locust) | No measuring rule in either book | Our reading (U170, U195): played as the round base of the same area (42 mm), with openings measured against the short side (30 mm) as 1.1 says; a true oval needs a facing and turning rules no book gives |
| Jumping across gaps, falling | Community quick-start sheet (core rules pp. 40-41 summarised) | Jumping down Done (U167); Falling Done (U172, towers up to 12"); Diving Charge Done (U173); ledge falls Done (U175); jumping across gaps Done (U198) |
| Gas Grenades price (Sultanate) | 10 ducats in our data | Checked 2026-12-10 against the Warbands of Trench Crusade 1.0.2 book: every armoury that sells Gas Grenades (three) asks 10 ducats; the 1.1 changelog gives no Sultanate price, so 10 stays, still marked unverified for the Sultanate |
| More scenarios | The core rulebook text was found; Fields of Glory (U169), Great War (U171), The High Ground (U174), Supply Raid (U176), Relic Hunt (U177), Hunt for Heroes (U178) and Don't Breathe (U179) built; the rest need new systems | Partly |
| Mercenaries | Official 1.0.2 warband book pp. 171-186 | All ten entered (U168); the Mamluk Faris as three loadout entries, one in all |

## Campaigns

Patrons, the Campaign Phase, promotions, skills and campaign glory-item rules are not modelled (the build plays single
games). Glory items that a single game uses keep their entries in the roster data, changed in stage 4.

## Scenarios built after the 1.1 update

- VIII From Below (U192): built. Source: a public compendium page and the community 1.0.2-to-1.1 changelog.
- V Armoured Train (U193): built; the 5" embankments and the bridge since U197. Same sources.
- VI Dragon Hunt (U194): built, climbing onto the Dragon too (U196). Same sources. Every scenario of the campaign tables is now built.
