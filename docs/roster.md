# Roster builder data (stages 1 to 4)

The roster builder reads plain JSON content files through `src/Roster`. Rules.Core never sees names, costs or
keywords: a match still gets only the model profiles built from a roster (stage 5). Rules version: 1.1 since
2026-12-08 (the 1.0.2 books with the changes in `docs/rules-1.1.md`). Files are written as 1.1; a file saved under 1.0.2
is still read, against the 1.1 lists. Any other version is refused.

Stage 1 shipped the catalogue format, the keyword vocabulary and the format checks. Stage 2 adds faction lists,
rosters and the roster validator. Stage 3 adds the builder screen. Stage 4 enters the official data: the catalogue
(core battlekit, Glory Items, each faction's own kit) and the faction lists, from the Digital Rulebook and *Warbands of
Trench Crusade*, under our own names, each value checked against its page. Rule texts are our own short summaries.
Factions shipped: The Principality, Pilgrims, The Sultanate, Heretics, The Cult and The Court, each with its book
variants. The Court's Seven Deadly Sins are seven lists ("Dedicated to Wrath" and so on): the standard list has only
the Goetic Powers open to every Court warband.

## Files

| File | What it holds |
|---|---|
| `content/roster/keywords.json` | The fixed keyword vocabulary (rules 1.1; pages 4 and 52-57): id, kind (`effect` or `tag`), what value it takes, page |
| `content/roster/catalogue.json` | Battlekit entries in the format below |
| `content/roster/factions/*.json` | One faction list per file: models, armoury, variants |
| `content/roster/practice-catalogue.json`, `practice-faction.json` | Invented practice data for the builder's own tests (`RosterBuilder.Practice()`) |
| a player's roster file | One warband: faction, variant, budget, models with their kit and upgrades |

Faction keywords use our faction names (Jason, 2026-10-30): PRINCIPALITY, PILGRIM, SULTANATE, HERETIC, CULT, COURT.

Every file starts with `"format": 1` and `"rulesVersion": "1.1"` (`"1.0.2"` is still read).

## Keyword values

| `value` | Meaning | Example in a catalogue entry |
|---|---|---|
| `none` | no value | `{ "id": "CRITICAL" }` |
| `number` | a whole number, 1 or more | `{ "id": "AUTOMATIC", "value": 2 }` |
| `inches` | a whole number of inches, 1 or more | `{ "id": "BLAST", "value": 3 }` |
| `text` | a word or phrase | `{ "id": "NEGATE", "value": "GAS" }`, `{ "id": "IGNORE", "value": "COVER" }` |

`+/- DICE`, `+/- INJURY DICE` and `+/- INJURY MODIFIER` are not keywords here: entries carry them as the numbers
`dice`, `injuryDice` and `injuryModifier` (-3 to +3).

## Catalogue entry

| Field | Required | Notes |
|---|---|---|
| `id` | yes | Ours and stable: lower-case letters and digits joined by hyphens. Unique |
| `name` | yes | Our display name (naming policy). Unique, ignoring case |
| `category` | yes | `ranged`, `melee`, `grenade`, `shield`, `armour`, `equipment` or `special` |
| `hands` | ranged and melee | 1 or 2. Never on grenade, armour or equipment |
| `rangeInches` | ranged and grenade | 1 or more. Only ranged, grenade and special entries have one |
| `alsoMelee` | no | Ranged weapons only: "x"/Melee" in the book |
| `cost` | no | `{ "amount": n, "currency": "ducats" or "glory" }`, or `null`. The shipped catalogue leaves it `null`: each faction's armoury prices kit |
| `keywords` | no | `[{ "id", "value"? }]`, ids from the vocabulary. A keyword with no value or a number may appear once |
| `dice`, `injuryDice`, `injuryModifier` | no | Default 0 |
| `rule` | no | `{ "summary", "page" }`: our own short summary and the page, never the book's text |
| `restrictions` | no | `[{ "kind": "eliteOnly" / "limit" (with `value`) / "shieldCombo" / "other" (with `text`) }]` |
| `source` | yes | `{ "book", "version", "page" }` |
| `status` | yes | `verified` (every value checked against its page), `unverified`, or `discrepancy` (needs a `note`) |
| `note` | for discrepancy | What the sources disagree on, for Jason's ruling |
| `naming` | yes | `keep`, `rename` or `review` (naming policy) |
| `campaignOnly` | no | True for Glory Items and other campaign-only kit |

## Checks

Loading never half-accepts a file: any problem refuses the whole file, and every problem is listed in words, for
example `entry "practice-sidearm": "hands" must be 1 or 2`. The checks cover: invalid JSON, wrong format or rules
version, missing or mistyped fields, duplicate ids and names, unknown keywords and wrong keyword values, impossible
numbers (negative costs, zero ranges, modifiers outside -3 to +3), weapon fields on non-weapons, and a discrepancy
with no note.

The checks catch format errors, not wrong numbers. Accuracy is checked against the source pages and Trench Companion
(cross-check only) in stage 4. The mapping from source names to display names is kept outside the repository.

## Faction list

| Field | Notes |
|---|---|
| `id`, `name` | Ours. Display names follow the naming policy (The Principality, Pilgrims, The Sultanate, Heretics, The Cult, The Court) |
| `alignment` | `faithful` or `fallen` |
| `budgetDucats` | Usually 700 |
| `specialRules` | `[{ "name", "summary", "page" }]`: our summaries, never the book's text |
| `models` | Warband entries, below |
| `armoury` | Armoury items, below |
| `kitGroups` | Optional. Groups of armoury items that share one limit, below |
| `variants` | Variant warbands, below |
| `source`, `status`, `note`, `naming` | As for catalogue entries |

**Warband entry (model).** `id`, `name`; `min` (default 0) and `max` (absent = no limit); `cost` (null while
unresolved); `movementInches` and `movementType` (e.g. `infantry`); `ranged` and `melee` as +/- DICE from -4 to +4,
or `null` for "-" (the field must be present); `armour` (0 to -3); `baseMm` as `[diameter]` or `[width, length]`;
`keywords`; `kitAccess`: `armoury` (anything in the armoury), `listed` (only the ids in `listed`) or `none`;
`startsWith` (battlekit included in the model's cost); `prices` (`[{ "kit", "cost" }]`: the model's own price for a
piece, e.g. a reduced-cost rifle); `upgrades` (`[{ "id", "name", "cost", "maxPerWarband"?, "keywords"?, "note"? }]`,
each bought at most once per model; `keywords` are added to the model); `abilities` (`[{ "name", "summary", "page" }]`);
`kitRules` (below); `source`, `status`, `note`, `naming`.

**Kit rules (`kitRules`, optional on a model).** Limits the book puts on one entry's battlekit:
`noCategories` (categories it cannot buy, e.g. `armour` for a model whose armour is built in), `onlyKit`
(`[{ "category", "kit": [ids] }]`: in that category only these pieces, e.g. a model limited to pistols),
`maxCostDucats` (no bought piece costs more), `mustHave` (categories it must carry), `mustHaveWeapon`,
`weaponsNeedKeyword` (e.g. `HEAVY`: its weapons must have it), `arms` (below), `note` (shown as a roster note). Bought
kit is checked against all of them; `mustHave` and `mustHaveWeapon` count everything the model carries, `startsWith`
included.

**Arms (`kitRules.arms`, for a model with more than two arms).** `count` (3 or more: weapons it can carry),
`twoHandedArms` (1 or 2: arms a 2-handed weapon uses), `heavyAsOneHanded` (how many 2-handed HEAVY weapons use one arm),
`maxTwoHanded`, `maxSameWeapon`. A shield uses one arm and never has Shield Combo. These replace the p. 69 hand limits
for ranged, melee and shields: the Fallen Saint is `{ count 3, twoHandedArms 1, maxTwoHanded 1 }` (p. 170). The
Amalgam had `{ count 6, twoHandedArms 2, heavyAsOneHanded 2, maxSameWeapon 2 }` (Warbands p. 140) until rules 1.1 gave it
its own weapons only; no entry uses `heavyAsOneHanded` or `maxSameWeapon` now, but the validator keeps them.

**Armoury item.** `kit` (a catalogue id), `cost`, `limit` (whole warband), `limitPerModel`, `only` (`[{ "keyword" }
or { "model" }]`: any one of them qualifies), `stipulations` (`bayonetLug`, `needsBayonetLug`, `shieldCombo`,
`headgear`, `consumable`), `from` (a faction id: the piece comes from that faction's armoury), `group` (a kit group id),
`needsKit` (a catalogue id the model must also carry, e.g. a Trench Companion option needs `trench-dog`), `status`, `note`.
An armoury lists a kit once, or once more for each `from`.

**Kit group.** `id`, `name`, `limit` (pieces from the group in the whole warband), `limitPerModel`, `needsUpgrade` (an
upgrade id the model must have bought to take any of them), `note`. Groups model "1 piece of Battlekit from the New
Antioch Armoury" (Weapon Collections, Warbands p. 95; Corrupt Merchants p. 120), Envious Eyes (p. 156), Knight of the
Rotten Cross (p. 128) and the Trench Companion's one Special Training (core p. 142; the kit group in the faction files is still named "Trench Dog training"). A variant may add its own groups.

**Variant.** `id`, `name`, `removeModels`, `addModels`, `modelCosts` (`[{ "model", "cost" }]`), `removeArmoury`,
`addArmoury` (an added item replaces the faction's item for the same kit and `from`), `kitGroups`, `budgetDucats` and `budgetGlory` (a
variant's own starting budget, when the book gives one), `specialRules`, `source`, `status`, `note`, `naming`.
Everything else is the faction's. A variant changes a model by removing it and adding a changed copy with the same id.
Book rules the format cannot express are kept as summaries in `specialRules` or a `note`, marked "not checked by the
builder" where a player must follow them.

Loading checks every id the file refers to (catalogue kit, models in variants, keywords), duplicate ids and names,
`min` against `max`, base sizes, dice and armour ranges, and that every listed piece has a price in the armoury (or
the variant's armoury) or the model's own prices.

## Roster

```json
{ "format": 1, "rulesVersion": "1.0.2", "name": "Mud Rats", "faction": "testers", "variant": "raiders",
  "budgetDucats": 700, "budgetGlory": 6,
  "models": [ { "entry": "captain", "name": "Old Bill", "kit": [ "pistol", "knife" ], "upgrades": [] } ] }
```

A model may also carry `"ammoGuns": [ "<gun id>", ... ]` (rules 1.1, U188): the gun each of its AMMUNITION pieces is
used for, in kit order (the book has the player say so at deployment; the roster keeps the pick). Left out, each piece
goes on the first gun that can take it. The builder's "used for: ... (change)" button sets it.

```text
```

`variant` and `budgetGlory` (default 0) are optional. A piece of kit may be listed twice (two pistols). A piece bought
from another faction's armoury is written `kit@faction`, e.g. `"bolt-action-rifle@principality"`.

Campaign play (docs/campaign.md) sends its forces with `"campaign": true` and, on a model, `"marks": [ "<skill or injury id>", ... ]`.
Marks are refused in any other roster.

## Roster validator

`RosterValidator.Check(roster, faction, catalogue)` returns the problems that make a roster illegal, notes for things
it does not check itself, and the totals in ducats and Glory. It checks:

- Warbands of Trench Crusade pp. 9-13: the warband entry exists in the faction or variant; `min` and `max` per entry;
  never more than 6 ELITE models (upgrades that add ELITE count); ducats and Glory Points each within their budget; a
  model or piece with no resolved cost cannot be taken; kit access (`armoury`, `listed`, `none`); "X only"; Limit for
  the whole warband (pieces bought, not what models start with) and per model; Headgear; Bayonet Lug; upgrades bought
  once per model and within `maxPerWarband`; kit groups (their limits and needed upgrade) and needed kit.
- 1.0.2 p. 69: one 2-handed or two 1-handed ranged weapons, the same for melee; one type of grenade; one suit of
  armour; one shield; no two pieces of equipment or special battlekit with the same name. A dual-purpose weapon (a
  pistol) counts only as a ranged weapon. With a shield: at most one 1-handed ranged and one 1-handed melee weapon, and
  a 2-handed weapon only when it and the shield both have Shield Combo. STRONG (p. 57) lets one 2-handed melee weapon
  count as 1-handed, except a CUMBERSOME one (p. 54). A model with `arms` is checked against those instead.
- Notes: unverified entries and kit, campaign-only kit, and each upgrade's `note` (conditions the validator cannot
  check, such as a limit that depends on the warband's total cost).

Mercenaries (U168) are ordinary model entries priced in Glory (`"currency": "glory"`), `max` 1, keyword MERCENARY, entered in each faction that may hire them. Most have `kitAccess` `none` and their fixed kit in `startsWith` (armour left out: it is already in the profile). The Scripture Guardian is in all six lists with `kitAccess` `armoury`, and buys its melee weapons there. Not checked yet: special conditions written in notes.

## Later stages

- Stage 3 (done): the builder screen, Build Your Own Roster on the main menu (docs/client.md). It shows the shipped
  factions, the chosen list's special rules and its budget (a variant's own budget when it has one). Raised sizes
  800, 900 and 1000 and a Glory toggle are on the builder (U243). A match holds both warbands to the host's shared limit.
- Stage 4: the official data for the six factions, including the Mercenaries (Glory, `max` 1). Gaps filled after 4b:
  the Trench Companion (`trench-dog`, 1 Glory) with Loyal Hound and its Special Training (+1 Glory each, only the
  trainings a faction may take); the Fallen Saint's three arms; kit from another faction's armoury, priced as in that
  armoury. The Amalgam no longer has arms: rules 1.1 give it only its Devouring Arsenal. Still a gap: rules marked
  "not checked by the builder".
- Stage 5a (done): `MatchReadiness.Check` turns a legal roster into the engine's warband (content format of
  `content/test-warbands.json`: Movement, round base, one ranged weapon's range, injury modifier and "/Melee", Armour
  from the model plus armour and shield, one Melee Weapon's injury modifier). **Refused by name:** a
  second ranged or melee weapon, grenades, equipment and other special battlekit. **Played without, by name:** weapon
  keywords, the model's keywords, abilities and upgrades; Armour past -3 is played as -3. The builder's Check lists
  both under "For a match". Tests: `MatchReadinessTests`.
- Stage 5b, hot-seat first (done 2026-10-31, Jason's choice): on the Play page, **Seat One plays** and **Seat Two
  plays** choose the practice warband or a saved roster. With two rosters, `Client.Core/RosterMatch.Prepare` checks
  both (legal and nothing refused, else the reason by name and nothing starts) and writes one content file with both
  warbands; the local server starts with `--warbands <file>`, which adds the scenario `roster`
  (`Match.Server/ScenarioCatalog.WithRosterMatch`, plain map unless a map is chosen); the window knows the names from
  `ContentNames.RosterContent`. No protocol or rules change. Tests: `RosterHotSeatTests`.
- Stage 5c, rosters online (done 2026-10-31): the Online page's **You play** chooses the practice warbands or a saved
  roster for **Host match** and **Join match**. `RosterMatch.PrepareOne` checks it in the window first; the roster
  file's text goes in `CreateMatch.roster` / `JoinMatch.roster` (docs/protocol.md) and the server checks it again
  with its own data (`Roster/RosterData.cs`, `Match.Server/RosterMatches.cs`). The host's match waits with a
  placeholder; when the second roster arrives the server builds the setup from both (`ScenarioSetups.FromContentText`,
  plain map unless one was chosen), restarts Seat One's copy and sends both rosters' names in `Welcome.warbands`.
  No rules, hash or record format change; records verify as any other (scenario `roster`). Tests:
  `RosterOnlineTests`, `RosterHotSeatTests`; UI check `play-roster-pickers` (hot-seat group). `trench-cli create roster --roster <file>` and
  `join <code> --roster <file>` host and join with a roster file (test `RosterCliTests`: two `--bot` players to the
  end). UI check `online-roster-match` (hot-seat group): the window hosts from the Online page with a saved roster on
  a server of its own, a second player joins with another, and the window shows both rosters' names. Not built: no UI
  check plays a whole roster match to the end in two Godot windows.
- Roster rules stage R1, dice (done 2026-10-31, Jason's choice "Dice first"; plan R1-R6 in the owner's project files):
  the model's Ranged and Melee DICE and its played weapons' DICE and INJURY DICE count in its attacks (interpretation
  U97). They travel in the content as `rangedDice`, `meleeDice`, `rangedWeaponDice`, `rangedWeaponInjuryDice`,
  `meleeWeaponDice`, `meleeWeaponInjuryDice` (left out when zero) and are no longer listed as played without; armour
  and shields still play only their injury modifier, so their dice would be named. A model whose Ranged or Melee is
  "-" is refused for a match if it has that kind of weapon. Tests: `ProfileDiceTests`, `ProfileDiceWireTests`,
  `MatchReadinessTests.TheModelsAndWeaponsDiceArePlayed`, `PreviewAgreementTests.AttackPreviewDiceIncludeTheModelsOwnDice`.
- Roster rules stage R2a, roll keywords (done 2026-10-31, Jason's choice "Keywords next"): a played weapon's CRITICAL,
  IGNORE ARMOUR, ARMOUR PIERCING, SHOTGUN, RISKY, PISTOL, IGNORE COVER, IGNORE LONG RANGE and IGNORE ELEVATED
  POSITION are played (U98) and travel as `rangedWeaponKeywords` / `meleeWeaponKeywords` (engine names, left out when
  empty); CUMBERSOME needs nothing in a match. Other keywords stay named under "played without". Tests:
  `WeaponKeywordTests`, `MatchReadinessTests.TheWeaponKeywordsTheEngineKnowsArePlayed`,
  `PreviewAgreementTests.AttackPreviewDiceIncludeWeaponKeywords`.
- Roster rules stage R2b, action keywords (done 2026-10-31): ASSAULT, HEAVY and RELOAD are played (U99) and travel the
  same way (`Assault`, `Heavy`, `Reload`). Tests:
  `ActionKeywordTests`, `MatchReadinessTests.TheWeaponKeywordsTheEngineKnowsArePlayed`,
  `PreviewAgreementTests.ActionPreviewsAgreeWithActionKeywords`.
- HEAVY limit (2026-10-31): the validator refuses more than one piece of HEAVY battlekit on a model (p. 55), or more
  than `kitRules.arms.heavyAsOneHanded` for a many-armed model. No shipped entry sets `heavyAsOneHanded` now; the
  Fallen Saint is the model with `arms`. Tests: `KitGapTests.AModelCanHaveOnlyOneHeavyPiece`,
  `KitGapTests.AnAmalgamCarriesOnlyItsArsenal`.
- Roster rules stage R3, second weapons (done 2026-10-31, Jason: "do 1 2 and 3 all together"): a model brings up to
  two ranged and two melee weapons into a match (U100); a dual-purpose Pistol is also its second Melee Weapon when it
  has fewer than two (and, with no Melee Weapon, the Pistol it fights with comes first). A third weapon of a kind is
  refused by name. CLEAVE (X) travels as `meleeWeaponCleave` / a second weapon's `cleave`, BLOCK as the `Block` keyword,
  and IMPERVIOUS armour and shields as `imperviousArmour` (their part of the Armour); none of these is listed under
  "played without" any more. Shield COVER and the shields' own rules still are. Tests: `WeaponChoiceTests`,
  `WeaponWireTests`, `MatchReadinessTests.ASecondRangedWeaponIsPlayed`, `.APistolIsTheOffHandWeaponBesideASword`,
  `.CleaveBlockAndImperviousArePlayed`, `WeaponChoicePreviewTests`.
- Roster rules stage R4a, grenades and markers (done 2026-10-31, the third part of that ask): a model's one type of
  grenade (p. 69) is played as its grenade (`grenade` in the content, thrown with key 6); SHRAPNEL, GAS and FIRE travel
  as `Shrapnel`, `Gas`, `Fire`; NEGATE SHRAPNEL, GAS or FIRE from the model's keywords (DEMONIC is NEGATE FIRE), its
  armour and shields, and equipment that is only NEGATE with no own rule (Gas Mask, Combat Helmet) travels as `negates`
  (U101). A second type of grenade, and grenades on a model whose Ranged is "-", are refused by name; other equipment
  still is. Every played piece's own rule is now named under "played without" ("Incendiary Grenades's own rule
  (p. 78)"), and so are BLAST and SCATTER until they are played. Tests: `GrenadeTests`, `GrenadeWireTests`,
  `MineTests.NegateShrapnelStopsTheMinesExtraMarker`, `MatchReadinessTests.AGrenadeAndNegateArePlayed`,
  `.ASecondGrenadeAndGrenadesWithoutRangedAreRefused`, `.DemonicIsNegateFireAndAPiecesOwnRuleIsNamed`,
  `GrenadePreviewTests`.
- Roster rules stages R4b and R4c, BLAST and SCATTER (done 2026-10-31, the rest of that ask): BLAST (X") travels as the
  weapon's blast radius (`rangedWeaponBlast`, a second gun's or grenade's `blast`; above 6" it is played as 6" and named),
  SCATTER as `Scatter` (U102, U103); neither is named under "played without" any more. Tests: `BlastTests`,
  `ScatterTests`, `BlastWireTests`, `MatchReadinessTests.AGrenadeAndNegateArePlayed`, `.BlastAndScatterArePlayed`,
  `BlastPreviewTests`.
- Roster rules stage R5a, DEADLY and BLAST at a point (done 2026-11-01, part 3 of Jason's "1 2 and 3 no mistakes"):
  DEADLY travels as `Deadly` and is no longer named under "played without" (U104); a BLAST weapon may be aimed at a
  point in a match (U105). Tests: `PointBlastTests`, `BlastWireTests.APointAttackAndADeadlyRollRoundTrip`,
  `MatchReadinessTests.DeadlyIsPlayed`, `PointBlastPreviewTests`.
- Roster rules stage R5b, model keywords and the first equipment (done 2026-11-01, same ask): a model's FEAR, NEGATE
  FEAR, TOUGH, STRONG (as NEGATE HEAVY), NEGATE HEAVY and LEADER, from its keywords and its battlekit, travel as
  `traits` and are no longer named. Equipment played in full: Unholy Relic, Troop Flag, Iron Capirote, Anfarro (+1 Melee),
  Sacred Geometry (+1 Ranged), Compound Eyes Helmet (+1 Ranged), Elixir of Life (TOUGH; "no effect" named on an
  ARTIFICIAL model) and Assassin's Leaf (STRONG); a CONSUMABLE piece is always used in a match (U106). HELD is checked:
  a model with a HELD piece carries one 1-handed weapon or a shield. Tests: `ModelTraitTests`,
  `MineTests.AToughModelSurvivesItsFirstMine`, `TraitWireTests`, `MatchReadinessTests.ModelKeywordsArePlayedAsTraits`,
  `.EquipmentThatGivesKeywordsOrDiceIsPlayed`, `.HeldKitLeavesOneHand`, `ModelTraitDisplayTests`.
- Roster rules stage R5c, AMMUNITION and Injury Roll battlekit (done 2026-11-01, same ask): AMMUNITION is loaded into the
  one gun that can take it (a keyword or +DICE; refused when two guns could, or with two pieces), Holy Smoke and
  Zealot's Draught travel as NEGATE FEAR and `injuryDiceTaken` -1, Grovelling Devotees as `meleeInjuryBonus` (U107). The
  builder lets a model carry two Devotees. Tests: `InjuryBattlekitTests`, `TraitWireTests.InjuryBattlekitRoundTripsAndIsLeftOutWhenZero`,
  `MatchReadinessTests.AmmunitionIsLoadedIntoItsGun`, `.SmokeDraughtAndDevoteesArePlayed`,
  `ModelTraitDisplayTests.InjuryBattlekitIsExplained`.
- Roster rules stage R5d, Risky-roll and Cover battlekit (done 2026-11-01, same ask): Pontiff's Crucifix travels as
  `keepsGoingAfterRisky`, Mountaineer Kit as `climbDice` 1, Musical Instrument as `fanfare` (HELD is checked by the
  builder), Cloak of the Mountain as `blendsIn` (U108). Tests: `RiskyBattlekitTests`,
  `TraitWireTests.RiskyAndCoverBattlekitRoundTripsAndIsLeftOutWhenDefault`, `MatchReadinessTests.RiskyAndCoverBattlekitIsPlayed`,
  `ModelTraitDisplayTests.RiskyAndCoverBattlekitIsExplained`.
- Roster rules stage R5e, Urn and Lamb (done 2026-11-01, same ask): the Urn of the Bitter Ashes travels as
  `sinisterWhispers`, the Sacrificial Lamb as `wardedByBlood` (U109). Tests: `AuraAndWardTests`,
  `MineTests.ALambKeepsOffAMinesFirstMarker`, `TraitWireTests.UrnAndLambRoundTripAndAreLeftOutWhenFalse`,
  `MatchReadinessTests.UrnAndLambArePlayed`, `ModelTraitDisplayTests.UrnAndLambAreExplained`.
- Roster rules stage R5f, COVER (done 2026-11-01, same ask): a shield with COVER travels as `hasCover`, a Shovel or Bronze
  Shovel as `digsIn`; using the Shovel as a weapon is named as played without (U110). Tests: `CoverKeywordTests`,
  `TraitWireTests.CoverKeywordRoundTripsAndIsLeftOutWhenFalse`, `MatchReadinessTests.CoverFromShieldsAndShovelsIsPlayed`,
  `ModelTraitDisplayTests.CoverKeywordIsExplained`.
- After R5f, Shovels as weapons (done 2026-11-01, Jason: "2 and 3 then 1"): a model with no other Melee Weapon fights
  with its Shovel (2-handed, no modifiers) or Bronze Shovel (a Trench Club with HEAVY); beside another Melee Weapon the
  Shovel's melee use is named (U111). Tests: `MatchReadinessTests.CoverFromShieldsAndShovelsIsPlayed`.
- Roster rules stage R5g, Crown of Hellfire and Damned Pact (done 2026-11-01): they travel as `burnsAtActivationEnd` and
  `burnsWhenTakenOut`; a match places their BLOOD MARKERS with `BloodMarkersPlaced` (U112). Tests: `BurnTests`,
  `TraitWireTests.CrownAndPactRoundTripAndAreLeftOutWhenFalse`, `MatchReadinessTests.CrownAndPactArePlayed`,
  `ModelTraitDisplayTests.CrownAndPactAreExplained`.
- Roster rules stage R5h, Medi-kit and Holy Water of Lalibela (done 2026-11-01, Jason: "2 and 1 then 3 no mistakes"):
  they travel as `treats` and `healingWaters`; a match plays the Treat ACTION (U113). Tests: `TreatTests`,
  `TraitWireTests.TreatRoundTripsAndIsLeftOutWhenFalse`, `MatchReadinessTests.MediKitAndHolyWaterArePlayed`,
  `ModelTraitDisplayTests.TreatIsExplained`.
- Roster rules stage R5i, Piston Legs (done 2026-11-01): they travel as `grindsToDust`; a match plays the Grind to Dust
  ACTION (U114). Tests: `GrindTests`, `TraitWireTests.GrindRoundTripsAndIsLeftOutWhenFalse`,
  `MatchReadinessTests.PistonLegsArePlayed`, `ModelTraitDisplayTests.GrindIsExplained`.
- Roster rules stage R5j, Martyrdom Device (done 2026-11-01): the Ecclesiastic Prisoner's upgrade travels as `martyrdom`;
  a match plays the Trigger Martyrdom Device ACTION (U115). Tests: `MartyrdomTests`,
  `TraitWireTests.MartyrdomRoundTripsAndIsLeftOutWhenFalse`, `MatchReadinessTests.TheMartyrdomDeviceIsPlayed`,
  `ModelTraitDisplayTests.MartyrdomIsExplained`.
- Roster rules stage R5k, Talismans (done 2026-11-01): a Blessed Icon or Unholy Trinket travels as `talismans` (a count,
  up to 2); a match asks its player after a failed Risky roll whether to use one (U116). Tests: `TalismanTests`,
  `TraitWireTests.TalismansRoundTripAndAreLeftOutWhenZero`, `MatchReadinessTests.TalismansArePlayed`,
  `ModelTraitDisplayTests.TalismanIsExplained`.
- Roster rules stage R6a, New Antioch abilities (done 2026-11-01): Absolute Faith, Expert Medic, Finish the Fallen,
  Shock Charge, Onward Christian Soldiers!, Assault Drill and Battlefield Demolition are played (U117); the faction keywords
  PRINCIPALITY and CULT and the keyword DEMONIC travel as traits. Tests: `NewAntiochAbilityTests`,
  `TraitWireTests.NewAntiochAbilitiesRoundTripAndAreLeftOutWhenFalse`, `MatchReadinessTests.NewAntiochAbilitiesArePlayed`,
  `ModelTraitDisplayTests.NewAntiochAbilitiesAreExplained`.
- Roster rules stage R6b, Aim and Fortify ACTIONS (done 2026-11-01): the Aim ACTION and the Fortify ACTION (The Principality
  and The Sultanate) are played (U118). Tests: `SelfActionTests`, `TraitWireTests.NewAntiochAbilitiesRoundTripAndAreLeftOutWhenFalse`,
  `MatchReadinessTests.NewAntiochAbilitiesArePlayed`, `ModelTraitDisplayTests.SelfActionsAreExplained`.
- Roster rules stage R6c, abilities that change a number (done 2026-11-01): Agile, Frightening Speed, Loping Dash, Mad
  Dash, Corpulent, Artificial Life, Undead Fortitude, Abiotic Life, Stealth Generator, Mubarizun, Counter-Charge, Memento
  Mori and Nailed Cross are played (U119). Tests: `NumberAbilityTests`, `TraitWireTests.NumberAbilitiesRoundTripAndAreLeftOutWhenFalse`,
  `MatchReadinessTests.NumberAbilitiesArePlayed`, `ModelTraitDisplayTests.NumberAbilitiesAreExplained`.
- Roster rules stage R6d, attacks without a weapon (done 2026-11-01): Teeth & Claws, Feeble Flailing, Crushing Blows,
  Poison Stingers and Overwhelming Horde give a weaponless model its attack, and the Trample ACTION is played (U120); oval
  bases (Plague Hound, Pit Locust) are played as ovals since U235. Tests: `TrampleAndHordeTests`,
  `TraitWireTests.TrampleAndHordeRoundTripAndAreLeftOutWhenFalse`, `MatchReadinessTests.AttacksWithoutAWeaponArePlayed`,
  `ModelTraitDisplayTests.TrampleAndHordeAreExplained`.
- Roster rules stage R6e, Enforced Orthodoxy and Laying on of Hands (done 2026-11-02): both ACTIONS are played (U121).
  Tests: `HelpingActionTests`, `TraitWireTests.HelpingActionsRoundTripAndAreLeftOutWhenUnset`,
  `MatchReadinessTests.HelpingActionsArePlayed`, `ModelTraitDisplayTests.HelpingActionsAreExplained`.
- Roster rules stage R6f, upgrades in matches (done 2026-11-02): Legionnaire, Zealot Strength, Janissary Veteran, Fearsome,
  Rapid Assault, Blind Rage and Kavass are played (U122); the builder refuses both Legionnaire upgrades or Kavass with Light
  Skirmisher on one model, and more Legionnaires than plain Troopers. Tests: `UpgradeRuleTests`,
  `MatchReadinessTests.UpgradesArePlayed`.
- Battlekit and abilities that were refused or named (done 2026-12-23): flying, AUTOMATIC, FLAMETHROWER, most weapons' own
  rules and many abilities (U200-U203), the battlekit that was refused, Trench Companions as models of their own and the
  ACTIONs abilities give (U204-U206), weapons fired harder, Hold Your Fire!, the Tenderiser Maul and others (U207). Only an
  Alchemist without an element, a gun on a model whose Ranged is "-" and a second type of grenade are refused now;
  everything else a match leaves out is named under "played without". Tests: `PerkTests`, `RiteTests`, `HarderKitTests`,
  `MatchReadinessTests`.
- The rest of the battlekit and abilities the repo has the rules of (done 2026-12-24, U208-U234): `Rules.Core.State.Gear`,
  played by `GearRules`; their names travel in the same `perks` list. What is left is in `docs/known-gaps.md`. Tests:
  `GearTests`, `GearPieceTests`, `GluttonyTests`, `AbilityActionTests`, `GearSoakTests`.
- Recorded upgrades and kit that were named as played without (done 2027-01-01): Hallucinogen Disguise (U244), the
  Bombardment Horde's swap to BLAST and SCATTER (U245) and Abyssal Claws after a free strike (U246) are played. Tests:
  `ForwardDeploymentTests`, `HarderKitTests`, `AbyssalClawsTests`, `RecordedRulesClientTests`,
  `MatchReadinessTests.TheDisguiseAndTheBombardmentArePlayed`.
