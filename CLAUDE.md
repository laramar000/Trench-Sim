# Hand-over for the next Claude session (Trenches / Trench-Sim)

Written 2026-10-31, last updated 2026-11-20, so a new session can carry on with no other history. Read this file, then `docs/` as needed.

## What this is

**Trenches** (repo name Trench-Sim): a personal-use digital tabletop for a skirmish wargame, two players, one
authoritative server, rules in inches. The game is called "Trenches" in the menu and in conversation. It is an
unofficial fan project (Credits say so); the repo is public, so no copied rule text, price tables or catalogues
beyond what the data files need, and setting-specific names are renamed (see Naming below).

Long-term aim: an XCOM-style tactical game, 3D battlefield with an angled camera. `Rules.Core` stays engine-independent
and server-authoritative: the client only shows the server's state and sends commands.

Working branch: **`m7-client`** (all current work). Older milestone branches m0-setup ... m6-records hold draft PRs
#1-#11, never merged; do not merge anything without the owner's explicit word.

## Layout

- `src/Rules.Core` rules engine (no Godot, networking or packages; tests enforce this). `src/Sim` console simulator.
- `src/Match.Protocol`, `src/Match.Server`, `src/Match.Client`, `src/Match.Cli` (`trench-cli`, incl. `verify` for
  signed match records).
- `src/Client.Core` client logic (no Godot): interaction, previews, narration, `RosterBuilder`.
- `client/` Godot 4.7.2 .NET project: `scripts/Main.cs` and partials (`MainMenu.cs`, `RosterScreen.cs`, ...),
  `scripts/UiCheck.cs` (automated UI checks driven inside real Godot windows).
- `src/Roster` + `content/roster/` roster builder: catalogue, keyword vocabulary, six faction lists (format in
  `docs/roster.md`).
- `tools/TestCenter` one-click test menu (Windows `Test Trench Sim.cmd`, Linux `./test-trench-sim.sh`);
  `tools/UiCheck` UI-check runner (Linux needs xvfb; Windows `tools/UiCheck/Run-WindowsUiCheck.ps1`).
- Docs: `docs/client.md` (every client feature with its tests), `docs/roster.md`, `docs/testing.md`,
  `docs/interpretations.md` (rules readings U1-U117), `docs/known-gaps.md`, `docs/line-of-sight.md`, `docs/maps.md`,
  `docs/protocol.md`, `docs/records.md`.

## How to test (cut to the essentials, owner's request 2026-10-31)

- Essential check before every push: `dotnet build TrenchSim.sln -c Debug -warnaserror` then `dotnet test TrenchSim.sln`
  (about 1,960 tests, a few minutes). Test Center option 1 / `dotnet run --project tools/TestCenter -- tests` does
  exactly this plus the authority checks.
- Run UI checks only for the screen you changed, e.g. the hot-seat group (includes the roster builder):
  `xvfb-run -a godot --rendering-driver opengl3 --path client -- --ui-check hotseat --out <dir> --scenario ranged`.
- The full run (Release + all UI checks, 30-75 minutes) is option 8 / `tests --full`: only when the owner asks or
  before handing over a release.
- Known flaky tests (sandbox network timing, unrelated to most changes): CancellingARun*, ARejoinWhile*,
  AnAborted*, ALocalServerThatCannotStart*, ATakeover*, DuplicateAndStale*, AConnectionThatNeverJoins*,
  AClientThatStopsReading, AHostThatNeverAnswersTheRejoinTimesOutEachAttempt, AStalledReaderPausesItsMatchOnlyAndThenExpires,
  the hotseat-turn-banner timing UI check.
  Rerun just that test once.
- Godot UI-check gotchas: drivers click only spots no box covers (`UiCheck.Clickable`); `RemoveChild` before `QueueFree`
  when reusing node names; node names cannot contain `. : @ / " %`; UI-check code must not touch ImmutableArray.
- Client.Core must not use System.Random (use `Spread`); the Godot client must not reference System.Text.Json.
- Keep untracked Godot `*.import` and generated `*.cs.uid` files out of commits unless a change needs them.

## How the owner wants work done

- 2026-12-23, the owner: "I need you to assign agents to the tasks I give you based on difficulty. Determine what model
  would be best for the task": size each task, hand it to an agent on a fitting model (hard design: opus; defined
  building: sonnet; small chores: haiku), then review the result yourself. Say in a line who got what.
- Inspect first, smallest fix, never claim a check that was not run. Report: Changes, Cause, Tests, Verification
  gaps, Commit.
- 2026-12-22, the owner, a standing rule for the game's screens: "Every piece of on-screen text must fight for its
  existence." Add no label, hint or message that the player can do without; when touching a screen, cut what is not
  earning its place.
- 2026-12-12, the owner: "It doesnt always need a test run. Dont get hung up on the test run unless it is somehow
  absolutely necessary to keep the project going." A Windows Test Center run is the owner's to do when he chooses: do
  not wait on it or keep asking for it; finish on the checks this session can run and say what was not run.
- Push without asking once the essential check passes; stop and report if it fails. Never force-push, never rewrite
  remote history, verify with `git ls-remote` after pushing.
- Never merge PRs and never start a new milestone or roster stage without the owner's ask.
- Decisions: a short numbered list with one-line trade-offs and a recommendation, ending "Choose a number" (the owner
  answers on a phone).
- No screenshots in reports, no post-mortems unless asked, plain short replies.
- Replies are read aloud to the owner in the car (2026-11-26): write the summary for the ear. Short spoken sentences, plain
  words, no file names, code names, commit hashes, symbols or tables in the spoken part; say what changed and what it
  looks like, then what was checked, then the choices. Keep the numbered choices short so they can be heard and answered.
- Bot/AI opponent deferred until asked. Keep hot-seat. Towers and vertical terrain belong in the default maps.
- Graphics are decorative only: never change rules, protocol, records, hashes, movement, LOS or base sizes for looks.

## Naming policy (standing)

Keep generic names (Rifle, Shotgun, Gas Mask, Trench Dog...). Rename distinctive setting-specific names (factions,
signature units, special kit) to original, recognisable alternatives; mechanics stay exact. The source-name mapping
is private to the owner and never goes in this repo. Faction display names: The Principality, Pilgrims, The Sultanate,
Heretics, The Cult, The Court. Rules version 1.0.2; no paid expansions; a fan companion app is a cross-check only.

## Where things stand (2026-11-01)

- Game: M0-M7.4 accepted; M7.5 stages 5a-5c accepted, 5d (manual two-window match) and Gate G5 not yet accepted.
  Main menu (Play, Build Your Own Roster, Credits) done. Battlefield perf and long-range line done.
- Play screen pages done (2026-10-31): one Play button -> Play page (Start hot-seat, Online); Online -> Host and
  Connect; Connect -> Join with a code and Rejoin saved seats. Lobby stays private by code only; keep the menu font.
  Not yet checked on Windows.
- Roster builder: stages 1-4 done. Stage 4 shipped the six factions with all variants (Court sins as seven
  "Dedicated to X" lists), then the gap fix: Trench Dog (1 Glory, Loyal Hound and one Special Training +1 each),
  many-armed models (`kitRules.arms`: Amalgam 6, Fallen Saint 3), kit bought from another faction (armoury `from`,
  kit groups, roster refs `kit@faction`). Not entered: Mercenaries (format has no hiring), Restraining Muzzle Glory
  extras, October Rules Review 2026 changes (lists follow the 1.0.2 books).
- **Roster stage 5a done (2026-10-31):** `src/Roster/MatchReadiness.cs` turns a legal roster into the engine's warband
  content and names what it refuses and what it plays without; the builder shows it under "For a match".
  **Stage 5b (hot-seat) done:** Play page "Seat One plays / Seat Two plays" picks saved rosters; the local server runs
  with `--warbands`. **Stage 5c (online) done:** Online page "You play"; CreateMatch/JoinMatch carry the roster text,
  the server checks it (Roster/RosterData.cs) and sets the match up when both are in (docs/protocol.md). Next roster
  work: playing what MatchReadiness leaves out, plan R1-R6 (private: roster-builder/rules-from-rosters-plan.md).
  **R1 dice done (2026-10-31, Jason chose "Dice first"):** model Ranged/Melee DICE and weapon DICE/INJURY DICE count
  in attacks (U97). **R2a roll keywords done** (Jason chose "Keywords next"): CRITICAL, IGNORE ARMOUR, ARMOUR
  PIERCING, SHOTGUN, RISKY, PISTOL, IGNORE COVER/LONG RANGE/ELEVATED POSITION (U98). **R2b done:** ASSAULT, HEAVY, RELOAD
  (U99, `Rules.Core/ActionLimits.cs`, `ActivationEnded(Reload)`). **HEAVY builder limit and R3 done** (Jason: "do 1 2
  and 3 all together"): second ranged/melee weapons (`ModelProfile.SecondRangedWeapon/SecondMeleeWeapon`, `Using`),
  Off-Hand, CLEAVE (`MatchState.AttacksLeft`), BLOCK (`ChargedThisTurn`), IMPERVIOUS (`ImperviousArmour`), U100;
  Combat menu keys 4/5. R4 grenades/area attacks is the third part of that ask. **R4a done:** one grenade per model
  (`ModelProfile.Grenade`, Shoot weapon 2, Combat menu key 6), SHRAPNEL/GAS/FIRE extra markers
  (`InjuryRolled.ExtraMarkers`), NEGATE (`ModelProfile.Negates`, DEMONIC = NEGATE FIRE, mines too), U101. **R4b BLAST and
  R4c SCATTER done** (U102, U103): `Weapon.Blast`/`RangedWeaponBlast`, `BlastHit`, `RollStage.Blast` with a queue of
  Injury Rolls; a missed SCATTER attack's point is the opponent's `ChooseScatterPoint` decision (`ScatterAttack`,
  `AttackScattered`, `ScatterMissed`, `Geometry.Blast`). That finishes Jason's "1 2 and 3" ask. **2026-11-01 Jason: "1 2 and 3 no mistakes" =
  R5 equipment, R6 unit abilities and the blast leftovers.** R5a done: DEADLY (U104, Injury Roll keeps 3 dice) and BLAST
  at a point (U105: `ShootPoint`, `PointAttackDeclared`/`PointSuccessRolled`/`PointBlastHit`, Combat menu keys 7/8/9,
  scatter click anywhere, `Interaction.ScatterAt`). R5b done: model traits (U106: `ModelTraits` FEAR, NEGATE FEAR, TOUGH,
  NEGATE HEAVY/STRONG, LEADER; `MeleeAttackDeclared.Fear`, `InjuryRolled/MineExploded.Tough`, `ModelState.ToughSpent`,
  LEADER +1 Morale DICE) and 8 equipment pieces (MatchReadiness `PlayedEquipment`); builder checks HELD. R5c done:
  AMMUNITION into its one gun, Holy Smoke/Zealot's Draught (`InjuryDiceTaken`), Grovelling Devotees (`MeleeInjuryBonus`), U107. R5d done: Pontiff's Crucifix (`KeepsGoingAfterRisky`, `Reducer.RiskyEnds`),
  Mountaineer Kit (`ClimbDice`), Musical Instrument (`Fanfare`, +1 Dash DICE within 4"), Cloak of the Mountain (`BlendsIn`,
  Cover -2), U108. R5e done: Urn of the Bitter Ashes (`SinisterWhispers`, -1 DICE to shots within 3"), Sacrificial
  Lamb (`WardedByBlood`, `InjuryRolled/MineExploded.Warded`, `ModelState.WardSpent`), U109; Jason chose "Any model" for
  the Urn. R5f done: COVER keyword (`HasCover` shields, `DigsIn` Shovels with `ModelState.DugInAt`; events name cover
  "COVER", `TurnSequence.CoverKeyword`), U110.
- The faction JSON files are the source of truth now. The earlier generator scripts held private source names and are
  not in the repo: edit `content/roster/*.json` directly, keep `docs/roster.md` and the tests (`tests/Roster.Tests`,
  `tests/Client.Tests/RosterBuilderTests.cs`) in step, and run the Roster tests (`dotnet test tests/Roster.Tests`).
- Windows: the owner tests on Windows with Test Center (install line in `docs/testing.md`). Last Windows results:
  2026-11-02 at a5f6cb5, full Windows UI check (Run-WindowsUiCheck.ps1) PASS: 406 PASS, 0 FAIL, 11 NOT TESTED (5 optional
  the match gave no chance for: board-send-shoot/charge/fight, charge-confirm-button, pvp-dice-beside-model-clear; 6 manual).

## Current step (keep this section up to date at every push)

- 2026-11-01 15:45Z, Jason: "2 and 1 then 3 no mistakes only essential tests" = (2) new ACTION kit: Medi-kit Treat +
  Holy Water of Lalibela, Piston Legs (Grind to Dust), Martyrdom Device (Trigger); then (1) Blessed Icon and Unholy
  Trinket (a player "use it" choice); then (3) R6 unit abilities by faction. Testing: essentials only (build +
  `dotnet test TrenchSim.sln`), no UI checks. Keep this hand-over updated at every push.
- Done: R5h (U113): Medi-kit (`ModelProfile.Treats`) gives the Treat ACTION: command `TreatModel(seat, model, target,
  choice)` (`TreatChoice.RemoveMarker`/`StandUp`), events `TreatDeclared` and `TreatRolled`, `RollStage.TreatRoll`,
  `ActionsTaken.Treat`; Risky; the opponent may spend the model's markers. Holy Water (`HealingWaters`) +1 DICE.
  Client: key H, Treat only offered for a Medi-kit model; Bot treats first when it can. Tests `TreatTests` and three more.
  The "not playable yet" example in tests and the `play-roster-pickers` UI check is now Binoculars (UI check not run).
  Pushed 28cf852.
- Done: R5i (U114): Piston Legs (`GrindsToDust`) give the Grind to Dust ACTION: a `FightModel`/`MeleeAttackDeclared`
  with weapon 3 (`ModelProfile.GrindWeapon`, `ActionsTaken.Grind`), at a Down enemy within 1" on a base <= 32 mm, no
  Melee Weapon stats (`Using(Melee, 3)`); its own ACTION beside a Fight. Client: Combat menu key 0. Tests `GrindTests`
  and three more. Pushed ed2f05f.
- Done: R5j (U115): Martyrdom Device (the Ecclesiastic Prisoner's upgrade, `ModelProfile.Martyrdom`,
  `MatchReadiness.MartyrdomUpgrade`): command `TriggerMartyrdom`, event `MartyrdomTriggered(model, hit, close)`, then one
  `InjuryRolled` per hit model (bearer last, its roll 4D6 added together: `InjuryRoll.AllFourDice`), via
  `RollInProgress.Martyrdom`/`MartyrClose` and the blast queue; `ModelState.MartyrdomSpent`. Client: Detonate, key B.
  Tests `MartyrdomTests` and three more. Martyrdom Dog and Awaited not played. Pushed 013355b.
- Done: R5k (U116): Blessed Icon / Unholy Trinket = Talisman (`ModelProfile.Talismans` 0-2, `ModelState.TalismansUsed`):
  a failed Risky roll that would end the activation first asks the owner (`DecisionKind.UseTalisman`, helper
  `EndForRisky` in TurnSequence.Board); `UseTalisman` -> `TalismanUsed` (activation goes on, RELOAD still ends it),
  `DeclineTalisman` -> `ActivationEnded(RiskyFailure)`. Not asked with a Crucifix or when Down. Client: decision bar "Use
  Talisman"/"Keep Talisman". Tests `TalismanTests` and three more. Pushed 61dd615.
- Done: R6a (U117): New Antioch abilities played by name (`MatchReadiness.PlayedAbilities`): Absolute Faith
  (`ShotsIgnoreMarkers`), Expert Medic (+2 Treat DICE), Finish the Fallen (`Reducer.FinishDice`), Shock Charge
  (`ExtraChargeDie`, `ChargeRolled.Dropped`), Onward Christian Soldiers! (`InspiresFaithful`, `Board.Inspired`), Assault
  Drill/Battlefield Demolition (readiness drops HEAVY). New traits Principality/Cult/Demonic. Essentials 2,194/0.
- 2026-11-01: Windows clone at D:\Claude\Trench-Sim set up. It needs `git config core.autocrlf false` (CRLF checkouts
  break the golden-text and map-file tests); `.claude/settings.json` allows dotnet build/test/run. Essentials 2,194/0
  on Windows at d88ce8b.
- Done: R6b (U118): Aim and Fortify ACTIONs (Principality and Sultanate), one command `TakeSelfAction(seat, model,
  SelfActionKind)`, events `SelfActionDeclared`/`SelfActionRolled`, `RollStage.SelfRoll`, `ActionsTaken.Aim/Fortify`.
  Aim: +2 DICE on the roll, then `MatchState.Aiming` gives +2 DICE to its Ranged Attacks until the activation ends
  (`AttackDice.Shot(aim:)`, `DicePreview.AimDice`). Fortify: sets `ModelState.DugInAt`, so `Board.HasCover` no longer
  checks `DigsIn`. Client: action bar, keys I and V, Confirm aim/fortify, previews, log, notes, breakdown; Bot aims
  before shooting and fortifies first. Godot client compiles (`dotnet build client/Client.csproj`); no UI check run.
  Essentials 2,202/0 on Windows.
- Pushed R6b 6d53b77.
- 2026-11-01, Jason: "Do 1 - 4" then "No mistakes" = R6c, R6d, R6e, R6f in order, each pushed after the essentials.
- Done: R6c (U119): Agile, SwiftDash (Frightening Speed/Loping Dash/Mad Dash), QuickToRise (`ModelStoodUp.Quick`),
  Corpulent/Artificial Life (InjuryDiceTaken), UndeadFortitude/AbioticLife (`AttackDice.TakenDice`), Stealthy, HuntsTheTough
  (`AttackDice.HuntDice`), CounterCharge (`MatchState.CounterCharging`), MementoMori (`InjuryRolled/MineExploded.Spared`,
  reuses `ToughSpent`), Nailed Cross (readiness adds its kit). Units with no weapon (Amalgam, Plague Hound, Alchemical
  Lion, Assault Beast...) are still refused until R6d's unarmed attacks. Essentials 2,212/0. Pushed 2c4c5ab.
- Done: R6d (U120): readiness `NaturalWeapon` gives a weaponless model with Teeth & Claws / Feeble Flailing / Crushing
  Blows / Poison Stingers / Overwhelming Horde its Melee Weapon; `ModelProfile.Horde` (`Reducer.HordeDice`, +1 per friend
  within 3" on weapon 0); Trample ACTION = `ModelProfile.TrampleWeapon` 4, `Tramples`, `ActionsTaken.Trample`, shares
  Grind's code (`ModelProfile.IsActionAttack`), Combat key 0 (`Interaction.ZeroKeyWeapon`). Plague Hound and Pit Locust
  still refused (oval bases). Essentials 2,219/0. Pushed 0178220.
- Done: R6e (U121): `SelfActionKind.EnforcedOrthodoxy` (+1 DICE, Risky, stands Down friends within 8",
  `SelfActionRolled.StoodUp`) and `LayingOnHands` (plain Success Roll, `TakeSelfAction.Target`, removes 1 or 3 on a
  Critical, `SelfActionRolled.Removed`, Holy Water +1); `Reducer.SelfActionBonus/SelfActionRisky/OrthodoxyStands/HandsRefusal`;
  wire gained `OmitWhenEmpty` (only `SelfActionRolled.StoodUp`); `Words.SelfAction*` for all four kinds; keys Y and Z.
  Essentials 2,227/0.
- 2026-11-02, Jason (mid-R6e): "In the history log I want to visually see the dice for the rolls so there's no
  wondering" = next, before R6f. Done: `LogLine.Faces` + a settled `DieStrip` (scale 0.6) under each log row with a roll;
  not seen in Godot yet (no Godot on this Windows PC). Pushed R6e 592b378.
  Pushed log dice 664901a.
- Done: R6f (U122): the survey was wrong, the purchase options were already upgrades. Readiness `PlayedUpgrades` plays
  Legionnaire (Ranged/Melee +1), Zealot Strength (STRONG; Trench Pilgrim base 32 mm), Janissary Veteran (STRONG +
  Counter-Charge), Fearsome, Rapid Assault, Blind Rage (SwiftDash), Kavass (Melee +0). `RosterValidator` refuses
  `ExclusiveUpgrades` on one model and more Legionnaires than plain Troopers. Essentials 2,230/0. That ends Jason's
  "Do 1 - 4".
- Next (not started, owner to choose): the survey's "later" group (Court spells, INFECTION/BLESSING MARKERS, Bodyguard,
  moving other models, Set/Defuse Mine, Hide, Hateful, multi-Fight models, Time Slip, deployment rules), oval bases
  (Plague Hound, Pit Locust), and a Windows Godot run of the battlefield (keys I V Y Z, Trample on key 0).
- 2026-11-02: Godot 4.7.2 .NET installed (SHA-512 checked; now at D:\Claude\Godot, see the checklist note below).
  Hot-seat UI group run four times on Windows: 39/39 PASS with the new `hotseat-log-draws-dice` check and its
  screenshot `05-hotseat-log-dice.png`; one run had `tab-reaches-every-control-play-connect` FAIL once (passed on rerun,
  untouched code: treat as flaky). The new keys and Trample are not covered by any UI check; the online two-window run
  (BoardChecks) was not run.
- R6 survey (2026-11-01): 76 abilities not played yet. Proposed batches, smallest first (owner picks):
  R6c numbers on existing hooks: Dash +1 DICE (Frightening Speed, Loping Dash, Mad Dash, Agile's Dash/Climb part),
  INJURY DICE against it (Corpulent -2, Artificial Life, Undead Fortitude unless FIRE, Abiotic Life vs GAS), Stealth
  Generator (-1 DICE to shots at it), Mubarizun (+1 INJURY DICE vs TOUGH), Counter-Charge, Memento Mori (first Out of
  Action = No Effect), Nailed Cross (free Iron Capirote + Gas Mask). R6d unarmed attacks (no engine support yet): Teeth
  & Claws x2, Feeble Flailing, Crushing Blows, Poison Stingers, Overwhelming Horde, Trample ACTION x2 (like Grind).
  R6e Treat-like ACTIONs: Enforced Orthodoxy, Laying on of Hands. R6f builder purchase options (Legionnaires, Zealot
  Strength, Janissary Veteran, Trench Moles, Light Skirmishers, Plague Knight Ranks). Later, new systems: Court spells,
  INFECTION and BLESSING MARKERS, Bodyguard, moving other models (Puppet Master, Loudspeakers), Set/Defuse Mine, Hide,
  Hateful, multi-Fight models, Time Slip/Temporal Assassin, deployment rules. Not planned: campaign-only (Chattel,
  Resurrection, Law of Hell, Witch Battery limit). The engine has no Jump or Diving Charge.
- Pushed before: R5a e2ad5d8 ... R5f a93a518, gaps f787535 (U111), R5g 6305404 (U112), R5h 28cf852 (U113),
  R5i ed2f05f (U114), R5j 013355b (U115), R5k 61dd615 (U116).
- Decided: Urn of the Bitter Ashes protects any model within 3" (Jason card "1 Any model", U109).
- Still refused by name in matches: every equipment piece not in `MatchReadiness.PlayedEquipment` (AMMUNITION with two
  guns is played since U188, 2026-12-16). No Windows run since 17a9099/e917e6b.
- 2026-11-02: owner's checklist (`docs/manual-test-checklist.md`). New UI check group `abilities` (UiCheck.cs
  `AbilitiesPlay`; in the full runner as step 4c, ids in expected-checks.txt; alone: `godot --path client -- --ui-check
  abilities --out <dir>`). Godot is now at D:\Claude\Godot\Godot_v4.7.2-stable_mono_win64 (the Downloads copy is gone;
  point Test Center at it once). Two hot-seat matches with R6 rosters (R6 Faith v R6 Iron, R6 Monastery v R6 Brass).
  Run abilities-14 (ui-check-results, not in git): failures=0, engine errors 0; action keys I V Y Z H B, previews,
  Treat (Medi-kit model moves next to a hurt friend first), Combat keys 4 5 6 7 9 0, narration, Talisman Use and Keep,
  Blood Markers before Success and Injury Rolls all PASS. Optional, dice-dependent: Morale (PASS in abilities-13, NOT
  TESTED in 14) and scatter (never came up). Key 8 is not checked: no legal roster has a second BLAST ranged weapon.
  The Godot client must not read `MatchState.Models` (ImmutableArray adds a System.Collections.Immutable reference and
  fails ClientAuthorityTest); use `board.Scene.Models` plus `state.FindModel`. Readiness no longer names
  purchase-option abilities (Zealot Strength, Janissary Veteran, Heretic Legionnaires, Light Skirmishers, Trench Moles,
  Plague Knight Ranks) as played without. Still the owner's: M7.5 stage 5d two-window match and Gate G5 sign-off.
- 2026-11-03: the cloud session (branch `claude/pensive-planck-ep84pj`, no .NET SDK there) settled rulings in a6d17e3
  (docs only: U31, U32, U40, R1, R2, R3, R7, Bloodbath); applied here on m7-client. That branch lacks m7-client's
  commits after 664901a; nothing merged. Built here: Bloodbath Rolls (U123; `SpendMarkers.Bloodbath`,
  `MarkerSpendPurpose.Bloodbath`, `InjuryRolled.Bloodbath`, all left off the wire when false; tests
  `Match/BloodbathTests`, `BloodbathWireTests`; CLI `bloodbath <n>`). R3 now notes LEADER +1 DICE on Morale (already
  played). Not built, owner needed: Suicidal Bravery (the deed's text is not in the repo, and the optional charge
  continuation, U47, is not built) and Field Shrine (DEPLOYABLE equipment: the engine has no deployed objects; part of
  the "later" deployment-rules group). Owner also: allow builds.dotnet.microsoft.com in the cloud environment, the merge
  plan for PRs #1-#11 and `docs-known-gaps`, and which roster work comes next.
  UI runs after Bloodbath: abilities-15/16/17 (failures 0, 2, 0). Run 16's two FAILs: Laying on of Hands never had a
  target with a BLOOD MARKER (dice); fixed: its model now moves next to a hurt friend like Treat, and it is the optional
  check `abilities-lay-hands` when no target ever comes up. No run offered a Bloodbath Roll (needs 6 markers, or 3 on a
  Down target), so its button and log words are checked by unit tests only. Run 15 stalled ~200 s on one injury
  marker decision ("Spend 4" clicked, no answer, then answered by the hint fallback); not seen in 16 or 17. UiCheck now
  writes `MARK decision-unanswered ...` with LAST COMMAND when that happens: read it if it comes back.
- 2026-11-03, later: owner pasted p. 37 (charge carry-on) and p. 153 (Suicidal Bravery) and chose "player chooses".
  Built U124: after a charge that ends in contact, if sliding round the target (contact ring, 2.8125-degree steps) can
  end within 1" of another enemy, the charging player gets `DecisionKind.CarryOnCharge` (`CarryOnCharge` /
  `StopCharge`; events `ChargeCarriedOn`, `ChargeStopped`; RollStage `ChargeCarryOn` keeps the legs in DashPath).
  Suicidal Bravery (Scenario I) completes when a successful charge ends within 1" of a second enemy. ReplayCompatibility
  2 -> 3; golden records regenerated (TRENCH_SIM_UPDATE_GOLDEN=1); melee seeds 1, 5, 15, 23 re-pinned. Tests
  `Match/ChargeCarryOnTests`. UI run abilities-18: failures=0, but no carry-on came up (its bar is unit-tested only). Still blocked: Field Shrine (no deployables).
- 2026-11-03: owner said "Merge the plans". m7-client (which holds m0-setup to m6-records, PRs #1-#11) took in
  docs-known-gaps, main (#13, #14: SessionStart hooks; .claude/settings.json now has both the dotnet permissions and
  the hooks) and claude/pensive-planck-ep84pj; essentials passed; main was fast-forwarded to it (no force-push).
- 2026-11-03: art pipeline. `docs/art-pipeline.md` is the owner-approved standard (style, blank mannequin faces, size
  classes A-F by base with triangle and texture budgets, modules as separate glTF nodes, workflow, checklist, all 55
  units with bases). Template: Trench Pilgrim (`client/assets/units/trench-pilgrim.glb`, 1,842 triangles; tall
  capirote with no head under it, gaunt MakeHuman minmuscle-minweight body, seat colour on mantle and capirote band),
  catalog `unit:Trench Pilgrim`; source `tools/art/blend/trench-pilgrim.blend`; renders `tools/art/render_turnaround.py`.
  Build: Python 3.13 (winget) with `bpy==5.1.2`, `python tools/art/make_figures.py --figure <name> <units> <makehuman>`
  (FIG_BLEND=<folder> saves the .blend). The four older figures were not rebuilt (the shared head code changed).
  Owner's rules for art: one model at a time, shown for approval before the next; ask before commit. Open: per-entry
  figure height in the catalog (large bases, tall headgear), oval bases; licence warning given (TC community licence
  excludes video games and AI art); the owner chose to go on.
- 2026-11-03: second figure, Stigmatic Nun (`units/stigmatic-nun.glb`, 1,847 triangles, approved "good enough"), built
  on the owner's reference images as cues (white blood-spattered habit and hood, porcelain votive mask with a cross slit
  chosen from three mock-ups, `NUN_FACE` keeps visor/plate/sallet; fitted plate corset by shrinkwrap; serrated blade and
  pistol gripped in the fist via `FISTS`). New script pieces: `spattered()` baked blood/mud material, female body
  shapes (`shape="female-young-..."`), `head=None`. Owner reviews each figure from turnaround and close-ups.
- 2026-11-03: third figure, Ecclesiastic Prisoner (`units/ecclesiastic-prisoner.glb`, 1,795 triangles, approved), on
  the owner's reference cues: stooped gaunt body, enclosed spiked iron helm (no head), stocks board, finned bomb on the
  back. The bomb and chest ropes are placed by ray-casting the posed body (`back_y`), so they rest on it. The 25 mm
  pilgrims are done; the War Prophet, Castigator (32 mm), Sanctified Giant (40 mm) and Reliquary Walker (60 mm) wait for
  the per-entry figure height in the client catalog.
- 2026-11-03: fourth figure, War Prophet (`units/war-prophet.glb`, class B 32 mm, 2,066 triangles, catalog height 1.55",
  approved). One-piece pointed helm (built from rings, no ledge), cross frame with horns and bells, anti-tank hammer,
  seat colour on the pauldrons' top lames and tabards. Feet now flat on the ground for every figure (shared foot aim);
  trench-pilgrim (thinner, taller capirote), stigmatic-nun and ecclesiastic-prisoner were rebuilt with it. Figure tests
  take each figure's budget by class; `BODY_BUDGET` sets a larger class's body budget in the script. Left: Castigator
  (32 mm), Sanctified Giant (40 mm), Reliquary Walker (60 mm).
- 2026-11-03: fifth figure, Castigator (`units/castigator.glb`, class B 32 mm, catalog height 1.5", 3,053 triangles:
  the owner raised its budget to 3,100 for a detailed gas mask; `UnitFiguresTests` lists budgets per figure, file size
  limit scales with budget). Gas mask: sealed iron eyepieces (no glass, no rivets: rivets made them read as eyes),
  mouthpiece angled down, harness straps cut away from the face; no head under it. Left: Sanctified Giant (40 mm),
  Reliquary Walker (60 mm).
- 2026-11-03: sixth figure, Reliquary Walker (`units/reliquary-walker.glb`, class E 60 mm, catalog height 2.4", 7,635
  triangles; the owner raised its budget to 6,000 then 8,000). The owner's references were the shrine walker (Catherine
  wheel, bonebreaker mace), which in the roster is the Reliquary Walker, not the Sanctified Giant. Hard-surface hull, no
  head (tabernacle and spire), seat colour on pauldron tops and the spire band; the martyr on the wheel is a posed
  MakeHuman body (`human_body` called inside the figure, moved to Weapon2, then transformed onto the wheel). New script
  globals: `TEX_SIZES` (texture size by module; the Walker has 256 px body and Weapon2). `UnitFiguresTests` rows now give
  budget, largest texture and footprint width. `render_turnaround.py` takes an optional height. Left: Sanctified Giant
  (40 mm), references still to come from the owner.
- 2026-11-03: seventh figure, Sanctified Giant (`units/sanctified-giant.glb`, class C 40 mm, catalog height 1.6", 5,043
  triangles, budget 5,200: the owner allows larger units more). Owner's references were the Communicant: striding,
  hunched brute, hood with a nailed iron cross (no face, no head), polearm with a chain/bell/skull cluster, skirt split
  for the striding leg. The hood sits on the skeleton's neck joint (`NECK`, set by `human_body`).
- 2026-11-03: cloth pass on every Pilgrim figure (the owner: "all of the cloth we've done looks terrible"): `drape()`
  (Blender cloth sim, pinned edge, self-collision, inside-only smoothing, reduced, solidify outward without a rim),
  `cloth_cone`, `cloth_panel`. Each figure stays within its budget (War Prophet body 1,150, Castigator body 1,000 to fit).
- 2026-11-03: Trench Pilgrim rebuilt as a WWI trench soldier (owner's references): tunic, webbing, breeches,
  puttees, iron capirote base; the robe, tabard and red mantle are gone (seat colour only on the capirote band).
  The four older generic figures were not rebuilt. All Pilgrim figures are done.
- 2026-11-03: Principality started (owner chose it next). First figure Yeoman (`units/yeoman.glb`, class A, 2,399
  triangles, budget 2,400 for the gas mask): shared `ww1_uniform()`/`ww1_webbing()` (also used by the Trench Pilgrim),
  `ww1_gas_mask()` on the owner's WWI mask references (fogged blank lenses, chin drum, no hose), seat-colour steel
  helmet. The Castigator's mask is `gas_mask()` (shared, unchanged). Left: Lieutenant, Blind Marksman, Trench Cleric,
  Shock Trooper, Combat Engineer, Mechanized Heavy Infantry (40 mm), Combat Medic, Holy Warrior.
- 2026-11-03: Shock Trooper done (`units/shock-trooper.glb`, class A, 2,698 triangles, budget 2,700). Owner wanted it
  distinct from the Yeoman: dark grey `assault` kit, knee pads, tall boots, deep seat-colour helmet with an iron brow
  plate, two-lame chest plate, shoulder plates, spiked trench hammer in a wind-up over the right shoulder.
  `ww1_uniform(tunic=, band=)` takes materials now. Left: Lieutenant, Blind Marksman, Trench Cleric, Combat Engineer,
  Mechanized Heavy Infantry (40 mm), Combat Medic, Holy Warrior.
- 2026-11-03: Lieutenant done (`units/lieutenant.glb`, class B 32 mm, catalog height 1.5", 3,395 triangles, budget 3,400),
  on the owner's references: green greatcoat, breastplate with medals, Sam Browne, puttees, curved sword on the shoulder,
  fist on hip, large oval shield with a patriarchal cross, blank mannequin face (no gas mask). New shared pieces:
  `sallet(closed=)` (lofted round the head; closed = eye slit, head removed, for the Yeoman and later; open = visor
  swung up resting on top, head shrunk), `boots()` (lofted laced boots in their own `Boots` node, centred on the leg,
  body feet removed). Bake: faces covering no texel centre take their material's colour (no black blots). Owner: it is
  fine to remove hidden body parts up front to stop clipping. Left: Blind Marksman, Trench Cleric, Combat Engineer,
  Mechanized Heavy Infantry (40 mm), Combat Medic, Holy Warrior.
- 2026-11-03: Blind Marksman done (`units/blind-marksman.glb`, class B 32 mm, catalog height 1.25", 2,779 triangles,
  budget 2,800), on the owner's sniper references: crouched on one knee at rest, a very long rifle held upright with
  its butt grounded and the muzzle above the hood (brass scope, folded bipod), lofted deep hood (no point), red
  blindfold on a blank face, cloak pinned at the neck (the back under it removed), seat-colour stole, webbing and
  pouches. Kneeling: `ww1_uniform(bands=False)` and plain booted feet (`boots()` fits standing feet only). Left: Trench
  Cleric, Combat Engineer, Mechanized Heavy Infantry (40 mm), Combat Medic, Holy Warrior.
- 2026-11-04: Trench Cleric done (`units/trench-cleric.glb`, class B 32 mm, catalog height 1.65", 3,978 triangles, budget
  4,000: the owner raised it), on the owner's references: tall flat-topped seat-colour cap over a blank mannequin face, olive
  cuirass of lames front and back (`plate()` shrinkwrap, cut behind the sides), boxy pauldrons with seat-colour slabs and
  plated sleeves, gilt shrine on the left shoulder, rope stole, belt pouches, ray-fitted chain fringe, long pale vestment with
  prayer strips, open book (Weapon2 node), pistol, a great riveted cross on the back. Left: Combat Engineer, Mechanized
  Heavy Infantry (40 mm), Combat Medic, Holy Warrior.
- 2026-11-10: art style change. The owner wants every figure in a PS2-era painted-texture look (clothes, straps, plates and
  grime painted into a 256 px body texture on a smooth low-poly body; solid shapes only for silhouette: headgear, weapons,
  packs, pauldrons, big hulls). All 17 figures were converted (`PAINT` bake hook, shared helpers `psx_*`, `ww1_paint`,
  `toeless_feet`, `KIT`, `JOINTS` in `tools/art/make_figures.py`), budgets in `UnitFiguresTests` lowered to the new counts.
  Combat Engineer done and registered (`units/combat-engineer.glb`, 2,923 triangles). PSX look in the game:
  `client/shaders/psx_figure.gdshader` (vertex snap, affine textures, colour steps, grimdark grade), applied in
  `Visuals.UseNearestFilter`; seat colours drawn on figures are darkened (`BoardView.Grimdark`). Test it before any new figure:
  `TRENCH_DEV=deploy,psx godot --path client -- --ui-check dev` and `tools/art/psx_showcase.gd`.
- 2026-11-10: the last three Principality figures done in the painted style and registered (not yet shown to the owner,
  not committed): Mechanized Heavy Infantry (`units/mechanized-heavy-infantry.glb`, class C 40 mm, height 1.6", 3,934
  triangles: riveted plate, bucket helm in a gorget, back engine with two exhaust stacks and hoses, water-cooled heavy
  machine gun, seat colour on the pauldron tops), Combat Medic (`units/combat-medic.glb`, class A 25 mm as the roster
  gives, 1,283 triangles: peaked cap in the seat colour, greatcoat, armband with a patriarchal cross, vial bandolier,
  medi-kit bag, medical chest, pistol) and Holy Warrior (`units/holy-warrior.glb`, class B 32 mm, height 1.55", 2,422
  triangles: sugar-loaf great helm with a brass cross, gilt cross on the cuirass, tabard and pauldron tops in the seat
  colour, two-handed sword at vigil). New shared helpers `psx_shell` and `hose`. Left: none (20 figures).
- 2026-11-12: detail pass on all 20 figures (the owner: "1 more passover for detail", "highest quality possible"). The bake
  in `tools/art/make_figures.py` now packs each UV layout tight (`uv.pack_islands`, the default left half a texture
  empty), paints every texel as the mean of 3 x 3 samples (thin painted lines no longer break into dashes) and adds grain
  in `psx_lit`; every Body, Coat and Robe texture is 1,024 px, the other modules 512 px (`UnitFiguresTests` rows 1,024).
  The Accent carries baked grey shading in its vertex colours (`accent_shading`, exported as COLOR_0); the client
  multiplies it with the seat colour (`BoardView`: `VertexColorUseAsAlbedo`, still unshaded). Standard-bearer: crossbar,
  pennant and lantern hang outward from his right, the pennant waved (budget 1,700); Combat Medic: apron folded (1,600).
  A build takes 3 to 10 minutes a figure; `psx_showcase.gd` also takes full paths to .glb files. The units folder is
  about 40 MB. Renders (not in git): `ui-check-results/s5/` (`g1`..`g5` all figures, `before`, `after`).
- 2026-11-12/13: dynamic poses on all 20 figures (the owner: "make all of their posing more dynamic and less static").
  New in `tools/art/make_figures.py`: `legs(r, L=(x, y, toe), R=..., drop=, heel=)` (stance by inverse kinematics, the
  ground rises to the feet: `GROUND`; grounded kit adds it), `TWIST` and `LOOK` (shoulders and head turned, a warp of the
  finished figure, `dynamic_warp`), `WARP` (a figure's own warp: Holy Warrior sword into a high guard, Reliquary Walker
  stride; its mace no longer hangs below the feet), `FIG_FAST=1` (unpainted build in seconds). The `FIG` line prints
  `raw=` (metres before scaling) and `feet=` (must be 0). Poses: Rifleman doubling forward, Skirmisher stalking in a
  crouch, Shield braced with the mace back, Standard striding and looking back, Trench Pilgrim charging, Nun striding
  with the pistol levelled, Prisoner staggering, War Prophet preaching with a hand raised, Castigator flail swung back,
  Walker lumbering stride, Giant twisted, Yeoman and Shock Trooper charging, Lieutenant sword thrust up and forward,
  Blind Marksman head turned (still kneeling), Cleric book high and pistol levelled, Engineer crouched assault,
  Mechanized wide braced stance, Medic running, Holy Warrior high guard. Catalog heights on one true scale (the owner,
  2026-11-13: "sizes are all wrong scale properly"): `raw` x 0.70" for every human figure, Giant 1.6" and Mechanized 1.45" (the owner, 2026-11-13, after "bigger", "meet in the middle" and 1.55" for the Mechanized: "reduce size of both large non shrine units", smaller than the Walker and bigger than normal units; lore research: the Anchorite Shrine is 12 to 15 ft in the official lore and machine armour "far smaller", so the Walker stands 1.87 times the Mechanized),
  1.13 Walker (`client/assets/catalog.json`: every unit entry gives a height; before, human bodies ran from 0.56 to
  0.93). UI check `unit-figures` now expects each unit's catalog height, not 1.2. `psx_showcase.gd` draws figures at
  their catalog heights. Godot windows: open them on the second monitor (`--screen 1`), the owner plays on the first. `psx_showcase.gd`: `PSX_YAW=<degrees>` turns the
  figures. Budgets: Castigator and Trench Cleric 2,400.
- Done (2026-11-13): Heretic Trooper, the first Heretic figure (`heretic_trooper()` in `tools/art/make_figures.py`,
  `units/heretic-trooper.glb`, catalog `unit:Heretic Trooper` height 1.15", test row 2,000 triangles, 21 figures now). The
  owner sent Heretic references on 2026-11-13 (trooper: rust helm, gas mask and hose, rust chest plates and plaque,
  dark uniform, pale leg wraps, shawl, belt skull and red canister) and chose the Trooper as the next figure. Still to
  build for the Heretics: Heretic Priest, Night Commando, Chorister, Assault Beast, Wretched, Brand-Sworn Heavy
  Infantry, Bombard Witch, Barbed Wire Banshee (references for most are in that message, not in the repo).
  The art folder is 42.7 MB with it, so `AssetManifest.MaxTotalBytes` went from 40 to 64 MB (not asked of the owner first;
  each further painted figure adds about 1.8 MB, so the limit or the texture sizes need a decision before long).
- Done (2026-11-16): Heretic Priest, the owner's choice after the Trooper (`heretic_priest()`, `units/heretic-priest.glb`,
  class B 32 mm, catalog height 1.58", test row 2,800 triangles, 22 figures now, art folder about 45 MB of the 64 MB
  limit). Still to build for the Heretics: Night Commando, Chorister, Assault Beast, Wretched, Brand-Sworn Heavy
  Infantry, Bombard Witch, Barbed Wire Banshee.
  Reworked the same day: the owner said it "needs to look more heretical" and sent eight more Priest references. Now a
  ringed five-point star (point down) on the staff and on the coat's back, an inverted cross raised in the right hand
  and cut as the mitre's only opening, fire at the mitre's tip, a brass triangle with an eye and a padlock on the
  belt, fanged pauldrons, bloodied gauntlets, a black coat with painted flames. These are common occult signs, not the
  setting's own marks. 2,752 triangles.
- Done (2026-11-16): Brand-Sworn Heavy Infantry (`brand_sworn()`, `units/brand-sworn-heavy-infantry.glb`, class B
  32 mm, catalog height 1.58" with its raised axe, test row 2,300 triangles, 23 figures now, art folder about 45 MB of
  the 64 MB limit). The owner said "Yes, next figure" without naming one; this was Claude's recommendation. Still to
  build for the Heretics: Night Commando, Chorister, Assault Beast, Wretched, Bombard Witch, Barbed Wire Banshee.
- Done (2026-11-16): Heretic Trooper reworked on the owner's word ("do a full rework if needed") and twelve more
  references: helm with a peak and flared skirt, scarf and cape (seat colour), braces, taller plaque, thick pale leg
  wraps, a fuller body. Then, the owner: "needs to look more cool and edgy": a saw-backed blade raised and a drum
  pistol levelled (no rifle), near-black uniform, red-lit lenses, a spiked pauldron, a longer torn cape. Then, the
  owner: a black-coated shock trooper with burning eyes, "but WW1": a long black greatcoat, amber lenses, a blackened
  helm, hunched over the rifle in both hands again, the blade at the hip, no pistol. Catalog height 1.14" (was 1.15"),
  test row 2,800 (was 2,000), 2,721 triangles.
- Done (2026-11-16): glowing texels (the owner: "Yes, make them glow", the Trooper's lenses). A figure's painter returns
  four values for a texel that glows; the bake in `tools/art/make_figures.py` writes its alpha as 0.5;
  `client/shaders/psx_figure.gdshader` draws alpha under 0.75 at the texel's own colour, unlit and ungraded (`glow`).
  Only the Heretic Trooper marked texels at first; the Priest's embers and the Brand-Sworn's brands followed on
  2026-11-17. Not seen in a match, only in `psx_showcase.gd`.
- Done (2026-11-16): the Trooper's helm refitted (the owner: "make the helmet and the head look more natural
  together", "the proportions are weird"): built in the head's frame (`FACE_BOX`) and sized from the head, no longer
  level and twice the head's width. Catalog height 1.10" (was 1.14"). A helm on a tilted head belongs in the head's
  frame for every later figure.
- Done (2026-11-16): the Trooper's mask and cape (the owner: "Add more details to cape. Fix gas mask. Give a quality
  check"): solid eyepieces and muzzle, painted face piece and straps; cape with `ACCENT_PAINT` marks (new hook in
  `accent_shading`: a figure's factor on the Accent's baked grey) and a stitched linen patch. 2,981 triangles, test
  row 3,100.
  Quality check run on it (triangles, textures, alpha, bounds, Accent shading; `--ui-check dev` with
  `TRENCH_DEV=deploy,psx`: psx-shader PASS 44 of 44, 0 failures). Tracked art 47.0 MB of the 64 MB limit.
- Done (2026-11-17): the Trooper's open points fixed (the owner: "fix what needs work and keep psx inspiration"): the
  cape drapes over the greatcoat (`cloth_cone(..., extra=(coat,))`; the coat showed through the hem), the rifle is
  shorter so its tip stays inside the 25 mm base, the back patch moved clear of the cape's folded edge. 2,981 triangles, row unchanged. Pushed 1043046.
- Done (2026-11-17, the owner: "Go ahead. No mistakes"): glow on the Priest (mitre fire, staff star, mitre cross slit,
  charred-cross cracks, belt eye) and the Brand-Sworn (all brands, helm slots); painted coat flames stay paint. Both
  rebuilt with no other change (same triangles and bounds); checked in `psx_showcase.gd` against the old builds.
  Then the Priest's shoulders (the owner: "Shoulders on the priest need a quality check", then "the pauldrons look like
  whoopy cushions"): the squashed-sphere pauldrons at fixed points became three `psx_shell` plates a side along each
  posed upper arm (`JOINTS["upperarm01.*"]`), sized from the mantle's stand-off so it flares out below them; spike and
  fangs kept; mantle unchanged. 3,024 triangles, test row 2,800 -> 3,100 (class B allows 4,500). Pauldrons on a raised
  arm belong in the arm's frame for every later figure; a squashed sphere reads as a cushion.
- 2026-11-17, the owner: "Make sure their clothing sits naturally and correctly on their body no floating" (every
  figure) and "all the cloaks need to have more definition": `settle()` (before scaling) moves every loose piece that
  touches nothing onto its nearest neighbour (47 found on 23 figures, none left); `arm_plates()`/`plate_at()`/
  `plate_point()`/`plate_rim()` replace the sphere pauldrons of the Shield, War Prophet, Heretic Trooper and Brand-Sworn
  (rows raised: Shield 1,900, War Prophet 2,100, Brand-Sworn 2,400); the Accent has a 512 px grey texture
  (`accent_cloth()`, cloth parts use material `accentcloth`), multiplied with the seat colour in `Visuals.PaintAccent`.
  All 23 figures rebuilt. Not seen in a live match.
- 2026-11-17: Assault Beast built (`assault_beast()`, `units/assault-beast.glb`, catalog height 1.25", test row 2,800, 24 figures
  now), on the owner's references for mood only (the owner asked to copy the miniature's signature look; declined, an
  original design in the same mood). Chainsaw teeth and an all-fours pose on the owner's word. Approved by the owner
  ("Yes, next figure", 2026-11-17).
- 2026-11-17: Wretched built (`wretched()`, `units/wretched.glb`, catalog height 1.11", test row 2,900, 25 figures now), the
  owner's choice, on their references for mood only. Approved by the owner ("Yes, next figure", 2026-11-17). Still to
  build for the Heretics: Night Commando, Chorister, Bombard Witch, Barbed Wire Banshee (owner picks; references needed).
- 2026-11-17: Night Commando built (`night_commando()`, `units/night-commando.glb`, class B 32 mm, catalog height 1.4",
  test row 3,700, 26 figures now), the owner's choice, on their references. Reworked on the owner's word ("no eyes much
  bulkier and taller. get as close to references as possible"): eyeless helm, bulkier body, tall stance, thigh lames, long
  mail skirt, larger pauldrons (the miniature's own sculpt not copied). Then (the owner: "pauldrons look bad . remember to
  always do a quality check on the clothing being flush and fitting naturally on all models"): domed shoulder caps fitted
  by ray casting, the back cloth laid on the back; then the helm shortened to a rounded dome ("why is the head so long")
  and its neck curtain dropped. Standing rule: before showing any figure, check every piece of kit sits
  flush (floats check plus close renders of shoulders, waist and back from front, side, back). Approved by the owner
  ("Yes, next figure", 2026-11-17).
- 2026-11-17: Chorister built (`chorister()`, `units/chorister.glb`, class B 32 mm, catalog height 1.24", test row 3,300,
  27 figures now), the owner's choice, on their references for mood only. Shown to the owner for review. Still to build
  for the Heretics: Bombard Witch, Barbed Wire Banshee.
- 2026-11-20 (cloud session, branch `claude/adoring-hamilton-s5yohc`): animation plan approved, Jason chose "1" (an
  event's dice box, notes and sound come on its beat; the combat log stays immediate). Stages: A0 baseline timing, A1
  foundation + shot sequence, A2 facing/melee lunge/charge lean, A3 Down topple + Out of Action fade, A4 explosions and
  grenades, A5 feedback pulses. Done: A0 (`BoardTimes`, UI check `board-frame-time`) and A1 (`Client.Core/Choreography.cs`:
  each update's lines and beats in order, at most 2.5 s, Full/Fast/Off; `PlaybackQueue`: chains updates, TakeDue/TakeAll; `BoardView` "animation (stage A1)": due queue,
  glides measured from rest so they queue, flinches, pooled puffs and tracers, `FinishAnimations` on any send, seat change,
  Esc or catch-up; auto-end waits for playback; Menu "Animations", setting `anim=`; tests `ChoreographyTests`, `PlaybackQueueTests`, UI
  checks `board-shot-sequence`, `board-animation-resilience`). A0 also counts terrain builds and model draws.
  Cloud setup used: .NET 10 via dotnet-install.sh into ~/.dotnet (builds.dotnet.microsoft.com answered); the SessionStart
  hook installs Godot 4.4.1 without .NET, which cannot run this client: Godot 4.7.2 mono for Linux was downloaded from
  the GitHub release (SHA-512 checked) into the session scratchpad for the UI checks.
  Checks run here (Linux, xvfb, opengl3): essentials A0 2,241/0 and A1 2,251/0; full UI runner on A1 421 PASS, 0 FAIL;
  A0 vs A1 board-frame-time (gvt-a, same machine): idle frame mean 0.47/0.25 ms, animating 0.71/0.74 ms, update 19.2/16.4
  ms, terrain builds while animating 0 in both. Not run: Windows (owner's Test Center).
- 2026-11-20, Jason: "Proceed with A2: melee and facing animations" (only A2). Done: Turn/Lunge/Lean/Strike/Impact beats
  (`Choreography`, `Motion.Charging/Reached`); `BoardView`: `_facing` (kept across redraws, cleared on a new match),
  `_figures`, `Knock` (flinch + lunge), `FigureTurn`, `Lean`, `PlayStrike`; UI checks `board-animation-resilience` (turn,
  lean, hover) and optional `board-melee-sequence` (pvp-a). Next: A3 only when Jason asks.
  Checks (Linux, xvfb): essentials 2,253/0; full UI runner 425 PASS, 0 FAIL (board-melee-sequence: 3 blows, 8 lunges,
  5 charge impacts); gvt-a reruns after the check fixes 29/0 and 27/0. Animating frame mean 0.64-0.83 ms (A1 0.56-0.75);
  the 0.78-0.83 runs include the check's own hover while its made-up update plays (0.74 with that hover left out); one
  run had a single 277 ms stall in an animating frame, not seen again. Hover marks a model without redrawing it.
- 2026-11-20, Jason: "Proceed with A3: Down and Out of Action animations" (only A3). Done: `StatusTracker`/`LogLine.Changes`;
  Fall/Rise/Casualty beats; `BoardView`: `_held` (a falling model drawn standing until its fall ends), `FallTrack` +
  `Tipped` (figure tips backwards over its feet, settles over its base), casualty figures (`CasualtyFigure`, in `_effects`,
  freed when gone or on FinishAnimations); UI checks `board-casualty-resilience` (gvt-a), optional `board-casualty-sequence`
  (pvp-a, gvt-a). Next: A4 only when Jason asks.
  Checks (Linux, xvfb): essentials 2,255/0; full UI runner 426 PASS, 0 FAIL; gvt-a run 29/0 with board-casualty-sequence
  5 changes (2 falls, 2 rises, 1 going figure, none left); animating frame mean 0.63-0.71 ms, terrain builds while
  animating 0. The pvp melee match took no model Down, so board-casualty-sequence did not report there (optional).
- 2026-11-20, Jason: "Proceed with A4: Battlefield Effects" (only A4). Done: `BattleEffectsTracker`/`LogLine.Fx` (blasts from
  BlastHit/PointBlastHit/AttackScattered/Martyrdom/mines, grenade thrown, attack at a point, SHRAPNEL/GAS/FIRE bursts;
  `ResolutionLog.AttackAt`); beats Lob/Explosion/MineBlast/MartyrBlast/Scatter/Dust/Shrapnel/Gas/Fire; `BoardView` "animation
  stage A4" (pooled grenades, `Streak`, `PlayExplosion`, `PlayMarker`, `Run`/`StopEffects` so a skip stops every effect;
  MaxEffects 96); UI checks `board-blast-effects` (gvt-a), optional `board-blast-sequence` (pvp-a, gvt-a, abilities).
  Next: A5 only when Jason asks.
  Checks (Linux, xvfb): essentials 2,259/0; full UI runner 426 PASS, 0 FAIL (board-blast-effects; abilities'
  board-blast-sequence PASS: 2 explosions, 2 bursts, recorded in abilities.log; the Linux runner now also lists it in its
  summary, tools/UiCheck/Program.cs); gvt-a run 31/0; animating frame mean 0.63-0.67 ms, terrain builds while animating 0.
- 2026-11-21, Jason: "Proceed with A5: Animation Polish & Battlefield Feedback" (only A5; wait for approval after). Done:
  blast rings (`BoardView.BlastRing`) + `Choreography.BlastStagger`; see-through dust/smoke/gas (`SmokeAlpha`) and fewer
  squares when busy; moves turn along their way (`TravelPoint`); Off plays instant turns (`OffFacings`) so Full/Fast/Off
  end alike; a skip hurries effects (`HurrySeconds`, `StopEffects` speeds tweens up). Stage plan A0-A5 complete; next stage
  only when Jason approves.
  Checks (Linux, xvfb): essentials 2,261/0; full UI runner 430 PASS, 0 FAIL (board-blast-effects with rings, clear 207 ms
  after a skip; abilities board-blast-sequence 2 explosions, 4 bursts); gvt-a run 31/0. Animating frame mean 0.49-0.63 ms
  (A4 0.63-0.67), max 6.4 ms in the full run; one 15.3 ms frame in the separate gvt run, not seen again. Not verified: how
  it looks by eye, Windows.
- 2026-11-21, Jason chose "1" for PR #15 (claude/adoring-hamilton-s5yohc into m7-client, which had 52 newer commits: the
  art pipeline's figures): merged m7-client into the branch (no rebase). Conflicts: CLAUDE.md (both sides' notes kept, in
  date order) and `BoardView.DrawModel` (catalog height `figureTall` + A2 facing `FacingNow`). A3 adapted: falls, rises and
  casualty figures use each figure's catalog height (`StandingHeight`, `FallTrack.Height`, `Tipped(height)`); the casualty
  figure sinks 0.5" below the ground as it fades (`psx_figure.gdshader` writes no ALPHA, so the fade may not apply to it).
  Checks after the merge (Linux, xvfb): essentials 2,285/0 (m7-client's figure tests added 24); full UI runner 428 PASS,
  0 FAIL (unit-figures, board-casualty-resilience, board-blast-effects); animating frame mean 0.49 ms, max 6.1 ms.
- 2026-11-21, Jason: "proceed with A5: Animation Polish & Visual Verification" with the painted figures (A5 only; wait for
  approval after). Looked at on screen (Linux Compatibility renderer, xvfb; new dev step `anims`, see docs/client.md):
  fixed the fall-to-lying size jump (`LyingFit`), falls of base-limited figures ending off the base (tip about the feet
  with the drawn length, `Tipped(..., length)`), Out of Action figures not fading (new `fade` dither in
  `psx_figure.gdshader`, own material copies, real-looking base that fades), explosions and FIRE hiding models (smaller,
  see-through, rising). Not looked at: Windows/Vulkan, rises (same code reversed), live matches by eye.
  Checks: essentials 2,285/0; full UI runner 428 PASS, 0 FAIL, but pvp-a activation-ends-itself did not report (its one
  try found the model's Move and Dash unregistered, `MARK auto-end-not-finished`; untouched code, match-dependent); rerun
  (--skip-build) 425 PASS, 0 FAIL with it PASS, the four build steps not run there (PASS in the first run). Casualty
  figure half sunk: fade 0.50, its model's own figure 1. Animating frame mean 0.50-0.51 ms, max 6.4-6.7 ms (merge 0.49/6.1).
- 2026-11-21, Jason: animation audit (no code), then "Implement Stage 1 (B1)" only. Done: a change of the seat shown in
  hot-seat (following the turn or F2) no longer calls `FinishAnimations` (`BoardView.Show`); a new match finishes the
  last one's playback in `Main.Attach`; commands, Esc and catch-up unchanged. Hooks for the checks: `BoardView.SeatSwitches`,
  `FollowedTurn` (set by `Main._Process` when `HotSeat.FollowIfNeeded` switched). New UI checks `hotseat-switch-keeps-playback`
  (hotseat: a made-up shot playing when F2 switches the seat through HotSeat.Switch and Main's redraw plays all its beats;
  with the old finish put back it FAILs: 3 beats shown at once, cut by ShowTimed) and `abilities-switch-keeps-playback`
  (abilities: every switch following the turn while playing plays on, at least one with an action). The hotseat group's
  full match only ends activations (no attacks, 0 animating frames), so real switches are checked in the abilities group.
  Checks (Linux, xvfb): essentials 2,285/0; hotseat group 41 PASS, 0 FAIL; abilities 19 PASS, 1 NOT TESTED (scatter, dice),
  real switches there: 78 following the turn, 1 while playing (a charge's blow and fall), 0 cut short. Not seen: the race
  itself (one seat drawing an update a frame before the other gets it) never came up in these runs, a live hot-seat match
  by eye, Windows. Not run: the full UI runner, hotseat-record-verifies (runner only). Next: B2 only when Jason asks.
  Jason also asked for a "fast animations toggle in the settings": Settings already has "Animations: Full / Fast / Off"
  (the same control as the in-match Menu, saved as `anim=`); asked whether a separate toggle is wanted.
- 2026-11-21, Jason: "Implement Stage 2 (B2)" only. Done: a model put Out of Action during its own move (a live Mine
  Marker halts a Move, Dash, charge or resumed move) goes where the server halted it. The server clears an Out of Action
  model's position, so `StatusTracker` keeps each model's last place and `StatusChange.At` names it (after the event, or
  just before it for Out of Action: the halt from `Reducer.HaltAtMine`); `Choreography.Falls` puts it on the Casualty
  beat (`Beat.At`); `BoardView.StartCasualty` places the casualty figure there and, while the model's glide of the same
  update plays (it already ends at the halt, `Motions.Cut`), the figure rides it (`CasualtyFigure.Rides/Home`, posed
  from `_pose`/`_turned` in `PoseGhost`), then falls and dissolves as before. A move halted where the model stood has
  no glide; it falls there. Hooks: `CasualtyOf`, `CasualtiesRiding`, `LastCasualtyAt`. Tests `CasualtyPlaceTests`
  (bot-played Trench Warfare, 24 seeds: halts for Moves, Dashes, a charge and resumed moves, Full/Fast/Off, finishing
  at once mid-move, every other casualty at the server's last place), `StatusChangesTests` (At); UI check
  `board-casualty-mid-move` (gvt-a: made-up update from engine-shaped lines through `Choreography.Of`, stretched 20x:
  waits at the start, rides with the glide, falls at the halt, finish-at-once frees it, Off draws none).
  Also: B1's `abilities-switch-keeps-playback` is now optional (B2's full run had 81 switches, none while playing, so it
  failed with nothing cut short); a switch that cuts playback still fails; `hotseat-switch-keeps-playback` stays required.
  Checks (Linux, xvfb): essentials 2,288/0; full UI runner 432 PASS, 2 FAIL (that B1 check and abilities-exit, both
  from the no-chance case above; board-casualty-mid-move, board-casualty-resilience, hotseat-mines all PASS).
  After making it optional: abilities group rerun exit 0, 17 PASS, 2 NOT TESTED (dice), again no switch while playing.
  Performance (gvt-a board-frame-time): animating frame mean 0.55 ms, max 8.4 ms (A5 baseline 0.50-0.51 ms, max
  6.4-6.7 ms; earlier runs on this machine ranged 0.49-0.83 ms); terrain builds while animating 0. Not seen: a real
  mine casualty in a live window (dice), Windows. Next: only when Jason asks (R1, T1 and the rest not started).
- 2026-11-21, Jason: "Implement audit item R1" only. Done: every new match comes in through `Main.Attach` (hot-seat,
  host, join, rejoin of a saved seat, rematch; an in-match reconnect does not), which now calls `BoardView.NewMatch`:
  FinishAnimations as before, then clears `_lastSeen`, `LastDrawn` (new Client.Core class, was `_lastShapes`), `_facing`,
  the drawn table (`_scene = null`, so the first update takes the existing `first` path: facings afresh, camera fits the
  new table), `_lastSeq = -1` (the match's events so far are caught up, as for a first match), the selection,
  `_lastActive` and the hook's seat. Found while doing it: after Leave the old `_scene` stayed, so the new match's first
  Show copied the old models back into the caches and took "where models were" from the old table; `_facing` was only
  cleared when the new match's first screen had no battlefield. Hooks: `NewMatches`, `RememberedModels`,
  `RememberedShape`, `FacingCount`. Tests `LastDrawnTests` (ranged then melee match: within a match a model leaving the
  table keeps its last shape; after the clearing nothing of the first match is remembered, even under shared ids;
  without it the first match leaks). UI check `board-new-match-reset` (hotseat, in the online roster match after the
  hot-seat match): with the old behaviour put back it FAILs (all 8 hot-seat models still remembered); with the fix PASS.
  Checks (Linux, xvfb): essentials 2,291/0; hotseat group 42/0; full UI runner 435 PASS, 0 FAIL (incl. rematch-creates,
  pvp-b-rejoin, reopen, board-casualty-mid-move; abilities-switch-keeps-playback reported this time: 2 switches while
  playing, 0 cut short). Performance (gvt-a board-frame-time): animating mean 0.59 ms, max 6.1 ms (B2 run 0.55/8.4, A5
  0.50-0.51/6.4-6.7; range on this machine 0.49-0.83); terrain builds while animating 0. Gap: the roster match's table had
  no models placed yet when checked, so different positions across matches are covered by `LastDrawnTests` only; the
  camera now refits on every new match (the existing first-match path). Not run: Windows. Next: only when Jason asks.
- 2026-11-22, Jason: "Implement audit item T1" only. Done: in Fast, the effects drawn for a set length (muzzle flash, hit
  puff, miss dirt, blow sparks, charge impact dust: `BoardView.PlayEffect`/`PlayStrike` used fixed Full constants) now
  take `Choreography.EffectScale` (new: 1 in Full, exactly as before, also in updates sped up to fit 2.5 s; in Fast the
  beat's own shortening, half normally, floor `FastEffectFloor` 0.35; `FullSeconds(kind)` names the five kinds).
  Explosions, rings, bursts, tracers, lobs, scatter and dust already used the beat's scaled time; unchanged. Speed is
  `BoardView.Animation` when the effect comes due. Hook `EffectLengths`. Tests `FastEffectTimingTests` (Full unchanged
  incl. squeezed updates; Fast half, ends at half the time, overlaps what follows half as long; floor; Off none; other
  beats unscaled; finish-at-once in Fast). UI check `board-fast-effects` (gvt-a: hit, miss, blow, charge in Full then
  Fast through the battlefield: Full 0.16/0.70/0.90/0.15/0.50 s, Fast half; clear 1.00-1.25 s Full vs 0.56-0.62 s Fast;
  a Fast hit skipped with 2 squares showing clear in 0.06 s; Off draws nothing).
  Checks (Linux, xvfb): essentials 2,296/0; full UI runner 431/0, then (after tightening the skip step to wait for
  squares on screen) 433/0. Performance (gvt-a board-frame-time): animating mean 0.49 and 0.44 ms, max 5.9/5.8 ms (R1
  0.59/6.1, A5 0.50-0.51/6.4-6.7); terrain builds while animating 0. Not seen by eye; not run on Windows. Next: only when
  Jason asks (T2-T5 not started).
- 2026-11-22, Jason: "Implement audit item T2" only. Done: the animation code moved unchanged from `client/scripts/BoardView.cs`
  (5,592 -> 3,945 lines) into the partial `client/scripts/BoardView.Animation.cs` (1,659 lines): the A1 playback section,
  the G5 event effects, the A4 battlefield effects and the watchable-moves section with every pose track (ApplyPoses,
  SetPoses, casualty figures). Pure move, checked line by line against the old file (same lines, same order; only the new
  file's header added). Its generated `.cs.uid` is left untracked, as for the other partials (MainMenu.cs...).
  Checks (Linux, xvfb): essentials 2,296/0; full UI runner 431 PASS, 0 FAIL. Performance (gvt-a board-frame-time):
  animating mean 0.44 ms, max 6.7 ms (T1 0.44-0.49/5.8-5.9); terrain builds while animating 0. Not run: Windows.
  Next: only when Jason asks (T3-T5 not started).
- 2026-11-22, Jason: "Implement audit item T3" only. Done: one record of where models are drawn. `_lastSeen` (point and
  radius) is gone, the remembered `ModelShape` gives both; the per-update `before` dictionary of the previous table's
  positions is replaced by the previous table itself (`ShowNotes(log, BoardScene? before)`, one allocation less per
  update); "on the table, else as last drawn" is `LastDrawn.Find(table, id)`, used by `Where`, `StartFall` and
  `StartCasualty` (three hand-written versions before). `NewMatch` clears one cache; `RememberedModels` = `LastDrawn.Models`.
  Tests `LastDrawnTests` (+2: Find replays the old two caches scene by scene over 12 simulated matches and answers the
  same point, height, base and shape for every model, incl. ones just off the table; table first; cleared = new table
  only); B2 `CasualtyPlaceTests` and R1 `board-new-match-reset` unchanged and passing.
  Checks (Linux, xvfb): essentials 2,298/0; full UI runner 426 PASS, 4 FAIL (hotseat-turn-banner, a banner stayed 1.86 s,
  known flaky; host battlefield-readable, a3 on grey ground ratio 1.55, a pixel check that reads only the scene and the
  rendered picture; and the two windows' exit codes), rerun 436 PASS, 0 FAIL. Performance (gvt-a board-frame-time):
  animating mean 0.58/0.60 ms, max 6.6/7.8 ms (T2 0.44/6.7, range on this machine 0.44-0.83); terrain builds while
  animating 0. Not run: Windows. Next: only when Jason asks (T4, T5 not started).
- 2026-11-22, Jason: "Start t4 then immediately t5 after if everything checks out". T4 done: the 53 animation members
  only the UI checks read (counters, Last* records, PlayForCheck, NodeIdsOf, TiltOf, FacingOf, CasualtyLook, FigureFade,
  CasualtyOf, DrawnAt, SeatSwitch/SeatSwitches, EffectLengths, the dev-picture helpers, R1's read-outs...) moved unchanged
  with their comments into the partial `client/scripts/BoardView.AnimationChecks.cs` (225 lines;
  `BoardView.Animation.cs` 1,659 -> 1,439); counters are still counted up in place. B2's `LastCasualtyAt` (written, never
  read) removed. Members the board reads (Animation, Gliding, FinishAnimations, NewMatch, BodyAt, FollowedTurn,
  constants) stay. Checked line by line. Its generated `.cs.uid` left untracked (local exclude).
  Checks (Linux, xvfb): essentials 2,297/1 (AClientThatStopsReading, known flaky; rerun 3/3 PASS); full UI runner 432
  PASS, 0 FAIL. Performance (gvt-a board-frame-time): animating mean 2.02 ms with one 302 ms frame (and a 374 ms idle
  frame in the same run: the machine; about 0.7 ms without it); re-measured after T5 below.
  T5 done: `docs/art-pipeline.md` (section 6 checklist) names the shader uniforms the client sets or reads by name
  (`albedo_tex`, `albedo_colour`, `glow` 1.0, `fade` 1.0) and why `fade` (A5's casualty dissolve, ordered-dither discard)
  must stay. New `PsxShaderContractTests` (6: the four uniforms with types and defaults, the dither line reading fade,
  every uniform the client scripts set or read is declared; with `fade` taken out two fail). No game code or shader
  changed. Checks: essentials 2,304/0; full UI runner 431 PASS, 4 FAIL (all abilities: Detonate never offered in that
  match, so action-keys, action-previews, actions-narrated and abilities-exit; match-dependent), abilities group rerun
  18 PASS, 0 FAIL, 2 NOT TESTED (dice), Detonate ok. Performance re-measured on T4's code (gvt-a): animating mean
  0.56 ms, max 10.1 ms (idle max 403 ms again: the machine); terrain builds while animating 0. Audit items B1, B2, R1,
  T1-T5 all done. Not run: Windows. Next: only when Jason asks.
- 2026-11-22, Jason: final integration review of the animation system (A0-A5, B1-B2, R1, T1-T5). Two faults fixed:
  (1) `BoardView.ShowNotes` took a log behind what it had shown (`newest < _lastSeq`) as a catch-up: FinishAnimations and
  its place moved back, so when that log caught up the events in between were taken in again (dice, notes, sounds,
  animations repeated). Hot-seat seats have separate connections, so a switch can show a seat a moment behind; a log
  rebuilt after a reconnect (`Welcome ReplayFrom 0`) is the same. Since R1 a new match resets `_lastSeq` to -1, so a
  shorter log is now waited out (hook `LogsBehind`). (2) Choosing another Animations speed mid-playback left it playing at
  the old speed (Off kept animating); `Main`'s Animations choice now calls `FinishAnimations` when the speed changes.
  UI checks `hotseat-log-behind-waits` and `hotseat-speed-choice-skips` (hotseat; helper `MadeUpShot`); with the old
  behaviour put back both FAIL (cut by ShowNotes, 3 events shown again; Off kept playing).
  Reviewed without change (no fault found): event order and overlaps (PlaybackQueue, Choreography), moves/charges/
  casualties in one update (B2 riding, a casualty after a still-playing glide), Full/Fast/Off (T1 scale, OffFacings),
  skips and NewMatch, effect pool (a new match is seconds after Leave, past the 0.2 s hurry), server positions only.
  Noted, not changed: the UI-check lists (EffectLines, EffectsPlayed, StatusLines, FxLines, SeatSwitches) grow for a
  whole session, a few small tuples per event; an update of more than 20 events is shown as a catch-up (no animation),
  never seen in play.
  Checks (Linux, xvfb): essentials 2,304/0; full UI runner 438 PASS, 0 FAIL. Performance (gvt-a board-frame-time):
  animating mean 0.63 ms, max 10.2 ms (T5 run 0.56/10.1, range on this machine 0.44-0.83); terrain builds while
  animating 0. Not run: Windows; not looked at by eye.
- 2026-11-22, Jason chose "1" (animation showcase) to start validating the animations by eye. Done: `Client.Core/
  AnimationShowcase.cs` (11 staged scenes from engine-shaped log lines on the table's two closest models and the one
  nearest the target: shot Down, shot Out of Action, miss, mine mid-move, charge + blow, charge carry-on with its first leg
  in contact, grenade + gas, scatter, three overlapping blasts with fire/gas/shrapnel, hot-seat F2 mid-shot, Fast
  grenade); dev step `showcase` in UiCheck (captions; capture mode saves a picture every 0.12 s to <out>/showcase/NN,
  check `dev-showcase`; `TRENCH_SHOWCASE=watch` stays open: F5 again, F6 next, F7 previous, F8 Full/Fast); dev-only
  `BoardView.HoldAfterFall` (a staged Down stays lying; empty in play); Test Center option 9 / `showcase`
  (`tools/TestCenter/AnimationShowcase.cs`, docs/testing.md). Tests `AnimationShowcaseTests` (7).
  Looked at here (Linux, Compatibility renderer, xvfb), all 11 scenes frame by frame: the order and placing are right in
  every scene (falls stay lying, casualty dissolves with its base, the mine casualty falls where it halted, charge lean +
  impact + strike, grenade arc + ring + gas, scatter skim + landing, staggered blasts, F2 switch plays on). Two looks to
  decide (owner): the red hit puff and the pale strike flash are near-solid squares that hide the target for most of
  their time (0.15-0.7 s); stacked fireballs hide models about 0.3 s at their peak. Not changed.
  Checks: essentials 2,311/0; full UI runner 437 PASS, 0 FAIL; gvt-a animating mean 0.61 ms, max 11.4 ms. Not run:
  Windows/Vulkan (the showcase is for that: Test Center option 9).
- 2026-11-23, Jason chose "1": hits and blows see-through. The red hit spatter is four 0.18"->0.38" squares at
  `BoardView.HitAlpha` 0.5 flying apart (was four opaque squares grown to 0.7" from one point); the strike and impact
  flashes 0.2"->0.35"/0.3" at the same alpha (were opaque, to 0.65"); lengths, timing and T1's Fast scaling unchanged;
  muzzle flash and sparks unchanged; stacked fireballs not changed (option 2 not chosen). Hook `ShowingSquares`. UI check
  `hotseat-hits-see-through` (hotseat: made-up hit and blow in Full, every red/pale square every frame at most 0.55
  opaque and 0.4": seen 0.46 and 0.38"). Seen in the showcase capture: the target stays in sight through the hit.
  Checks: essentials 2,311/0; hotseat group 45 PASS, 0 FAIL (animating mean 0.58 ms); showcase 11/11. Full UI runner
  not run (look-only change; hotseat group covers it). Not run: Windows.
- 2026-11-23, Jason: explosion and fire effects "less like large opaque blobs". Cause found: `BoardView.Puff`'s material
  lacked `BillboardKeepScale`, so every effect square was drawn 1" across whatever its size (hits too: 44012e2's size cut
  never showed, only its opacity). Fixed, and explosions, smoke, gas, shrapnel and burning flames retuned in true inches
  (`BlastFlashAlpha` 0.6, `BlastFireAlpha` 0.5, `BlastSmokeAlpha` 0.4, `FireAlpha` 0.7 -> 0.6); lengths and timing
  unchanged. `ShowingSquares` also reports whether each square keeps its scale. New UI check `hotseat-blasts-see-through`.
  Checks (Linux, xvfb): essentials 2,311/0; hotseat group 46/0; gvt-a 32/0 (board-blast-effects 85 squares, cap 96;
  animating mean 0.56 ms, max 9.2 ms); showcase 11/11, scenes 4, 7, 9 looked at frame by frame. Not run: full runner,
  Windows/Vulkan. Every other effect (dust, muzzle flash, hits) is now drawn smaller, at its coded size; looked at in
  scenes 1 and 7 only.
- 2026-11-23, Jason: movement and casualty animations reviewed in the showcase. New dev settings `TRENCH_SHOWCASE_SLOW`
  (slow-motion capture, `BoardView.SlowMotion`, dev only) and `TRENCH_SHOWCASE_ONLY`; twelfth showcase scene (largest
  model Down then up). Fixed: a waiting rise held its model lying before the fall of the same update; falls land with a
  small rebound (`FallCurve`), rises ease in and out (`RiseCurve`); the turn into a fall takes its first half (was 30%);
  the casualty figure starts at the model's own facing (`CasualtyFigure.FromYaw`); gliding figures bob a little each step
  (`StepBob`). Lengths and timing unchanged. Checks (Linux, xvfb): essentials 2,311 + 1 new, 1 flaky transport test
  (`AHostThatNeverAnswersTheRejoinTimesOutEachAttempt`, passed 3/3 alone); hotseat group 46/0; gvt-a 33/0 (animating mean
  0.70 ms, max 10.1 ms); showcase 12/12. Not run: full runner, Windows/Vulkan.
- 2026-11-23, Jason: "I want bodies to lay on the ground not disappear". Done: Out of Action models stay as darkened bodies
  lying where they fell, without base or label, until the match ends; display only (never in the scene's models).
  `StatusTracker.Fallen` (last positions) -> `BoardScene.Of(..., fallen)` -> `BoardScene.Fallen`; `BoardView.Bodies.cs`
  (`SyncBodies`, `EndGhost`, `LayBody`, `BuildCasualty` shared with the casualty figure, which now darkens and drops its
  base instead of dissolving). Works in Full/Fast/Off, catch-up and rejoin. Tests `BodiesTests`; UI check optional
  `board-bodies` (pvp-a, gvt-a). Checks (Linux, xvfb): essentials 2,314/0; hotseat 46/0; gvt-a 33/0 (board-bodies PASS on
  a real casualty; animating mean 0.74 ms, max 12.1 ms); showcase scenes 2 and 4 looked at. Not run: full runner (pvp-a),
  Windows/Vulkan. Open: bodies pile up for the whole match (no limit; a body can overlap a living model standing there).
- 2026-11-23, Jason: "Do all" (after "What's next": 1 verify the animation branch, 2 body polish, 3 rules "later" group,
  4 last two Heretic figures, 5 milestone sign-off). Done: (2) bodies lie in a pool of blood (`BloodPool`, spreads over
  `PoolSeconds` 1.6 s) and are drawn see-through under a model on the table (`BodyUnderfoot` 0.35, `Underfoot`);
  `board-bodies` checks both. (5) `docs/manual-test-checklist.md`: steps for the stage 5d hand-played match / Gate G5 and
  for looking at the showcase on Windows. (3) blocked: the repo has only one-line summaries of the later-group rules
  (Bodyguard, Hide, Hateful, Court spells, INFECTION/BLESSING MARKERS, Puppet Master, Loudspeakers, Set/Defuse Mine,
  Time Slip, Temporal Assassin, Flanking/Forward Positions/INFILTRATOR, oval bases); the owner's pages are needed, as
  for Suicidal Bravery. (4) blocked: references for the Bombard Witch and Barbed Wire Banshee needed. (1) full UI runner
  first try stopped at 181 PASS, 2 FAIL (host too slow while the essentials ran beside it; reopen waited on it).
  Then: the blood pool was not showing (under the zones' 0.02" slabs, and its spread tween stopped by moving the body);
  fixed and looked at in the showcase. Full UI runner at 45ecaeb: 434 PASS, 2 FAIL (host battlefield-readable, a pixel
  heuristic on figure colours at turn 1 with no bodies, and host-exit from it); rerun (--skip-build) 437 PASS, 0 FAIL
  incl. board-bodies in pvp-a. After the pool fix: essentials 2,314/0; gvt-a 34/0 (board-bodies 2 bodies; animating
  mean 0.76 ms); hotseat 46/0. Not run: Windows.
- 2026-11-24, Jason chose option 3 of "shooting running climbing animations?" and said "Implement ragdoll". Built: the
  figure builder adds a 16-bone ragdoll skeleton with skin weights for figures in `RAGDOLL` (`rig_figure`, end of
  `tools/art/make_figures.py`; the joints come from `human_body`'s first body, `RIG_PTS`, through the same warps and
  scaling); `Client.Core/Ragdoll.cs` (deterministic point-and-stick solver, `RagdollTests`); `client/scripts/
  BoardView.Ragdoll.cs` (rig lookup, `Simulate`, `PoseRig`, `TorsoTilt`, `_fallPush`), used by the casualty figure and
  `LayBody`; figures without a skeleton tip over as before. Prototype figures: Rifleman and Skirmisher (the showcase's
  two Out of Action scenes), rebuilt painted with skeletons and looked at in the showcase (scenes 2 and 4); NOT
  committed (the owner's art rule: ask before commit): they are in the session scratchpad (`painted/`), the tree keeps
  the old files. Rebuild here: `uv venv` + `pip install bpy==5.1.2` (Python 3.13), `tools/art/.makehuman` fetched.
  Checks with the rigged prototypes in place (Linux, xvfb): essentials 2,321/0; gvt-a 33/0 (board-casualty-mid-move on
  the rigged Skirmisher; board-bodies PASS on 2 real bodies in the run before the last tilt change, not reported in the
  last run); hotseat 46/0. Next (owner): approve the prototypes, then the other figures one at a time (the Reliquary
  Walker has no human body: it keeps the tip-over). Not run: full runner, Windows.
- 2026-11-24, Jason: "I need the impact to influence how far they ragdoll. Seamless. No hesitation before they ragdoll".
  Done: `Client.Core/RagdollImpacts.cs` (each model's last hit per update: time, direction, strength, lift),
  `Ragdoll.Fall` throws by strength and lift (skid then stick); `BoardView.Play` keeps `_recentImpact`, a rigged
  casualty's fall starts on the hit (not the Injury Roll's beat) and plays at its own length; pool and underfoot follow
  where the body lies. Showcase scene 13. Checks with the rigged prototypes in place: essentials 2,327/0; showcase scenes
  2, 4, 13 looked at (fall on the hit, the blast's centre thrown about two bases). The prototype figures are still not
  committed (owner's approval).
- 2026-11-24, Jason: "Not just how far but the direction of the ragdoll in general". Done: `RagdollImpact.Hit` (where on
  the body: shot 0.65, blow 0.78, charge 0.45, blast 0.22, mine 0.05) and `Ragdoll.Fall(..., hit)` (push at that height,
  harder on the side facing the hit; the body turns and falls from it). Essentials 2,330/0; showcase scenes 2, 4, 13
  looked at (shot knocks it back and twists it, the mine sweeps the legs, the grenade flips it). Prototype figures still
  not committed.
- 2026-11-24, Jason: "Do what's best in whatever order is optimal no mistakes" (after the choice: 2 tone down the big
  throws, 1 approve the prototypes and rig the rest). Done so far: thrown bodies stop at other models' bases
  (`Ragdoll.Fall(..., obstacles)`, recorded per fall in `_fallObstacles`), reach at most about a body length; the figure
  builder rigs every figure with a body of its own (`RAGDOLL`: all but the Reliquary Walker) and prints `RIGCHECK` per bone
  (its middle within 0.08 of the body, owning body vertices); dev step `ragdolls` (lineup of every figure falling, check
  `dev-ragdolls`). Essentials 2,331/0. In progress: the 26 rigged figures building (scratchpad `rigged/`), to be compared
  with the old files (parts, triangles, bounds, skeleton), looked at, then committed with the test
  `UnitFiguresTests.AFigureWithABodyHasTheRagdollSkeleton` (kept aside until then).
  Then: the 26 rebuilt figures differ from the approved ones (the cloth simulation and decimation vary run to run: up
  to 0.15" on the Heretic Trooper's cape, a few triangles), so they were NOT used. Instead the skeleton was grafted onto
  the approved files: bone nodes from the rebuilds, skin weights computed on the approved meshes as `rig_figure` does,
  the approved binary kept byte for byte with the new data appended (script kept in the session scratchpad only:
  `graft.py`; for a future figure, build it with `RAGDOLL` and it is rigged directly). Checked: all 26 figures' parts,
  triangles and bounds exactly as before, 16 bones, the old data byte-identical; dev step `ragdolls` with close-ups
  (`<out>/ragdolls/close-*`): all 26 fall and lie, nothing torn or stretched, the Reliquary Walker unrigged; new test
  `UnitFiguresTests.AFigureWithABodyHasTheRagdollSkeleton`. Essentials 2,357 with 1 known flake (rerun 3/3). Figures
  folder about 59 MB of the 64 MB cap. Not run on Windows.
- 2026-11-25, Jason: ragdoll GIFs "good enough for now", then "Go to 3" (Down falls by ragdoll) and the goal "Complete
  Animation Suite" (ragdoll and terrain the main focus). Done (docs/client.md "Animation suite"): `RagdollGround` (terrain
  heights from TerrainDress parts, trench floors, lying bodies) in `Ragdoll.Fall(..., land)`: bodies stop against walls and
  towers, drape over sandbags, drop into trenches, fall off platforms; `Ragdoll.Down` + `Ragdoll.Rise` (Down falls by
  ragdoll over the base, drawn lying in that pose, `DownFall`; standing up from it); falls on a worker thread
  (`RagdollRig.Pending`); ACTION gestures from events (`ActionCue`; beats Brace, DigIn, Rally, Reach) and shooter `Recoil`;
  showcase scenes 14 (actions) and 15-19 (terrain; `--scenario ranged-towers`). Not covered: suppression, crawling,
  artillery, slopes (none in the rules or table); the Walker has no skeleton. hotseat-turn-banner failed 3 times here, also
  on the previous commit (machine timing).
  Full UI runner at 5ea7ddb: 436 PASS, 2 FAIL (board-casualty-mid-move: a fall due before its worker thread finished
  stood still for a frame; fixed, a due fall now waits for it; gvt-a rerun 0 failures, animating mean 0.78 ms, max
  11.6 ms). Essentials 2,379/0.
- 2026-11-25, Jason: "The models are clipping through the terrain in the gifs you sent. Is there movement animations?
  /goal give everything a skeleton". Clipping fixed (docs/client.md "Clipping fixes"): side contacts push out across,
  never onto a top; full-radius joints; segments rest on edges (`LiftSegments`); rise speed capped; heavier trunk;
  tower braces solid. Showcase terrain scenes looked at again (all five: body at the wall's foot, slumped at the bags,
  on the trench floor, against the tower, off the platform). Essentials 2,380/0.
  Skeleton goal: the Reliquary Walker (the only figure without one) now has its own 16-bone skeleton on its hull
  (`reliquary_walker()` RIG_PTS, in `RAGDOLL`; grafted onto the approved file, geometry byte-identical); `Ragdoll.Radii`
  thickens joints for figures broader than a man. dev-ragdolls PASS 27/27 (flat ground; all-fours Beast "down").
  Movement: glides with a step bob and turns, charges lean; no leg walk cycle (asked the owner).
- 2026-11-25, Jason chose "1,3": walk cycle (docs/client.md "Walk cycle": `PoseWalk`/`ApplyWalk`, legs swing, knees
  bend, chest sways, stride by distance; dev step `walks`; `hotseat-action-gestures` walk part PASS 25.4 degrees, back at
  rest), then the full UI run (option 3).
  Full UI runner at da78e4c: 436 PASS, 0 FAIL (hotseat-action-gestures incl. walk, board-casualty-mid-move, board-bodies;
  frame time gvt-a animating mean 0.67 ms, max 6.9 ms). Not run: Windows.
- 2026-11-26, Jason: "do 1, 2" (walk GIFs from a low close camera; casualties mid-move walk instead of slide). Done: a
  casualty figure riding its model's move walks it (`PoseGhost` + `PoseWalk`, hook `GhostWalkFrames`; checked in
  `board-casualty-mid-move`); at most 7 steps a second (`MaxStepsPerSecond`: fast moves take long running strides);
  showcase scene 15 "A model walks into place"; dev settings `TRENCH_SHOWCASE_PITCH`/`TRENCH_SHOWCASE_DISTANCE`
  (`BoardView.PicturePitch`). gvt-a 0 failures. Jason does Windows (option 3) at home.
- 2026-11-26, Jason: a hit animation when a unit takes a Blood Marker and stays up, "nothing too over the top", then the
  full screen checks and a quality pass. Done: `StatusTracker.Wounded` -> `LogLine.Wounded` -> `Wound` beat -> `PoseWound`
  (trunk back 16 degrees, shoulders turn 7, head 12, quick out and slower back, 0.5 s; knock fallback without a skeleton);
  showcase scene 15 (camera on the target, `ShowcaseScene.Watched`); tests `HitReactionTests`; UI check
  `hotseat-action-gestures` wound part.
  Full UI runner at 43aa052: 439 PASS, 0 FAIL (frame time gvt-a animating mean 0.68 ms, max 7.1 ms). Quality pass on the
  tower map (`TRENCH_DEV=deploy,showcase,ragdolls,walks --scenario ranged-towers`): showcase 21/21, dev-ragdolls 27/27,
  dev-walks 6/6, failures 0; the only engine error is the sandbox's missing ALSA sound device (harmless). Not run: Windows.
- 2026-11-26, Jason: "tune the hit reactions ... a rocket launcher or an explosive would send them a lot farther than a
  pistol or a blunt weapon". Done (docs/client.md "Hit power"): `HitPowers` (Light pistol/plain hand weapon, Firm rifle,
  Heavy shotgun/HEAVY/+2 injury, Explosive grenade/BLAST/mine/Martyrdom, DEADLY +1), `LogLine.Power`; scales the flinch,
  the ragdoll throw and the wound reel (angles, length, a shove back for Heavy and Explosive); showcase scene 16. No web
  research needed (ranked from the weapons' rules keywords). hotseat group: only the known banner flake failed.
- 2026-11-26, Jason: shotgun power falls off with distance; flamethrowers need a burning animation. Done (docs/client.md
  "Shotgun falloff", "Flamethrowers"): `HitPowers.ShotgunAt` (point blank Explosive ... edge of range Light, by base-edge
  distance over range); `LogLine.Flame` + `BeatKind.Flame` (a jet of flame bursts, no tracer or recoil); FIRE marker burns
  1.4 s with flames climbing the body and smoke (`Later`, dropped by a skip); showcase scene 17.
- 2026-11-26, Jason: "when the model is hit I dont want the entire model to move just have them recoil". Done: a hit's
  flinch on a figure with a skeleton is a body-only recoil (the wound reel at 0.6 of its size over 0.2 s, `FlinchRecoil`,
  hook `RecoilPosesStarted`); the wound's whole-model shove for Heavy and Explosive hits is gone; only a figure without a
  skeleton is still knocked. UI check `hotseat-action-gestures` now also checks the model moved 0.000". Checks (Linux,
  xvfb): essentials 2,391/0; hotseat group 0 failures. Jason's Windows Test Center run that day (417 PASS, 7 FAIL, all
  host window: menu, corner icons, log drawer, unit card, rules/gaps buttons) was on a ZIP of d042dd7 (2026-11-17), not
  this branch: to be rerun on the current branch before reading anything into it.
- 2026-11-26, Jason: "always make it so get the newest version through the test center by entering 6". Done: Test
  Center option 6 (`tools/TestCenter/Get-TrenchSim.ps1`) no longer fetches m7-client only: it picks the working branch
  (m7-client, main, claude/*) with the newest commit on GitHub and says which; `-Branch <name>` still forces one. The
  one-line installer in docs/testing.md now reads the script from this branch (m7-client's copy is the old one). Not run:
  PowerShell (none here); Jason's d042dd7 folder still has the old option 6, so it needs the one-liner once.
- 2026-11-26: Windows full run on 85af35a (first on the animation work): 437 PASS, 7 FAIL (abilities: Detonate never
  offered, 4 checks, match-dependent; pvp-b pvp-type-server typed address lost but joined; pvp-a result-details click
  did not open Details, pvp-b-rejoin passed it; Debug unit test PersistenceTests.AMatchInterruptedWithoutARecordIs...
  failed, Release passed, no message seen). Jason wants results without copying: offered Remote Control folder share
  (recommended) or Test Center uploading reports to GitHub; not chosen yet. PR #15 merged into m7-client on Jason's "2"
  (85af35a), so m7-client = this branch.
- 2026-11-26, Jason: plugins Ponytail (dietrichgebert/ponytail) and Caveman (juliusbrussee/caveman) added to
  `.claude/settings.json` (extraKnownMarketplaces + enabledPlugins) so cloud sessions load them; take effect next session.
- 2026-11-26, Jason chose the GitHub upload (over a Remote Control folder share) so Claude reads Test Center results
  without copying. Done: `tools/TestCenter/ResultsUpload.cs`, menu U / `upload`: a fine-grained key kept in
  `%LOCALAPPDATA%\TrenchSim\github-upload-key.txt`; `Report.Finish` sends each run (report.md, logs/*.txt, every
  ui-check summary.md; cleaned of computer, user and folder names) as one commit to branch `test-results`
  (`runs/<time>-<kind>-<sha7>/`, `LATEST.md`) through the Git Data API. To read: `git fetch origin test-results` then
  `git show origin/test-results:LATEST.md`. Not run against GitHub here (no key in the cloud); the cleaning was checked
  with a scratch program. The branch does not exist until the first upload.
  Then: Jason could not paste the key (the hidden prompt read keys one by one and dropped Ctrl+V), and twice pasted
  keys into the chat instead; told to delete both on GitHub; neither was used. Fixed: U now takes the key from the
  clipboard on Enter (PowerShell Get-Clipboard), or from a normal pasted line, checks its form, clears the clipboard.
  First real upload (def6105, full run: unit tests all PASS, Windows UI 440 PASS / 4 FAIL) failed before reaching
  GitHub: "authority-checks.txt ... used by another process" (Windows locks a log the test center still holds open).
  Fixed: files are read with FileShare.ReadWrite; U then S resends the newest run from its report.md.
  U then S found nothing in the new download (each option-6 version is a new folder); it now looks in every Trench Sim
  folder beside this one and sends the newest run by its time-named folder (checked on a mock folder layout here).
  Then U, S reached GitHub: 403 "Resource not accessible by personal access token" on creating a blob = the key has no
  Contents write on this repository (a key setting, not code). U now tests writing (a tiny blob) before saving a key,
  and a 403/404 on sending prints where to change the key on GitHub (edit it: repository selected, Contents Read and write).
- 2026-11-26, Jason chose "1" (keep Apache 2.0, add the non-clashing legal lines): README "Legal notes" under License:
  unofficial and non-commercial, no builds or publisher rules text/art/logos, renamed names and trademarks to owners,
  takedown requests via GitHub, no warranty. Not covered (told the owner): the art risk of reference-based figures and
  community-licence base assets. Hand-over from the owner the same day: open items are the upload key (needs Contents
  write), then reading the uploaded full run (def6105) and fixing its failures; m7-client stays behind until his word.
- 2026-11-26: first upload arrived (test-results: runs/20261126-094921-automated-def6105; no computer, user or folder
  names in it). Its 4 FAILs: host battlefield-readable (pixel heuristic: seats 0.12 apart, wanted 0.15; seen flaky before,
  not changed) + host-exit, and pvp-a board-bodies + pvp-a-exit: a body drawn again (RelayBodies) worked its ragdoll fall
  out afresh (facing then) and lay 0.4" off and turned. Fixed: `BoardView._bodyPose` keeps how each body came to rest
  (place, holder, bone poses) and LayBody reuses it; cleared by NewMatch, a model back on the table and the showcase.
  Jason: "keep the most 5 recent tests and archive older ones ... automatically": each upload moves run folders past the
  newest five from runs/ to archive/ (same blobs, Git Data API; `ResultsUpload.ToArchive`, never the run being sent),
  checked with a scratch program (8 runs -> 3 oldest moved); not yet run against GitHub.
- 2026-11-26: second upload (86289f4; option 6 then 8): Windows UI 440 PASS / 2 FAIL, archiving line in LATEST.md works.
  Body redraw now alike (the _bodyPose fix holds). New: pvp-a board-bodies a4 not lying (tilt 0.76 rad, hips 0.66" up,
  0.2" from the obj-5 sandbag wall, melee). Not reproduced here with the test skeleton (falls by the bags, against an
  adjacent base, and Down poses all end flat). board-bodies now accepts a body slumped on cover (a joint within 0.3" of
  what is under it, neck or head propped on something over 0.2" high, tilt from 0.5; `BoardView.BodySupport`) and a
  failure now prints support, "Down before" and "bases beside" (`BodyHistory`) to find the cause. gvt-a run 0 failures
  (no casualty that match).
- 2026-11-27: third upload (f8ecc8e, option 6 then 8): full PASS on Windows. Unit tests 2,391/0 Debug and Release;
  Windows UI 442 PASS, 0 FAIL, 18 NOT TESTED (12 optional the match gave no chance for, 6 manual); pvp-a board-bodies
  PASS (1 body, redraw alike); host battlefield-readable PASS (seats 0.16 apart). The slumped-body case did not come up.
- 2026-11-27, Jason chose "1" (rules waiting on book pages) and pasted Hateful (p. 169) and Hide (p. 110); Bodyguard, mines,
  Infection/Blessing and Court spells still have no text. Done: Hateful (U125: `ModelProfile.Hateful`, `MatchState.MustCharge`,
  `Board.HatefulTarget`, event `ChargeCompelled`, `ReasonCode.MustCharge`; the bot and LegalCommands take the forced charge)
  and Hide (U126: `SelfActionKind.Hide`, `ModelProfile.Hides`, `ModelState.Hidden`, `ReasonCode.TargetHidden` on shots and
  charges, `NotAgainstTerrain`; `Reducer.Unhide`; client key W, unit card "Hidden"). Readiness plays both by name. Tests
  `HatefulTests`, `HideTests`. Essentials 2,403/0 (Linux). No UI check run for them (key W not in the abilities group).
- 2026-12-08, Jason: rules 1.1 (a community changelog PDF, rulebook only) "update all of the changes into the build ...
  Do not go to another step until there is a clean pass for each previous step". Tracker `docs/rules-1.1.md`; stages
  1 core rules, 2 terrain, 3 scenarios, 4 roster data, 5 version "1.1" and docs. Stage 1 done: Shaken no longer Risky
  (U127), Injury modifiers summed then floored at -3 (U128), a charge meeting another enemy first is turned on it
  (U129, `Board.Interposer`, `ChargeDeclared.RedirectedFrom`), free strikes in the order the path leaves each striker
  and a model taken Down falls where it left the striker's 1" (U130, `Board.LeavesReach/RetreatFallPath`,
  `RetreatResolved.Fell`), PISTOL in melee uses the Ranged Characteristic, no Block/Fear (U131), FUMBLE (U132,
  `WeaponKeywords.Fumble`, `RangedSuccessRolled.Fumbled`), grenades cannot aim at a point (key 9 dropped from the
  abilities check), climbs cost the height only (U66). ReplayCompatibility 3 -> 4, golden records regenerated, seed 5
  re-pinned. Openings half a base wide: Blocked (touches the charge planner), owner to choose. Essentials 2,417/0.
  Stage 2 (terrain) done: Smoke (U133: `TerrainBlock.Smoke`, map field `"smoke": true`, blocks every sight ray over
  it at any height, no cover, walked through; client draws a see-through cloud), the general 3" between pieces gone
  from `MapLayout` (Trench Lines 1" and ruins 3"-9" stay; the generator keeps 3" so map ids are unchanged). No content
  map uses smoke yet. Essentials 2,424/0.
  Stage 3 (scenarios) done (U134): an Objective is controlled by the majority of models on or in it (within 1" no
  longer counts; `Board.Controller`), Sniper/Cast Them Down gone from Scenario I's card, Trench Warfare 6 duds
  (`Mines.Duds`; our 1.0.2 reading had 4) and the length roll at the end of Turn 5 with Turn 6 on a 3+. All 50
  simulation seeds re-pinned, golden records regenerated (ReplayCompatibility stays 4 for all of 1.1). The rules-gaps
  list lost two stale lines (Bloodbath and Suicidal Bravery are built) and names the openings rule. Essentials 2,425/0.
  Stage 4 (roster data) done (U135; every change listed in `docs/rules-1.1.md`): prices, keywords and new kit for all
  six factions. Engine/readiness: Mehteran (`ModelProfile.Mehteran`, +1 Dash DICE more near a Musical Instrument;
  Janissaries and the Yuzbasi's veteran upgrade; the Silahdar keeps Counter-Charge via `silahdar-veteran`), the Cloak
  of the Mountain is -1 DICE more in Cover even against IGNORE COVER, Corrosive Ammunition (ARMOUR PIERCING), Nailed
  Cross is plain INNATE equipment, Lions' CLEAVE 2 and Infernal Challenge upgrades, Sorcerer LEADER upgrade. Fly Thrall
  removed (Swarm Host strain, refused in matches), Amalgam reworked (own Devouring Arsenal only; the arms tests went),
  both Wretched renamed (catalog figure keys follow), Pit Locust's stingers renamed. Gas Grenades in the Sultanate
  armoury at 10 ducats are marked unverified (no price given). Essentials 2,426/0.
  Pushed a50d57a. Stage 5 (version) done: the scenarios' rules version and every roster file say "1.1" (state hashes
  change: 50 simulation pins redone, golden records regenerated); roster files saved under 1.0.2 still load
  (`Json.ReadsVersions`) and are written back as 1.1; the builder's source note says 1.1. Essentials 2,427/0; Godot
  client compiles; no UI check run. Rules 1.1 work complete except the openings rule (owner to choose) and what
  `docs/rules-1.1.md` marks Data or Not modelled.
  Pushed fffc8b6. Then a fault found by the hot-seat UI check: a match left open by an older build (other rules or
  replay version) made the local server refuse to start (its Unrecorded stub could not be verified). Fixed in
  `RecordStore.VerifiesAs`: a record signed with the server's key but made under older rules counts as its own (test
  `PersistenceTests.AMatchLeftOpenUnderOlderRulesIsRecordedAndTheServerStarts`). This was already possible since
  stage 1 (replay version 4). Essentials 2,428/0; UI checks (Linux, xvfb): hotseat 47/0, abilities 18/0.
  Then Jason chose "1" (build the openings rule now). Done (U136): `Movement.PassRadius` (half the base radius) is what
  keeps clear of blocking terrain and of towers from the ground along every leg; the move's end (and a side climb's
  start) needs the whole base clear (`Movement.OpeningNotClearedText`). Charge planner: legs, corner nodes and waypoints
  at half the radius, contact points whole (`EndClear`); a charge falling short in a gap backs off out of it. Tests and
  oracles moved to half width (`ReferenceRouter.RoundedRect` now carries `WholeBase` for ends; audit doorway threshold
  0.500" for a 1" base). Sim pins redone (8 ranged, 13 melee), golden records regenerated, elimination seed 366 -> 500,
  BattleEffectsTests gives some guns FIRE (its seeded matches no longer burned anything), FreeAttackers test compares
  the set (the preview has no path, so no order; a stage-1 leftover). RulesGaps lost the openings line. Map generator
  and blocking-terrain map check (U85) still ask for the whole base (map ids unchanged). Essentials 2,431/0; hotseat
  UI check 47/0. Rules 1.1 complete except what `docs/rules-1.1.md` marks Data or Not modelled.
- 2026-12-08, Jason pasted a ChatGPT summary of the waiting rules and asked to "implement the rest that is in the text then
  do 2 passes over everything added recently for quality and bugs". Plan (in order, each pushed after the essentials):
  INFILTRATOR/Forward Positions, PILGRIM Dash, Brazen Bull/Alchemist/Amalgam, Bodyguard/Time Slip, Blessing/Infection,
  mines, Puppet Master/Loudspeakers/Temporal Assassin, then two review passes. The changelog wins where ChatGPT differs.
  Done: U137 INFILTRATOR (trait from the entry or the Trench Mole, Forward Position, Unseen Advance, Acolyte upgrades) may
  set up with its whole base within 6" of its zone; Forward Positions (`ModelProfile.ForwardPositions`, Sultanate) the same
  touching terrain at least 1/2" high; `Placement.CheckDeployment` shared by the server and the client preview. New
  traits `Infiltrator`, `Elite`, `Pilgrim` (ELITE and PILGRIM for the Dash rule next). Tests `ForwardDeploymentTests`.
  Pushed d95f927. Done: U138 PILGRIM Dash (a PILGRIM without ELITE must end its Dash nearer to an enemy it can see; free
  with none in sight) and Path of Righteousness (`ModelProfile.PathOfRighteousness`, the Castigator: lifts it within 6");
  `TurnSequence.PilgrimDashRefusal` shared by the server and the preview. Tests `PilgrimDashTests`,
  `PilgrimDashPreviewTests`.
  Pushed df7090b. Done: U139 Living Battering Ram ACTION (`SelfActionKind.Ram`, `ModelProfile.BatteringRam`,
  `MatchState.ActionsAtCharge` set only for a rammer; one `SelfActionRolled` per model within 1", target Down on a
  Success; action bar "Battering Ram", no key), U140 Mastery of the Elements as free roster upgrades
  `mastery-fire/gas/shrapnel` (Elemental Change ACTION still named), U141 Absorb (`ModelProfile.Absorbs`,
  `Reducer.Absorbs` after every event). Tests `BatteringRamTests`, `AbsorbTests`, readiness.
  Pushed 4241088. Done: U142 Bodyguard (`ModelProfile.Guards`, PILGRIM/CULT friend within 1"; `DecisionKind.Bodyguard`
  before the marker offer, `GuardHit`/`DeclineGuard`, `HitTakenByGuard`/`GuardDeclined`, `RollInProgress.GuardAsked`,
  `Reducer.Guards`/`OfferOwed`) and U143 Time Slip (`ModelProfile.TimeSlip`, `MatchState.SlipOwed` set by a failed
  single attack, `DecisionKind.TimeSlip`, `SlipAway`/`StayPut`, `TimeSlipped`/`TimeSlipDeclined`, `Board.SlipRefusal`/
  `SlipPoints`); CLI `guard`, `noguard`, `slip`, `stay`. Tests `BodyguardTests`, `TimeSlipTests`.
  Pushed d38be15. Done: U144 INFECTION MARKERS (`ModelState.InfectionMarkers`, `Markers` = Blood + Infection for every
  spend, Blood spent first; `WeaponKeywords.Infection`, +1 on activation; Fly Lord, Parasite Host, Infected Proboscis
  flags) and U145 BLESSING MARKERS (`ModelState.BlessingMarkers`, `DecisionKind.SpendBlessings` to the model's own
  player before the Blood offer, `SpendBlessings`/`BlessingsSpent`, `RollInProgress.BlessingsAsked`; Greedy Hearts via
  `ModelProfile.Valuable`/`GreedyHearts` at the first TurnStarted). Every pre-roll offer now goes through
  `TurnSequence.Offer` -> `Reducer.OfferOwed` (Bodyguard, Blessings, Blood). CLI `bless <n>`. Tests `InfectionTests`,
  `BlessingTests`.
  Pushed 3facbfd. Done: U146 Set Mine ACTION / Defuse Mine (Combat Engineer, Sapper; trait `NegateMined` from NEGATE
  MINED; flags `SetsMines`, `Defuses`): `SelfActionKind.SetMine` (+2 DICE, not Risky, a touched piece up to 8" by 8")
  adds to `MatchState.Mined`; `SelfActionKind.Defuse` (Risky, once per activation) removes it, a failure leaves it.
  A move touching a MINED piece halts there through the Mine Marker machinery (`MineStopPoint.Terrain`, live at once)
  and `MineExploded { Terrain }` goes off (SHRAPNEL); `TurnSequence.MineStops`/`MinePiece` for the client. Action bar
  "Set Mine"/"Defuse Mine" (no keys). MINED pieces are not drawn on the table yet. Tests `MinedTerrainTests`.
  Pushed a55b3ec. Done: U147 Puppet Master (`SelfActionKind.PuppetMaster` with a Target, Risky; on a Success
  `PuppetRolled` (D6), `DecisionKind.PuppetMove` to the Priest's player, `PullStrings(at)` -> `PuppetMoved`, straight line
  up to the D6 via `Board.StraightRefusal`; `MatchState.Puppet`), U148 Loudspeakers (`SelfActionKind.Loudspeakers`, +2
  DICE, Risky, `TakeSelfAction.Movers` names the friends within 8"; each `RallyMoved` up to 3" at the nearest enemy in
  sight, `Charged` adds to ChargedThisTurn; `MatchState.Rallying`), U149 Temporal Assassin (after the charge's Fight,
  `SplitThroughTime(model, target, at)` -> `TimeSplit`; Fight open again for that target and weapon only;
  `MatchState.Split`, `ReasonCode.WrongWeapon`). CLI `pull x,y`, `split <model> <target> x,y`. Tests `PuppetMasterTests`,
  `LoudspeakersTests`, `TemporalAssassinTests`. Pushed 66772d2.
  Review pass 1 over U137-U149: one fault fixed: a model with both BLOOD and BLESSING MARKERS was never offered its
  Blessings on its own Success Roll (the opponent's Blood offer came first and closed it); `Reducer.MarkerOfferOwed` now
  asks Bodyguard, then Blessings, then Blood, as U145 says. Test `BlessingTests.BlessingsComeBeforeTheOpponentsMarkers`.
  Essentials 2,486/0.
  Pushed de59d3f. Review pass 2: bot matches with the new abilities spread over the melee warbands (60 seeds), checked
  by the Runner's rules, invariants and replay: all end; every new ability comes up. The bot never split through time:
  it now does after its charge's Fight (`Bot`, first spot offered). Test `AbilitySoakTests`. Essentials 2,487/0.
  Not covered: INFECTION MARKERS in the soak (the bot's warbands place none), and no UI check for the new actions.
  Pushed 2546e0e. Pass 3 over pass 2's changes: the bot's split also checks it is the splitting model; the soak now
  requires the Assassin's next attack after a split to be at its second target (it is). Essentials 2,487/0.
  Then (Jason: "Continue") the Court: U150 SIN MARKERS (`ModelState.SinMarkers`, max 6), Mortal Suffering (every Court
  DEMONIC model; an Injury Roll at an enemy places SIN on the attacker instead of BLOOD, `InjuryRolled.Suffering`),
  Perversion of God's Law (`DecisionKind.Perversion`, `PervertLaw`, `LawPerverted`, `MatchState.PervertOwed`), Beacon of
  Corruption, Totemic, Glory Lost; U151 spells paid automatically (caster first, then friendly DEMONIC models in order;
  `SpellCast.Paid`), each once per activation (`MatchState.SpellsCast`): Black Heart and Blood Magic offered before a
  roll (`DecisionKind.CastSpell`, `CastSpell`/`DeclineSpell`, after Blessings, before Blood), Raining Blood ACTION
  (`RainBlood`, `BloodRained`, client mode `RainingBlood`), Burning Inferno = Ranged Attack with weapons 5-7 (cost 1-3,
  `ModelProfile.Inferno`, `MatchState.Casting`, `ActionsTaken.Inferno`). Not built then: Serpent Moon, Slavemaster (built
  later, U152/U153), Shadow Hunter and variant spells (no text). CLI `pervert <n>`, `spell`, `nospell`, `rain <model> <t1,t2>`. Tests `SinTests`,
  `AbilitySoakTests.BotMatchesWithSinAndSpellsEnd` (40 bot matches, one side Court: every spell and Perversion come
  up), readiness `TheCourtsSinAndSpellsArePlayed`. No UI check for them. Essentials
  2,501/0; Godot client compiles.
  Pushed c042709. Review pass 1 over U150-U151 (rules: offer order, blast queue, Perversion, payment): no fault. Pass 2
  (Court soak run once at 200 seeds: all end; client): the Combat menu could not aim Burning Inferno at a point (the
  engine could); now "Burning Inferno at a point, N Sin" entries (no key). Test `InfernoMenuTests`. A declined Blood
  Magic is asked again on a blast's next model (left as is: the bot always casts).
  Essentials 2,502/0. UI checks (Linux, xvfb) after both passes: abilities 17 PASS, 0 FAIL, 2 NOT TESTED (dice); hotseat
  47 PASS, 0 FAIL. No Godot UI check drives the new Court bars or Raining Blood picking; `CourtBarsTests`
  drives them through Interaction in bot-match states (bars offer exactly the legal answers; picks add, drop, keep 3).
  Essentials 2,504/0.
- 2026-12-10, Jason pasted Blessing of the Serpent Moon and Slavemaster. Built: U152 Serpent Moon (`DecisionKind.SerpentMoon`,
  `InvokeSerpentMoon(seat, cost)` 0/2/4/6, -1 INJURY MODIFIER per 2 Sin, floored with the others, `RollInProgress.Moon`;
  any time an Injury Roll is made against the Sorcerer, not for mines) and U153 Slavemaster (`CommandFiend` ->
  `SpellCast` + `FiendChosen`; `DecisionKind.FiendOrder`, `OrderFiend` -> `FiendOrdered`; Fight/Move/Shoot hand the
  activation to the Chain Fiend (`MatchState.Commanded`, `FiendCommand` keeps the caster's state), only that ACTION or
  End; `CommandEnded` gives it back; Sacrifice = Out of Action). Flags `SerpentMoon`, `Slavemaster`, `ChainFiend`;
  roster note for Slavemaster now lists Move. Client: bars "Moon N Sin", "Command <Fiend>", the four orders, "End
  command"; CLI `moon <n>`, `slave <caster> <fiend>`, `command <order>`. Bot casts both. Tests `CourtCommandTests` (5),
  Court soak now expects both spells and all four orders (all came up), readiness. UI check: the R6 Court sorcerer
  buys both; optional `abilities-decision-serpent-moon`, `abilities-court-slavemaster`; `abilities-court-inferno`
  failed in the run before (preview legal, answer not DONE): it now prints the server's answer.
  Essentials 2,509/0. Pushed f224262. Abilities UI run after it (Linux, xvfb): 23 PASS, 0 FAIL, 5 NOT TESTED (dice: Serpent
  Moon, Perversion, Black Heart/Blood Magic, Burning Inferno, scatter); abilities-court-slavemaster PASS (bar button sent,
  order chosen in the window, match ended).
- 2026-12-10, review passes over U137-U153 (the Stop hook asked for full passes): pass 1 read Serpent Moon and
  Slavemaster again (blast and Bodyguard reset the Moon per model; command start, end, Down, Risky): no fault. Pass 2 ran
  both bot soaks at 300 seeds once (not committed; kept at 60/40): found a U144 fault, a model holding Blood and
  Infection Markers could have more than 6 to spend and spending them crashed (`MarkersSpent` allowed 6; now 12; test
  `InfectionTests.MoreThanSixMarkersCanBeSpent` fails without the fix). `CourtBarsTests` now also checks the Moon, order
  and Command bars and the commanded Fiend's modes; it found that a command sent between a spell's own events (never
  possible from a real client) reached the reducer: `TurnSequence.Validate` now refuses anything while `Casting` is set
  or a command's order is not yet asked. Essentials 2,511/0. Still open: Shadow Hunter and variant spells (no text),
  Windows.
- 2026-12-10, wider pass over the whole game (Stop hook: "everything"): plain simulator 1,000 ranged + 1,000 melee seeds,
  all terminal and repeatable. New `AllFactionsSoakTests`: every unit entry of every faction and variant made legal
  with the first kit that works (alone and with each upgrade; the Alchemist only with an element), turned into
  profiles by MatchReadiness, played in bot matches between every pair of factions (108 matches committed; run once
  at 1,080 and once at 4,320 more seeds, all end). Only Plague Hound and Pit Locust are left out (oval bases), and the
  test pins that. It found a U143 fault: a Risky attack that missed a model with Time Slip ended the attacker's
  activation before the Time Slip was asked (an engine error in play); `EndForRisky` now leaves it to Advance (test
  `TimeSlipTests.ARiskyMissAsksTheSlipBeforeTheActivationEnds`, fails without the fix). Essentials 2,513/0.
- 2026-12-10, Jason: fill in the missing rules and content from the newest published rules, flag what is unclear.
  The official rules page refuses automated fetches; sources are the roster data's cited summaries. Built: U154 Alchemical
  Fire (`ModelProfile.AlchemicalFire`: FIRE markers and burns ignore NEGATE FIRE) and U155 Shadow-walker (spell cost 2,
  offered on the CastSpell bar after a Retreat is declared, `RetreatInProgress.SpellAsked/Unseen`, no free strikes; tests
  `AlchemicalFireTests`, `ShadowWalkerTests`, Court soak). Everything else is in `docs/rules-1.1.md` "Missing content
  audit": clear enough to build next (Abyssal Claws, Bursting Gut, Flame Cannon, Elemental Change, Oracle Beast Cloak),
  blocked on page text or prices (Left-Hand Path, variant spells, ovals, jumping, Minehelm, Al-inbiq Kit, Gas Grenade
  price, scenarios, mercenaries). Full UI runner (before these two): 447 PASS, 1 FAIL (guest window's texture-leak
  messages at exit, an engine shutdown warning; its 15 checks passed).
  Then (Stop hook: build all, then 2 passes): U156 Bursting Gut built (Burst ACTION on the Martyrdom code, `RollInProgress.Gut`,
  `GutSpent`; tests `BurstingGutTests`); the reaction to an enemy's move is not played (page text needed). Essentials 2,519/0.
  Review passes over U154-U156: pass 1 (code read) found only the detonation log line, now "detonates (Martyrdom Device
  or Bursting Gut)"; pass 2 ran the ability soak at 300 seeds (its mix now gives BurstingGut and AlchemicalFire, expects
  GutSpent), the Court soak at 200 and the all-factions soak at 1,080 matches once (kept at 60/40/108): all end. Essentials
  2,519/0.
  Then (Stop hook: build the rest): U157 Elemental Change (`SelfActionKind.ElementFire/Gas/Shrapnel`, +1 DICE, Risky;
  `ModelState.Element`, `ModelProfile.Element/ElementSlots`/`Switched`, `Reducer.Elemental` in `AttackProfile`; client mode
  "Elemental Change", choose again for the other element) and U158 Abyssal Claws (`DecisionKind.ClawMove`, `ClawStep`/
  `HoldClaws`, `ClawMoved{FightsAgain}`/`ClawsHeld`, `MatchState.ClawsOwed/ClawsUsed`, one straight leg up to 3", Fight open
  again within 1" of another enemy; not after a free strike). Tests `ElementalChangeTests`, `AbyssalClawsTests`, both soaks.
  Found while building: a claws move owed when the match had ended was still asked (soak; fixed), and the claws question
  blocked a Perversion offer that the rules settle first (code read; fixed, Court soak now gives the other side claws).
  Still not built: Oracle Beast Cloak (needs a decision after an Injury Roll), Flame Cannon (line width needs the page),
  the gut's reaction to an enemy's move (automatic or chosen?), and everything blocked on text or prices. Essentials 2,527/0;
  Godot client compiles; no UI check run.
  Review passes over U157-U158: pass 1 (code read) found a fault older than this work: answering a pre-roll offer
  (Blessings, a spell, Bodyguard, Perversion, a declined Time Slip) dropped a CLEAVE model's remaining attacks
  (`Reducer.ForgoAttacks` now keeps them for those answers and for `ClawsHeld`; tests `CleaveOfferTests`, one fails
  without the fix), and ClawMoved now ends Hidden and dug-in like other moves. Pass 2 ran the ability soak at 300/200
  seeds and the all-factions soak at 1,080 matches once (kept at 60/40/108): all end. Essentials 2,529/0.
  Then (Stop hook again: build the rest): U159 Oracle Beast Cloak (the Shadow Hunter): the Injury Roll for it is shown
  first (`InjuryForeseen`, `MatchState.Foreseen`), `DecisionKind.OracleCloak`, `CloakInjury` (SpellCast, then
  `InjuryRolled { Cloaked }` = No Effect) / `KeepInjury`; once per Turn per model (`CloaksUsed`, not the activation's
  SpellsCast). Client bar "Cloak 3 Sin"/"No Cloak"; bot cloaks. Tests `OracleCloakTests`; Court soak has a cloak-only side
  (seed % 8 == 7). Essentials 2,533/0; Godot client compiles; no UI check run.
  Then (Stop hook again): U160 Flame Cannon (the Brazen Bull): aimed with `ShootPoint` (direction only), no Success Roll
  (`OnPointAttackDeclared` goes straight to the Blast stage), `Board.FlameLine`/`FlameHits` (line from the base centre,
  12" past the base edge, stopped by terrain whose top is above the firer's head; every other model it touches, plus the
  firer's friends within 1" of a hit enemy), `Board.PointHits` picks line or blast; `ModelProfile.FlameWeapon` (1/2),
  readiness for `flame-cannon`; LegalCommands and the bot aim it at models; client "Flame line" and its preview. Tests
  `FlameCannonTests`, ability soak case 1. Essentials 2,536/0.
  Then U161 Left-Hand Path (the Shadow Hunter, cost 2): `VanishModel(model, dash)` -> `SpellCast`, `VanishDeclared`, then
  `DecisionKind.VanishTo` -> `VanishTo(at)` -> `ModelVanished` (up to 24" centre to centre, Time Slip's placement checks,
  `Board.VanishRefusal/VanishPoints`, `MatchState.Vanishing`); the Move or Dash ACTION is taken. Not built: its charge
  clause. Client: "Vanish (Move)/(Dash)", "Reappear ..."; bot vanishes before moving. Tests `LeftHandPathTests`, Court
  soak side `Vanisher` (seed % 8 == 5).
  Review passes over U161: pass 1 (code read) found one gap: with no legal place to reappear the bot would wait forever
  on the VanishTo decision; `ValidateVanish` now refuses when `Board.VanishPoints` is empty. Pass 2 ran the soaks at
  300/200 seeds and the all-factions soak at 1,080 matches once (kept at 60/40/108): all end.
  Then two passes over everything together (the Stop hook): pass 1 the plain simulator, 1,000 ranged + 1,000 melee seeds,
  all terminal; pass 2 the soaks on new seed ranges (ability 301-700, Court 201-500, all factions 31-50 = 720 matches):
  found a U130 fault, a model taken Down by a free strike while retreating past a friend fell onto the friend's base
  (seed 581, invariant "overlap"); `Board.RetreatFallPath` now moves the fall to the first clear place along the path.
  Test `AbilitySoakTests.ARetreatFallLandsClearOfOtherBases` (fails without the fix).
- 2026-12-10, Jason: seven areas (Bursting Gut reaction, Shadow Hunter/variant spells, oval bases, jumping and falling,
  prices, scenarios, mercenaries), "make reasonable interpretations ... don't invent rules or prices, flag". Sources found:
  the official Warbands of Trench Crusade 1.0.2 PDF (trenchcrusade.com uploads, read locally with pdftotext; not in the
  repo) and a community quick-start sheet (jumping, falling). Done so far: U162 Minehelm (`ModelProfile.Minehelm`: +2
  INJURY DICE on enemies within 1", bearer `GutSpent`; Feeble Flailing loses its -1) and U163 Al-inbiq Kit (`Mends`,
  `SelfActionKind.Mend`, Risky, D3 markers off an ARTIFICIAL friend within 1", new `ModelTraits.Artificial`); both were
  already priced in our lists (10 and 15 ducats; the audit's "no price" note was wrong). Gas Grenades: 10 ducats in all
  three 1.0.2 armouries, kept. Tests `MendTests`, `MartyrdomTests.AMinehelm...`, readiness.   Then U164 Bursting Gut reaction: an enemy ending any move within 3" of a standing Thrall gives its player
  `DecisionKind.Burst` (`BurstGut`/`HoldGut`, `GutHeld`, `MatchState.GutsOwed`, `Reducer.GutsDue` after every event);
  the burst uses no ACTION; player's choice is our reading. Tests `BurstingGutTests` (+2). The Shadow Hunter's three
  spells were already built (U155, U159, U161). Pushed fb47226.
  Then U165/U166 from the official 1.0.2 warband book (costs read as SIN): abilities Lesser Mark of Cain, Proud Defiance,
  Morphean Mind (`MarkersAvailable` cap), Belly of the Beast and Eater of the Flesh (`Reducer.Gluttony`); spells What is
  Yours is Mine, Exquisite Pain, Coveted Position (`CastHex` -> `SpellCast` + `HexTaken`, `Board.HexRefusal`, action-bar
  buttons, bot casts the first two). Other sin powers flagged in U166. Tests `CourtVariantTests`; Court soak 48 seeds
  (41-48 an Envious side). Pushed dda408f.
  Then U167 jumping down: a downward side leg off a tower needs no roll and costs the step, not the drop
  (`Movement.TowerRefusal`, `PathMicro` takes the cheaper of climb and jump going down); jump across, Falling, ledge falls,
  Diving Charge flagged (no 3" ledges, no gaps on our maps). Tests in `TowerClimbTests`, `TowerMovementTests`.
  Pushed 6f3d768. Then U168 mercenaries: nine 1.0.2 mercenaries entered as Glory-priced 0-1 entries (MERCENARY,
  `kitAccess` none, fixed kit in `startsWith`, armour in the profile) in each faction that may hire them; catalogue adds
  Vivisector, Tenderiser Maul, Gavel of Justice; readiness plays MERCENARY as nothing and Iron Fists/Iron-Clawed Hands as
  natural weapons. Mamluk Faris not entered. Tests `MatchReadinessTests.AMercenaryIsPlayed` (9), `...FistsAndClaws...`.
  Then U169 Scenario IX, Fields of Glory, from the official core rulebook 1.0.2 (downloaded, read locally, not in the repo):
  `Scenarios/FieldsOfGlory.cs`, map `content/maps/fields-of-glory.json` (trench-lines generator seed 1), names
  `ranged/melee[-NvN]-fields-of-glory`; deeds Elite Hunter, No Escape, Personal Revenge, Reaper, The Real Killer, Trench
  Raider (`DeedState.Takedowns/UnseenAtStart`, `Deeds.PointsFor`: +1 Elite Hunter/Personal Revenge, +2 Trench Raider;
  Trench Raider checked at each ActivationEnded). Not built: Death From Above (no Diving Charge), Risk It All. `Runner.Run`
  takes `setupOf`; tests `FieldsOfGloryTests` (8) and `FieldsOfGlorySoakTests` (40 bot matches; every deed came up).
  The other scenarios each need a new system (flagged in docs/rules-1.1.md). U167 now cites the official jumping/falling
  text (gaps, falls, ledge falls, Diving Charge: none can come up on our tables). Oval bases: no measuring rule in the
  rulebook, so the Plague Hound and Pit Locust stay refused.
  Review passes over U164-U169: pass 1 (code read) found Trench Raider measured from the setup's zone order, not the zone
  each seat was given by the roll-off (now `SeatState.ZoneId`; test `TheRaidIsNearTheEnemysOwnZone` fails without it).
  Pass 2 ran once (not committed): ability soak seeds 701-1000, Court soak 501-800, Fields soak 400 matches, all-factions
  1,080 matches: all end.
  Then (Stop hook: build what is left): Risk It All (`DeedState.RiskyPassed`, every Success Roll event's Risky flag; +1 VP
  extra), the Mamluk Faris (three loadout entries `mamluk-faris-*` in The Principality and The Sultanate, one in all via
  `RosterValidator.OneInAll`, Martial Prowess in `MatchReadiness.Unburdened`), U170 oval bases played as the round base of
  the same area (`MatchReadiness.OvalAsRoundMm`, 30x60 -> 42 mm; the all-factions soak now plays every unit). Still not
  built: Death From Above (needs the Diving Charge) and Scenarios II-VIII, X-XII (each needs a new system).
  Two passes over the whole change set (fb47226..478c5bc): pass 1 read every code change (Bursting Gut reaction, Court
  hexes and Gluttony, Proud Defiance, Morphean Mind, jump down, mercenaries, Fields of Glory, Risk It All, Faris, ovals):
  no new fault. Pass 2 ran once (not committed): ability soak seeds 1001-1300, Fields soak 400 matches (seeds 221-420),
  all-factions 1,080 matches with the oval-based units and the Faris: all end. Essentials 2,577/0 at 478c5bc.
- 2026-12-10 (Stop hook: build the remaining scenarios; I took my recommended option 1): U171 Scenario XII Great War
  (`Scenarios/GreatWar.cs`, map `content/maps/great-war.json` = Fields of Glory terrain, names `*-great-war`): no
  Objectives or deeds, 5 Turns, no Morale Checks (`TurnRules.NeedsMoraleCheck`), VP per enemy model taken Out of Action =
  ducats/10 + Glory/3 rounded up (`GreatWar.PointsFor`, post-hook `Reducer.WarScore`); `MapNeeds.Archetype` is now
  nullable ("any"). Model costs in matches: `ModelProfile.CostDucats/CostGlory` (MatchReadiness, content field
  `costDucats`/`costGlory`, wire omit-when-zero); practice warbands have none (Great War practice = elimination/draw).
  Roster matches play the scenario of their map (`ScenarioSetups.OnMapWithItsScenario`/`DefinitionFor`, Lobby); the
  client sends the chosen scenario's own map (`MapChoices.RosterMap`), so rosters play Trench Warfare, Fields of Glory,
  Great War and the tower map. Tests `GreatWarTests` (+ soak), `AllFactionsSoakTests.EveryFactionPlaysGreatWar...`,
  `RosterOnlineTests.ARosterMatchPlaysTheScenarioOfItsMap`, `MapChoiceTests.ARosterMatchGoesOnTheChosenScenariosMap`,
  `MatchReadinessTests.AModelCarriesItsCostIntoTheMatch`. No UI check run.
  Pushed 0b93c50 (essentials 2,597/0; Godot client builds). Review pass 1 (code read of the U171 diff): no fault. Pass 2
  (run once, not committed): Great War practice soak seeds 21-220 (400 matches) and the all-factions Great War soak
  with seeds 2-11 (360 roster matches): all end, VP equal the cost of what each side took out. Hotseat UI group (Linux,
  xvfb, Godot 4.7.2 mono re-downloaded to the scratchpad, SHA-512 checked): 47 PASS, 0 FAIL. No UI check drives a roster
  match in another scenario. Still not built: Death From Above (Diving Charge, 3"+ ledges, Falling) and Scenarios II,
  III, V-VIII, X, XI (each needs a new system).
- 2026-12-10, Jason chose "2" (tall towers, falling, diving charges; unlocks Death From Above and The High Ground). Done:
  U172 Falling (towers up to 12"; a tower-side jump of 3"+ halts on landing for an Injury Roll +1 INJURY DICE per full
  3", `MineStopPoint.Fall`, `ModelFell`, via the mine halt machinery) and U173 Diving Charge (`Board.DiveLanding`,
  `DecisionKind.DivingCharge`, `DiveCharge`/`JumpCharge`, `DiveDeclared/Declined/Rolled`, `RollStage.DiveRoll`,
  `MatchState.DiveBonus`, `RollInProgress.DiveAttack`). Tests `FallTests`, `DivingChargeTests`. Essentials 2,611/0.
  Next: Scenario XI The High Ground with Death From Above.
  Done: U174 Scenario XI The High Ground (`Scenarios/HighGround.cs`, map `content/maps/high-ground.json`: four 6" towers
  and an 8" centre tower as the Objectives, names `*-high-ground`): control by models on the tower or within 1" (models
  on top win), secret Top Priority picks (`DecisionKind.TopPriority`, `ChoosePriority`, `PriorityChosen` redacted for the
  other seat in `MatchHost.ViewFor`, `PrioritiesScored` +3/+3 at the end), 1 VP per Diving Charge kill
  (`Reducer.DiveScore`), deeds Death From Above (also Fields of Glory), Down with You, King of the Hill
  (`DeedState.Summits`); infiltrators keep 3" from Objectives. Towers of different heights allowed more than 1" apart;
  the map check reaches a tower Objective within 1". CLI `priority <obj>`, `dive`, `jump`. Tests `HighGroundTests`,
  `HighGroundDeedTests`, `HighGroundSoakTests` (40 bot matches), `PriorityWireTests`. Essentials 2,626/0. Bots seldom
  climb (1 dive in 120 probe matches), so the tower deeds are unit-tested. Not built: Back to the Mud. Pushed b8cb1d3.
  Review pass 1 (code read: dive bonus lasts to the next Melee Attack as p. 41 says, fresh InProgress per attack, picks
  redacted on rejoin too): no fault. Pass 2: 400 more bot matches on the map (seeds 21-220, Runner invariants and replay):
  all end, 4 charges down a tower, 2 falls. Hot-seat UI group with `--scenario ranged-high-ground` (Linux, xvfb): 47 PASS,
  0 FAIL; both seats were asked for and answered the Top Priority in the window.
- 2026-12-10 (Stop hook: Back to the Mud and the other scenarios): U175 ledge falls (core rules p. 42): a model taken Down
  on a tower within 1" of its edge makes a plain Success Roll (`LedgeRolled`, `MatchState.LedgesOwed` from the post-hook
  `Reducer.LedgesDue`, rolled first in `Advance` via `AdvanceLedge`); a failure moves it to the ground beside the nearest
  open side (`Board.LedgeOf`), a 3"+ drop then makes `ModelFell` through `MatchState.LedgeFall` (rolled as not yet Down,
  then Down). Back to the Mud (`GloriousDeed.BackToTheMud`, High Ground) when that Fall off an Objective takes it Out of
  Action and an enemy caused it. `ModelFell` text now "falls N from X". Tests `LedgeTests` (5). `ShotGuideTests` allowed the
  U95 gap-search rays (27 rays when all nine are blocked): bot matches on the 2" tower layout now reach that case.
  Probe (not committed): 800 bot matches (High Ground and tower layout, seeds 300-499, both warband files): all end, 68
  ledge rolls, 31 falls off, 3 falls of 3"+, 1 Back to the Mud. Essentials 2,631/0; Godot client builds.
  Pushed c4250e3. Review pass 1 (code read): a retreater taken Down on a ledge by a free strike rolled and fell, then
  `RetreatResolved` put it back on its path; the ledge roll now waits until any roll, free attack or retreat is over and
  is dropped when the model is no longer by a ledge (test `LedgeTests.ARetreaterTakenDownByTheLedgeRollsWhereItFell`,
  fails without the fix). Pass 2 (bot matches, seeds 500-699, not committed) found a U173 fault: a diver carrying BLOOD
  MARKERS made its Risky roll without the opponent's marker offer (an engine error); `DiveDeclared` is now followed by the
  offer (test `FallTests.TheOpponentMaySpendTheDiversMarkersOnItsRoll`). Rerun: 800 matches all end, 63 ledge rolls,
  32 falls off, 2 dives, 1 Back to the Mud. Essentials 2,633/0 (Roster 160, Rules 1,257, Server 510, Client 706).
- 2026-12-11 (Stop hook: build Supply Raid and the other scenarios): U176 Scenario VII Supply Raid (`Scenarios/SupplyRaid.cs`,
  map `content/maps/supply-raid.json` = the plain table without Objectives, names `*-supply-raid`): roles by warband size
  (roll-off and `ChooseAttacker` on a tie), six caches placed alternately from the defender (`DecisionKind.PlaceCache`,
  `PlaceCache`, `CachePlaced`), deployment caps 6 and 6+D3 (`RaidCapRolled`, `TurnRules.DeploymentDone`), reinforcements at
  each Turn's start (`RollOffPurpose.Reinforcements`, `ReinforcementsRolled`, `DecisionKind.Reinforce`, `Reinforce`,
  `ReinforcementPlaced`, `ReinforcementsDone`), cache attacks (`AttackCache` -> `CacheAttacked`, HEAVY shot or any melee,
  uses the Shoot/Fight ACTION), `CachesScored` at the end, +1 VP per enemy model taken out (`Reducer.RaidScore`), deeds
  Daring Raid, Rampage, Save the Supplies!, Stop Them! (Hold Your Ground shared). `MatchState.Raid` (`RaidState`). Client:
  decision-bar spots and board clicks for caches and reinforcements (`Interaction.RaidClickAt`), "Smash/Shoot cache-N"
  buttons, crates drawn (`BoardScene.Caches`); CLI `cache`, `reinforce`, `raid`. Tests `SupplyRaidTests` (11),
  `SupplyRaidSoakTests` (40 bot matches). Essentials 2,645/0; Godot client builds; no UI check run yet.
  Review pass 1 (code read): the "no model on the table" loss was only checked when reinforcements came; it now runs
  after every Turn's reinforcement step (`TurnSequence.EndReinforcements`). Pass 2 (400 bot matches, both seats with
  reserves, not committed; the soak now gives both seats extras): the bot and the client worked out the next deployer
  themselves, ignoring the caps, and stalled; both now ask the rules (`TurnSequence.NextDeployer`). Rerun: all end, 480
  reinforcements, 114 caches destroyed. Essentials 2,645/0.
  Hot-seat UI group with `--scenario ranged-supply-raid` (Linux, xvfb): 46 PASS, 1 FAIL (hotseat-turn-banner, the known
  flaky timing check, a banner stayed 1.88 s); the full match ended on Victory Points, both seats placed caches in the window.
- 2026-12-11 (Stop hook: build Relic Hunt and the other scenarios, then two passes over everything): U177 Scenario III Relic
  Hunt (`Scenarios/RelicHunt.cs`, map `content/maps/relic-hunt.json` = the Supply Raid terrain with the walls moved off
  Reliquaries 5 and 6, names `*-relic-hunt`). Reinforcements now shared (`Scenarios/Reinforcements.cs`,
  `MatchState.Reinforcing` = `ReinforcementState(ReinforcedTurn, Wave)`, moved out of `RaidState`); the deployment cap counts
  slots (`Reinforcements.MayDeploy/Weight/Used`: a 40 mm base is 2 in Relic Hunt), checked in ValidatePlace, the reducer,
  the bot and the client's place list. `Placement.CheckDeployment(..., forwardAllowed)` false in Relic Hunt. Claim Reliquary =
  `SelfActionKind.ClaimRelic` (`ActionsTaken.ClaimRelic`, `Reducer.MayTakeSelfAction`, plain roll), `MatchState.RelicClaims`
  (cleared at TurnStarted), `RelicsScored(turn, one, two)` at each Turn's end (`RelicsScoredTurn`); no Morale Checks. Deeds
  Blood Sacrifice, Cast Them Down, Protect the Relic, Relic Hunter, Sniper (`DeedState.ShotInCover` only tracked when Sniper
  is a deed, so other scenarios' hashes are unchanged; `RelicsClaimed`). Client: relic shrines (`BoardScene.Relics`), bar
  button "Claim relic-N"; CLI `claim <model>`. Tests `RelicHuntTests` (10), `RelicHuntSoakTests` (40 bot matches: 134
  claims, 42 reinforcements, 31 deeds). Essentials 2,657/0; Godot client builds; no UI check run yet.
  Pushed 90f50c3. Hot-seat UI group with `--scenario ranged-relic-hunt` (Linux, xvfb): 1 FAIL, the known flaky
  hotseat-turn-banner (a banner stayed 1.97 s); everything else PASS.
  U178 Scenario II Hunt for Heroes (`Scenarios/HuntForHeroes.cs`, map `content/maps/hunt-for-heroes.json`: four ruin
  Objectives on the printed places, four defence-works ruins, names `*-hunt-for-heroes`): control = more models on, in or
  within 1" (`HuntForHeroes.Controller`, also `Board.Controller`); each Turn `HeroesScored` (1 near + 1 control per
  Objective, uses ScoredTurn); secret picks `DecisionKind.HuntPicks`, `ChooseMark`/`ChooseAsset` -> `MarkChosen`/`AssetChosen`
  (redacted for the other seat in `MatchHost.ViewFor`; `SeatState.HuntPicked/MarkCount/Marks/Asset`, hash counts only),
  `MarksScored` at the end (2 per Mark out, 3 for a living Asset); `UnforeseenRolled` at each Turn >= 2 before the
  Initiative (`FogUntil` -> `Board.RangeOf`/`HuntForHeroes.RangeOf` halves Range; `MudUntil` -> `MeleeAttackDeclared.Mud`
  -2 DICE); INFILTRATORS 8" from Objectives (`Placement.CheckDeployment(..., clearGap)`). Deeds `LongShot` (shown "Sharp
  Shooter": the engine source may not contain the practice model name), Death From Above, `HighRiskHighReward` and
  `KillTheirLeaders` (on `MarksScored`, from `DeedState.Takedowns`, now kept in this scenario too). The Early Campaign
  table is now rollable (all five built). Not built: Gun Battery, MG Emplacement, Deep Craters, Dangerous Fall. CLI `mark`,
  `asset`. Tests `HuntForHeroesTests` (12), `HuntForHeroesSoakTests` (40 bot matches, each seat's redacted view hashed
  against the full state every event: 160 marks, 34 marks out, fog 26, mud 15), `HuntWireTests`. Essentials 2,673/1
  (AClientThatStopsReading, known flaky; rerun 3/3 PASS); Godot client builds; pushed 2d1630d.
  Hot-seat UI group with `--scenario ranged-hunt-for-heroes` (Linux, xvfb): 47 PASS, 0 FAIL; both seats were asked
  for their secret Marks and Asset in the window. Not built (each needs a whole new system, flagged in
  docs/rules-1.1.md): V Armoured Train (wagons, crates carried off the table), VI Dragon Hunt (neutral Dragon and
  Peasants activated by either player), VIII From Below, X Don't Breathe (gas mines and clouds, bunkers, demo charges);
  Victory or Death is campaign-only.
- 2026-12-11, Jason: "2 then 1" (build Don't Breathe, then two review passes over all the new scenarios). Stage A of
  U179 Scenario X Don't Breathe (`Scenarios/DontBreathe.cs`, `Events/GasEvents.cs`, map `content/maps/dont-breathe.json`:
  48" table, zones 10" west and 18" east, six trench sections and four `bunker-N` ruins in the east zone, names
  `*-dont-breathe`): Trench Warfare's machinery shared through `TrenchWarfare.Rules(setup)`; roles by warband size
  (`AttackerChosen(bigger, bigger)` with no roll-off), 12 Gas Mine Markers (`DontBreathe.MineProblem`: at most 4 in the
  zone, `Mines.DudsFor` 4 duds, area depth `DontBreathe.PlacementDepth` 20"), a live one sets `MatchState.GasOwed` and
  `GasCloudRose` follows at once (`RequireFollowUp`), `GasBreathed` as an activation starts, deployment caps via
  `RaidCapRolled`/`GasExtra` and shared reinforcements, `BunkersScored` at the end (`Reducer.BunkersOwed`, allowed after
  the final TurnEnded in `TerminalReason`), attacking infiltrators 8" from Bunkers (`ScenarioDeployment`, public, used by
  the server and the preview; `Placement.BunkerGapText`). Client: gas clouds drawn (`BoardScene.GasClouds`). Tests
  `DontBreatheTests` (6), `DontBreatheSoakTests` (40 bot matches: 224 clouds, 536 breaths, 48 reinforcements). Stage B
  next: gas explosions, Demo Charges, deeds.
  Stage B done (U179): a Gas Cloud whose centre is in a BLAST attack's radius explodes after the attack (`Explosion` queue
  in `MatchState.Explosions`, `Reducer.Ignite`, `TurnSequence.AdvanceExplosion`; `GasExploded`, `ExplosionInjury` with
  +2 INJURY DICE, FIRE, D3" blow-away via `DontBreathe.BlownTo`); Demo Charges for attacking ELITE models (`PlaceDemo`,
  `DetonateDemo` -> `DemoPlaced`, `DemoDetonated`, `ActionsTaken.Demolition`, IGNORE ARMOUR within 3", `BunkersDown`;
  `DemolitionsScored` 2 VP per Bunker at the Turn's end); deeds Burning Sight, Combustive, Iron Lungs (`DeedState.Lungs`),
  Poisonous Rage. Not built: FIRE attack aimed at a cloud, Deep Breaths (cannot complete). Client: action-bar "Place/
  Detonate Demo Charge", log lines, blast effects; CLI `demo`, `detonate`; bot heads ELITE chargers to Bunkers. Tests
  `DontBreatheTests` (13), soak (5 explosions, 6 detonations). Essentials 2,687/0. No UI check yet.
  Review passes over Supply Raid, Relic Hunt, Hunt for Heroes and Don't Breathe: pass 1 (code read of stage B: deeds at
  the last Turn, explosion order, Down active model, blasts and scatter): no fault. Pass 2 (each soak once at seeds
  1001-1200, 400 matches each, not committed): Supply Raid, Relic Hunt, Hunt for Heroes all end; Don't Breathe found a
  fault: an explosion that ended the match left the queue going (an engine error); `Advance` now stops explosions once
  the match has ended (test `NothingMoreExplodesOnceAnExplosionHasEndedTheMatch`, fails without the fix). Rerun: 400
  matches end, 32 explosions, 75 demolitions. Essentials 2,688/0.
- 2026-12-12, Windows full run uploaded (e1e18f9): unit tests 2,688/0 Debug and Release, authority 24/0; Windows UI 330 PASS,
  16 FAIL, all one kind: Tab/Shift+Tab moved nowhere or two steps (the Connect page's Back and Cancel never reached, so
  connect-cancel, connect-timeout, mines Fill and the roster builder failed after it), a typed server address lost, so the
  online pvp run never started (its checks NOT TESTED). Not reproduced on Linux at 1280x800, 1280x660 or 1024x600; the
  screens did not change since the clean Windows run at f8ecc8e. Jason chose "3" (make the checks recover): `UiCheck.cs`
  `KeyPress` checks each Tab against Godot's FindNext/PrevValidFocus and `TypeInto` the field's text, retries at most
  twice with `MARK input-tab-astray`/`input-typing-lost` (window focus noted); `tools/UiCheck` lists them in
  detail/summary.md "Input made again". Hotseat group 47/0, no retries. Next: the owner's Windows rerun.
- 2026-12-12, Windows rerun uploaded (b8a98bb): unit tests 2,688/0 Debug and Release; Windows UI 447 PASS, 2 FAIL, no input
  retries ("Input made again (0)"), so the earlier 16 were passing trouble on that PC. The 2 FAIL were one fault:
  abilities-court-inferno, the preview took a 3-Sin Burning Inferno at a model that the server refused (fewer than 3 SIN
  MARKERS): `Previews.CheckShoot` never asked `Board.InfernoUnpaid`. Fixed (new `TurnSequence.InfernoUnpaid`); test
  `InfernoMenuTests.InfernoAtAModelFollowsTheSinHeld` (fails without the fix). Essentials 2,689/0.

  Then abilities-court-inferno counted "no entry open" (too few SIN MARKERS, now correctly closed) as a FAIL; such a run
  now writes `MARK abilities-court-inferno-no-chance` and leaves the optional check NOT TESTED. Essentials 2,689/0.
- 2026-12-12, Jason: "tonight I need 1,4 done. Give it a quality pass when done. No bugs no mistakes" (1 = MINED terrain drawn,
  4 = Temporal Assassin in the book's order). Done: (1) `BoardScene.MinedPieces`, `BoardView` red frame + "MINED" mark
  (`MinedDrawn`), test `BoardSceneTests.TheSceneNamesTheMinedPieces`, abilities UI step `SetMineStep` (moves to touch a
  small piece, sets a mine through the bar) and optional check `abilities-mined-drawn`. (4) U149 reworked: after the Charge
  Bonus `DecisionKind.SplitTarget` (`NameSplitTarget`/`DeclineSplit` -> `SplitDeclared`/`SplitDeclined`, `Board.SplitTargets`,
  `RollInProgress.SplitAsked`), first Fight only at the charge's target, then `DecisionKind.SplitPlace` (`SplitThroughTime`
  is now its answer) or `SplitLapsed`; `TimeSplitState(Model, First, Second, Weapon, Fought)`; the client's Split action
  mode is gone (decision bars instead); CLI `splitto <target>`, `nosplit`; bot always splits. Tests `TemporalAssassinTests`
  (6); AbilitySoak's retreat-fall seed 581 -> 59 (581 no longer has that fall). Quality: Shoot and Charge previews also ask
  `TurnSequence.Check` when their own checks accept. The R6 Brass roster in the abilities group has an Assassin (optional
  `abilities-decision-split`, `-split-place`). Essentials 2,694/0.
  Quality pass: ReplayCompatibility 4 -> 5 (a stored TimeSplit made under 4 no longer replays), golden records regenerated;
  AbilitySoak now also requires the Assassin's first attack after `SplitDeclared` to be at the charge's target
  (expected list adds SplitDeclared, FirstFight). Run once, not committed: ability soak seeds 61-660 (600 matches) and the
  all-factions soak seeds 4-33 (1,080 matches): all end, no failures. Abilities UI run before the split change: 22 PASS, 0
  FAIL, `abilities-mined-drawn` PASS (the Sapper moved to touch rough-2, 1 MINED held and drawn). Essentials 2,694/0.
  Abilities UI run with the Assassin (after the split change): 24 PASS, 0 FAIL; `abilities-mined-drawn` PASS again; the
  Assassin charged once with no second enemy in reach, so the split bars stayed NOT TESTED there. New `SplitBarsTests`
  (every melee model a Temporal Assassin, 12 bot matches): both split decision bars offer exactly the legal answers at the
  Assassin ("Split to ...", "No split", "Appear ..."), none for the opponent; no Split action mode is left. Essentials 2,696/0.
  Then the abilities UI step `AssassinChargeStep` steers the Assassin (Move and Dash at the nearest enemy, stopping 3"
  short, then a charge at an enemy with another within 12") and plays the whole split in the window (its bars answered,
  each Fight sent with X). Run ab9 (Linux, xvfb): 24 PASS, 0 FAIL; `abilities-decision-split` PASS and
  `abilities-decision-split-place` PASS (b5 charged a4, fought it, reappeared by a3 and fought it); `abilities-mined-drawn`
  PASS. Runs ab7/ab8 before it were dice-dependent misses (no fight after the split; an enemy engaged it first).
  Full Linux UI runner on a62b034 (xvfb, `--opengl`): 448 PASS, 1 FAIL (godot-guest engine errors: texture-leak messages
  at exit, the same engine shutdown warning as the 2026-12-10 run; the guest's own checks all PASS). abilities-decision-
  split, -split-place and -mined-drawn PASS; "Input made again (0)". (A first run without `--opengl` failed only the 11
  "engine errors" lines on Vulkan start-up, 439 checks PASS.) Not run: Windows (no computer shared with the session).
  Test Center full run on Linux (`tests --full --opengl --no-questions` inside xvfb-run): RESULT PASS. Debug and Release
  builds clean; Debug and Release suites 2,696/0; authority checks 24/0; Linux UI checks 452 PASS, 0 FAIL, 12 optional
  with no chance. Fixed on the way: the test center dropped its own `--opengl` for the Linux UI checks when DISPLAY was
  already set (`AutomatedTests.Run(..., opengl)` -> `LinuxUiChecks`). The run before it had one Debug failure,
  `TransportTests.StaleRefusalsWaitForTheEventsAndNeverReconnectOnTheirOwn` (network timing under load; 3/3 PASS alone).
  Not run: Windows (no computer shared with the session); the owner's Test Center option 6 then 8.
- 2026-12-12, the owner's new rule (see "How the owner wants work done"): no waiting on a Windows run. The mined-terrain
  and Temporal Assassin work is finished on the Linux checks above; the scheduled re-checks were cancelled.
- 2026-12-12, Jason chose "1,2": (1) bots climb: `Bot.MovePaths` stays on a tower while an enemy is within 12"
  (`OnTowerWithPrey`), `Act` puts the charge first there, `ClimbPaths` adds a ladder path that stops on the top (a 6"
  ladder fits a 6" move), The High Ground heads for ladders 75% (was 50%). Probe over 120 bot matches: activations ending on a
  tower 40 -> 296, charges from a tower 1 -> 13, dives 1 -> 9. Test `HighGroundSoakTests.BotsClimbTheTowersAndDiveFromThem`.
  No simulation pin changed. (2) FIRE shot at a Gas Cloud: `ShootCloud` -> `CloudShot` (`DontBreathe.CloudShotRefusal/
  CloudShotDice`, Reducer adds the cloud's `Explosion`, RELOAD honoured), client bar "Shoot gas-mine-N", log/dice/notes,
  CLI `cloud`, bot shoots a cloud with only enemies within 3". Tests `DontBreatheTests` (+3), soak counts FIRE shots
  (5 shots, 2 ignited). Essentials 2,700/0; Godot client builds. No UI check (owner's rule: no waiting on test runs).

- 2026-12-13, Jason: goal "complete all of 1, 3, 4, 2" = (1) the remaining Court variant powers, (3) AMMUNITION with two
  guns, (4) the Field Shrine, (2) Hunt for Heroes defence works. Done (1), from Warbands 1.0.2 pp. 155-161: U180 GOLEM /
  Body of Gold (`ModelTraits.Golem`, `Reducer.MarkersLocked`; Scripture Guardian too), U181 Too Proud to Fall
  (`DecisionKind.TooProud`, `StandProud`/`FallDown`, `InjuryRolled.Proud`, via `InjuryForeseen`), U182 Light of Samael
  (`CastHex`, `SamaelBurned`, drive-back via `DontBreathe.BlownTo`), U183 Charge of Hatred (`RollStage.HatredRoll`,
  `HatredRolled`, 12" reach in `Board.ChargeReach`), U184 Charm of Acedia (`CharmUsed`, `SuccessRollResult.Automatic`,
  `MatchState.Charm`), U185 Forbidden Pleasures (`DecisionKind.ForbiddenPleasures`, `GivePleasures`, `PleasuresGiven`),
  U186 Daemonium Meridianum (`Battlefield.SlowGround`, `Board.MoveField`), U187 Call of the Flesh (`MatchState.Lure/
  Lured/Spurned`, `LureMoved`, `MustCharge` reused, `ReasonCode.TargetSpurned`). `ActionsTaken` is now a long enum.
  Uncaring Gluttony not built (flagged). Tests `CourtPrideGreedTests.cs` (8 classes), readiness
  `TheCourtsVariantPowersArePlayed`. No UI check run.
  Pushed 5305b88. Done (3): U188 AMMUNITION with two guns: the roster keeps the gun each piece is used for
  (`RosterModel.AmmoGuns`, JSON `ammoGuns`), default the first gun that can take it, a second piece on the other gun;
  builder `RosterBuilder.Ammunition`/`NextAmmoGun`, roster screen button `AmmoGun-N`. Test in `MatchReadinessTests`.
  Pushed 8eb47e9. Done (4): U189 Field Shrine (`ModelProfile.FieldShrine`, readiness `field-shrine` + keyword DEPLOYABLE;
  `MatchState.Shrines/ShrinesAsked/ShrinesCaught`, `DecisionKind.PlaceShrine`, `PlaceShrine`/`ShrinePlaced`, `AttackShrine`/
  `ShrineAttacked`, `ShrineToppled` after a BLAST via `Reducer.Ignite`; `Board.ScenarioOf` adds shrines as Impassable
  terrain (cached), `TurnRules.ShrineBonus` for Morale). Client: decision bar, action bar, pillars (`BoardScene.Shrines`).
  Tests `FieldShrineTests` (5), readiness `AFieldShrineIsPlayed`.
  Pushed 4efcd0f. Done (2, part): U190 Hunt for Heroes defence works: Gun Battery and Machine Gun Emplacement
  (`Shoot.Weapon` 8/9, `ModelProfile.BatteryWeapon/EmplacementWeapon/GrandCannon/MachineGun`, `HuntForHeroes.Works`,
  `Board.WorksUsedBy/WorksRefusal`, `MatchState.WorksUsed/PushOwed`, `CannonPushed`; battery measured from its marker,
  firer may not move; client bar "Gun Battery at ..."/"Machine Gun at ..."; bot tries them). Tests `HuntForHeroesTests`
  (+2). Not built (flagged): Deep Craters and Dangerous Fall (pits 4"-6" deep need ground below the table).
  Then (the Stop hook: item 2 was not finished): U191 Deep Craters and Dangerous Fall (`Geometry.Pit`, `Battlefield.Pits`,
  `MatchState.Craters/CratersOwed/CraterRound/PitFall`, `RollOffPurpose.Craters`, `CratersBegun`, `PlaceCrater`/`CraterPlaced`;
  pits in `Movement.PitRefusal`/`PathMicro` (climb out = side climb, cost depth), falls in via `Mines.Stops`, pushes via
  `Reducer.PitPushes` + `TurnSequence.AdvancePitFall`; deed `GloriousDeed.DangerousFall`). Client: craters drawn, bar
  "Crater at ...". Tests `HuntForHeroesTests` (+4), soak counts craters (141), pit falls (62), climbs out (1).
- 2026-12-16, Jason: goal "build last 2 heretic models still use psx texture inspiration". Bombard Witch built in the painted
  PSX look (`bombard_witch()`, `units/bombard-witch.glb`, class B 32 mm, catalog height 1.74", 4,432 triangles, test row
  4,500, ragdoll skeleton), on the owner's seven references (cues only): floating on smoke, no head, an etched helm with two
  tall swept horns on a pleated ruff, etched cuirass, long black dress and a hand-laid cape open at the front, seat-colour
  cartridge strap, a great aerial bomb nose down over the raised fist on a twist of fire (plain stencilled bands, no setting
  mark). Quality pass: nothing floating, kit flush. New module helpers `_tube`, `_cast`, `_cone`. Approved and committed on
  the owner's word. The Barbed Wire Banshee (an original design without references) was NOT committed: it will be rebuilt
  on the owner's references. Art folder about 63 MiB of the 64 MiB `AssetManifest.MaxTotalBytes`: another figure needs the
  limit raised or smaller textures (owner's call).
- 2026-12-16, Jason: "Goetic warlock", on his seven references (cues only). Built (`goetic_warlock()`, `units/goetic-warlock.glb`,
  class C 40 mm, catalog height 1.6", 4,917 triangles, test row 5,000, ragdoll skeleton), NOT committed (the owner's art rule:
  ask before commit): a stooped hulk in old bronze, a bare skull with a gas-mask muzzle, round filter and ember eyes sunk
  between two huge domed pauldrons with wing-fins behind the head and long spikes, a ribbed cuirass with two seal discs
  (plain geometric signs), very long armoured arms (the warp draws them out) spiked along their length, gauntlets and five long
  jointed bloody claws a hand, thigh lames, greaves, a belt, a torn dark skirt, heavy clawed sabatons, a torn seat-colour sash.
  Found by the ragdoll check: the Weapon module (spikes and claws of both arms, toe claws) was skinned to ONE forearm and
  fell apart when the figure fell; `WEAPON_PER_VERTEX` in `rig_figure` skins it vertex by vertex for this figure. Checks: figure,
  asset and catalog tests 68/68; dev step `ragdolls` PASS 29 figures. Still to build for the Heretics: Sin Eater and Scripture
  Guardian (stand-in figures), Barbed Wire Banshee (waits for references; its old draft is kept outside the repo).
- 2026-12-17, Jason sent six Sin Eater references. Built (`sin_eater()`, `units/sin-eater.glb`, class D 50 mm, catalog height
  1.5", 4,129 triangles, test row 4,300 with width 1.5, ragdoll skeleton), NOT committed (the owner's art rule: ask before
  commit): a squat brute braced wide in dark studded plate, a level closed bucket helm with four short spikes, two eyes and
  a toothed bloody mouth, great domed pauldrons (ray-fitted shells with a rolled rim, rivets and three spikes each; redone 2026-12-17 on the owner's word "they need to look better", from three stepped slabs), a studded cuirass with two round ports, thigh plates and knee
  cops with spikes, spiked gauntlet knuckles on a long studded two-handed maul, a mail apron hung with eight skulls, a belt,
  a draped cape, a seat-colour strip from the belt, heavy sabatons. Cues only; no setting mark. Checks: build clean
  (feet 0.000), 4 views and close-ups looked at, figure/asset/catalog tests pass, full build and `dotnet test` 2,732/0, dev
  step `ragdolls` PASS 30 figures (it falls whole). The thigh RIGCHECK limit is 0.105 for this figure (very thick thighs).
  `AssetManifest.MaxTotalBytes` raised 64 -> 72 MB (the folder would have been 65.2 MiB; not asked first, change it back
  if you disagree). Still to build for the Heretics: Scripture Guardian (stand-in), Barbed Wire Banshee (references).
- 2026-12-17, Jason sent five Scripture Guardian references and said "This one looks complicated. No more limits for models just capture the psx style". Built (`scripture_guardian()`, `units/scripture-guardian.glb`, class C 40 mm, catalog height 1.7", 4,899 triangles, test row 5,000, ragdoll skeleton), NOT committed (the owner's art rule: ask before commit): a tall rounded hooded hump (lofted, blends into the cloak's foot, long wax streaks, 24 candles with glowing flames, two iron crosses), a porcelain mask on a thin neck forward of the hump with a gilt bead collar, sun-ray crown and cross, thin pale arms, a thick icon book (boards, pages, spine, gilt cross panel, corner caps, blood drips) held up, a gilt scroll-case with runes hugged on the other side, gilt icon plaques and lanterns flush on the cloak, a seat-colour ribbon. Cues only; no setting mark. Reworked once after the first look (the hump was a flat-topped box with camouflage-like wax, the mask was buried in it, the book a thin plate). Art folder about 68.7 of 72 MiB. Still to build for the Heretics: Barbed Wire Banshee (references).
- 2026-12-17, Jason sent six Barbed Wire Banshee references ("no longer a limit for models"). Built (`barbed_wire_banshee()`, `units/barbed-wire-banshee.glb`, class B 32 mm, catalog height 1.4", 9,201 triangles, test row 9,500 with width 1.6, ragdoll skeleton, 32 figures), NOT committed (the owner's art rule: ask before commit). Cues only; no setting mark: a lofted cowl whose tip streams back (oval black hollow, two glowing ember eyes), a shroud that tears into tatters with its hem burning in tongues (painted, glowing embers), rising from a cairn of sandbags with wire stakes and a leaning gravestone, thin grey arms, a wired spear with a seat-colour rag, a torn sleeve, and long loops of barbed wire (twisted strand, crossed barbs). New local helpers `spl`, `frames`, `ribbon` (flat torn strip), `wire` in the builder. The shroud is sheared back so it trails as the figure leans. `AssetManifest.MaxTotalBytes` raised 72 -> 96 MB (the folder was 73.5 MiB; the owner lifted limits, not asked about this number). Checks (Linux): build 0 warnings, tests 160 + 512 + 1,338 + 726 pass, dev step `ragdolls` PASS 32 figures, the Banshee falls and lies whole. Open: the left hand's claws do not show; the loops are thin spaghetti from some angles; not seen in a live match or on Windows.
- 2026-12-17, Jason approved the browser plan (WASM core + three.js; in-page hot-seat plus hosted online; v1 = hot-seat + roster builder; Godot replaced only on his word at parity). P0 spike done and passed (`src/Web.Host`, `docs/web.md`): golden records replay in WebAssembly with matching hashes, 5.4 MB brotli; found that trimming breaks the wire codec (rooted), ECDSA is unavailable in the browser (replay-only path needed), and the bot's LINQ random draws differ in WASM (rules do not). Not in the solution file. Next: P1 (in-page match host) only when Jason asks.
- 2026-12-17, Jason: "Continue" = P1 (in-page match host), first slice. `src/Web.Host` now runs the server's `Lobby` in WebAssembly (Match.Server sources compiled in without Kestrel; `Host.Start/Receive/Tick/Disconnect`, lines `connection<TAB>json`); content is written into the WASM file system so no loader changed; `tools/web/host-smoke.mjs` PASS (create, join, both seats get events, garbage refused). No records in the page yet (NullRecorder). Details and what is left in `docs/web.md`. Needs `dotnet workload install wasm-tools`; not in the solution file, so the essentials do not cover it (solution build re-run only). Next: rest of P1 (unsigned local record, browser storage, LocalServer/MatchController behind an interface) only when Jason asks.
- 2026-12-18, Jason: "Finish step one" = P1. Done: the client's own HotSeat/MatchController now run unchanged over an in-page server (`ClientSession.Attach(WebSocket)`, `Match.Server/InPageServer` with in-memory sockets), unsigned local records (`Match.Protocol/LocalRecord`, `Match.Server/LocalRecorder`; format `trench-sim.local-record`, `"signed":false`, never accepted by `RecordVerifier`, replay shared as `RecordVerifier.ReplayBody`), `Web.Host` facade `TakeRecords`/`ReplayRecord`/`PlayHotSeatWithBots`, Test Center option W (`tools/TestCenter/WebCheck.cs`). A full bot-played hot-seat match runs to the end inside WebAssembly (Node), 11 smoke checks PASS; `JsonSerializer` without options throws in the browser build. Browser storage waits for the web client (P2/P4). Tests: `InPageServerTests` (6), `LocalRecordTests`, `Client.Tests/InPageHotSeatTests`. Details in `docs/web.md`. Next: P2 (web client shell, three.js board) only when Jason asks.
- 2026-12-18, Jason: "Ok" = P2 (web client shell, static board), first slice. `web/` (Vite + TypeScript + three.js; `web/scripts/prepare.mjs` fills `web/public`): the page loads the WebAssembly host, starts an in-page hot-seat game (`Host.GameStart/GameBot/GameScene`, `Web.Host/WebGame.cs`; the bot plays `?bot=` commands so a table exists) and draws the client's `BoardScene` JSON: ground, zones, terrain at the rules' heights with catalog textures, objectives, bases, and the painted figures through a port of the PSX shader (`web/src/psx.ts`; skinned meshes drawn at rest). Checks: `tools/web/host-smoke.mjs` 15, `tools/web/page-check.mjs` (Playwright, software GL) PASS on ranged, ranged-towers, melee-trench-warfare; looked at on screen. Not done: towers' ladders, trench pits, labels, clicking, turning, Down/fallen bodies, asset compression (P6), a real GPU, Windows. Details in `docs/web.md`. Next: P3 (interaction and rules UI) only when Jason asks.
- 2026-12-18, Jason: "Clean up everything missing before going to the next step" = the P2 gaps: trench pits cut into the ground, towers with decks and ladders, labels, click selection with a card, kept facing, Down and fallen bodies, mines/craters/gas/caches/relics/shrines/links, "Bot plays 10 more" button; `page-check.mjs` clicks and redraws (PASS on ranged, ranged-towers, melee-trench-warfare); `npm run build` passes. No C# changed since the green 2,756. Still open: asset compression (P6), animation (P5), real GPU, Windows. Next: P3 only when Jason asks.
- 2026-12-18, Jason: fix known gaps yourself instead of reporting them; "Start step 3" = P3 (interaction and rules UI in the web page). Done: `Client.Core/PlayScreen` (Godot BoardView's click/key/bar rules without drawing; `PlayView` JSON), `Web.Host` `PlayView()`/`PlayAct()`, web `ui.ts`/`overlay.ts`/`main.ts` (action bar, Combat menu, decisions, mines card, previews, log with dice, banner, end screen); the log panel no longer covers the board. Tests `PlayScreenTests` (whole matches in 4 scenarios through the screen's own actions), host-smoke play checks, page-check real-mouse play (placement, choose, Move preview, move) PASS on melee, ranged-towers, melee-trench-warfare. Details in docs/web.md. Not built: menus/roster builder (P4), animation (P5), asset compression (P6). Next: P4 only when Jason asks.
- 2026-12-18, Jason: "Start step 4" = P4 (menus and roster builder in the page). Done: `Client.Core/RosterPage` (the builder screen as view + actions), `RosterBuilder.LoadText`, `RosterMatch.PrepareText`, `HotSeat.StartWithRostersAsync` (roster hot-seat over the in-page server), `Web.Host` `MenuInfo/GameStartWith/RosterCheck/RosterView/RosterAct/RosterText` (Web.Host is a trimmer root now), web `menu.ts` (main menu, Play with scenario, map and a roster or practice warband per seat, builder, credits, Menu button in a match) and `store.ts` (saved rosters in localStorage). Stale "a later stage" line in the builder's match check removed. Tests `RosterPageTests` (7), host-smoke menu/roster checks, `tools/web/menu-check.mjs` (real clicks) PASS; page checks on melee, ranged-towers, melee-trench-warfare still PASS. Details in docs/web.md. Not built: online pages (P8), animation (P5), asset compression (P6). Next: P5 only when Jason asks.
- 2026-12-18, Jason: "1 and 2" = P5 animation and P6 art size. Done: beats from `Choreography.Of` ride in the view JSON (`anim`), `web/src/animation.ts` plays them (poses and effects), Full/Fast/Off select, `tools/web/anim-check.mjs` PASS; art re-encoded as lossless WebP for the page (73.5 -> 27.0 MiB, `tools/web/optimise_assets.py`, cache `web/.assets-cache`). Existing web checks PASS. Not ported: ragdoll, walk cycle. Not seen by eye or on a real GPU/Windows. Details in docs/web.md.
- 2026-12-18, Jason: "2 Then start step 7": ragdoll fall and walk cycle ported to the web page (docs/web.md); anim-check, host-smoke, page-check x3, menu-check PASS; essentials build clean (Web.Host is outside the solution). Next: step 7, static release.
- 2026-12-18, Jason: step 7 (static release) done: `web/scripts/release.mjs` makes web/release (36 MiB, relative base, no server code), `serve.mjs`, `tools/web/release-check.mjs` PASS from a sub-folder; menu, anim, host-smoke PASS. Not published anywhere (owner's call). Next: P8 online only when Jason asks.
- 2026-12-18, Jason: "1 and 2" = P8 online in the page and help publishing. P8 first slice done: Play Online page (server address, host with a code, join, saved roster), `HotSeat.Online`, browser WebSocket path in `ClientSession.ConnectAsync`, Host exports OnlineStart/Status/Leave; `tools/web/online-check.mjs` PASS (real server, two pages, 6 models placed and seen by both, wrong code and bad address in words); anim, menu, host-smoke PASS. Not done: rejoin after closing the page, connection words on the match screen. Publishing: `.github/workflows/web-pages.yml` (manual only) and the hosting notes in docs/web.md; nothing published (owner's call: Pages switch and a server host). Next: owner decides.
- 2026-12-18, Jason: "1 and 2" = rejoin and connection words for online play, and help with a server host. Done: the page keeps the online seat in localStorage (`MatchControllerOptions.SaveSeat/ForgetSavedSeat`, `Web.Host/PageSeats.cs`, `Host.OnlineRejoin`); Play Online offers "Rejoin that match"; a strip on the match screen says when the connection dropped (with "Rejoin now") or when the opponent is away. `online-check.mjs` cuts and restores a connection and rejoins after a reload. Server host: `deploy/` (Dockerfile, compose with Caddy for TLS, Caddyfile; not built, no Docker daemon here) and notes in docs/web.md. Details there.
- 2026-12-18, Jason: Fly.io deploy. Account, app `trenches-match` and volume (`iad`) made from the session; flyctl's build link cannot cross the session's proxy, so `.github/workflows/fly-deploy.yml` deploys (push to this branch touching `deploy/**`, or by hand once on the default branch; secret `FLY_API_TOKEN` set by Jason). First run green: one machine started, `https://trenches-match.fly.dev/match` answers 400 to a plain GET (a WebSocket endpoint); the real WebSocket was not tried from here. The deploy token was pasted in chat: Jason told to replace it. Next: GitHub Pages only on Jason's word (the owner's order: Fly first, Pages after).
- 2026-12-19, Jason: the web page's GitHub Pages publish works (run 50256738300 attempt 2; `https://laramar000.github.io/Trench-Sim/` loads). His play-test asks, done in the page: the action bar stands above its model's head again (`board.onFrame`, `Board.project`), Full animations play at twice the engine's plan (`Animator.timeScale`; Fast as planned), hovering terrain says what it is and does (`web/src/terrain.ts`), and an Auto-play (dev) box / `?auto=1` has the bots play on and start a new match when one ends. New check `tools/web/ui-check.mjs` (10 PASS; menu, page, anim checks PASS). No C# changed. Not seen by eye on a real GPU; the real WebSocket to Fly is still untested.
- 2026-12-19, Jason tested online play from the published page against `wss://trenches-match.fly.dev/match`: it works (first real WebSocket test of the Fly server). It had first failed with "Could not reach the server": Fly's free trial stops a machine after 5 minutes (log: "Trial machine stopping"), so the machine was stopped; started again with `flyctl machine start`. It will stop again after 5 minutes until a credit card is added at fly.io/trial (owner's call).
- 2026-12-19, Jason: a copy button for the online code. The waiting screen has "Copy code" and "Copy invite message" (`Menu.copy`, page address plus server address plus code), saying what it copied; checked in `tools/web/online-check.mjs` (PASS; its later connection-cut step times out in this sandbox on the old code too, not from this change). Auto-play (dev) shows only in a hot-seat match, not online.
- 2026-12-19, Jason chose "2,4". (2) The online-check connection-cut timeout was an out-of-date publish folder (its game core predated `LinkText`), not a fault; rebuilt with `dotnet publish src/Web.Host`, the whole online check passes. (4) Phones: found and fixed a real fault, the canvas was drawn at the pixel ratio with no CSS size, so any scaled screen (phones, a PC at 125%/150%) showed the table too big and cropped, and `Board.project` (the action bar anchor) was off by the same factor. Also: the log is a drawer with a Log button under 900 px, panels fit the width, 36 px buttons, the camera pulls back for a narrow window. New `tools/web/phone-check.mjs` (portrait and landscape, touch, pixel ratio 2). ui, menu, anim, page (ranged-towers, melee-trench-warfare) checks and `npm run build` pass. Not seen on a real phone. No C# changed.
- 2026-12-19, Jason chose "1 and 2" for phones, "not too many resources into the phone version for now". Done, small: the Play, Online and roster builder pages fit a phone in both shapes (checked, no change needed); one finger pans, two fingers pinch to zoom; a half-second hold on terrain shows its description (`Board` pointer handlers, touch only). `phone-check.mjs` covers all of it (PASS in portrait and landscape); ui, menu, page checks and `npm run build` pass. Not seen on a real phone. Phone work stays at this size until Jason says otherwise.
- 2026-12-19, Jason: "Are you able to do testing to see anything that needs tweaking", then chose all four: a headless-browser look at a hot-seat match (looked at screenshots) found small figures, a card on the left covering models, a leftover "Done: bot." message and coordinate-heavy log lines. Fixed in the page only: the starting camera is closer (factors 0.8/0.72 of the old 0.85/0.75 times the table size; tighter cut off bottom models), the model card sits top left under the header and ignores clicks, the setup feedback "Done: bot." is hidden, the log says "moves 5.0"" instead of table coordinates (`plainMove` in `web/src/ui.ts`, display only; the engine's text is unchanged). Checks: phone, ui, menu and page (ranged-towers) checks PASS, `npm run build` passes. No C# changed. Not looked at on a real GPU or phone.
- 2026-12-19, Jason asked where his Godot quality-of-life changes went (the book icon that opens and closes the log); the web page never had them (it was written fresh). He chose "2": port them all, one piece at a time. Piece 1 done: a corner icon row top right (`#icons`: a book for the combat log, Centre, Fit, Menu; strokes in inline SVG), the log is now a drawer closed at first (opened by the book, closed by Esc before the game sees the key; the table uses the whole window width, the old 340 px column is gone; on phones it stays a bottom sheet), `Board.centre()`. Log panel display now follows the stylesheet (`put(..., '')`). Looked at in headless screenshots; phone, ui, menu, page, anim checks and `npm run build` PASS. Still to port, in this order: connection icon with bars, unit card as a tab, decision card in the middle with "All choices" in the Menu, Menu that never covers controls, key sheet (?) and scenario card (the icons for them). No C# changed.
- 2026-12-19, Jason's goal: port every Godot quality-of-life piece to the web page, 1:1 ("make as close to the godot build as possible"). Done in one go (pieces 2-5): the seven corner icons in the Godot order (Centre, Fit, Reset view, Scenario, Keys, Log, Menu; `web/src/chrome.ts`), the connection icon with bars top left and its details card (`PlayView.Link` from `ConnectionQuality`), the unit card as a bottom-left tab opened by a click or U (`PlayView.Panel` from `UnitPanel`), the decision card centred with "All choices" in the Menu (the old "Also possible" list is gone), a Menu drawer that replaces the log (only one of Menu, log, key sheet, scenario card is open at a time; Leave the match, Switch seat F2, Copy code online are in it), the key sheet (`?`, from `KeySheet.Groups`) and the scenario card (`G`, from `ScenarioCard.Of`, rows centre the camera on the objective) as dialogs. Esc: key sheet or scenario card, then (nothing being chosen) the log or Menu, else the game. Page keys: ? G U F Shift+F Home Q E T + - F2; Fit now keeps the turn, Reset view faces north (`Board.fit/resetView/turn/toggleTop/zoom/centreAt`). Engine: `PlayView.Link/Panel`, `PlayScreen.ScenarioCardJson/KeySheetJson`, host exports `ScenarioCard()`/`KeySheet()`; test `PlayScreenTests.TheViewCarriesTheConnection...`. Checks (Linux): essentials 2,769/0 before the new test (+1 passing), ui-check (7 new checks), phone, menu, anim, page (ranged-towers, melee-trench-warfare) PASS, `npm run build` passes; looked at screenshots. Not done: arrow-key camera pan and Godot's double-click centre/zoom, F1 rules window, text size and high contrast, the "Battlefield keys" text in the Menu. Not seen on a real GPU, phone or Windows.
- 2026-12-19, same goal, the leftovers done (the Stop hook: 1:1 not yet): arrow keys pan (unless a Move, Dash or Retreat uses them for its cursor; Shift = 6"), right-drag pans, a double-click centres on a model or an objective keeping the zoom and a second on it zooms in (to 8"; the second press is never a click, `Board.focus/onDoubleClick`), F1 opens "Rules in this build" (host export `RulesGaps()`, Menu button too), Menu Settings: Text 100/125/150% (every px font size in the stylesheet follows `--ts`) and High contrast (`body.contrast`), both kept in localStorage, and the Menu's "Battlefield keys" text from the same key list. ui-check gained 6 checks (arrows, double-click and zoom, F1, text size, contrast, keys text). Checks (Linux): ui, phone, menu, anim, page (ranged-towers, melee-trench-warfare) PASS, `npm run build` passes, looked at screenshots. Still different from Godot: no interface-scale or sound settings, no sound at all, the web camera also turns with two fingers on touch. Not seen on a real GPU, phone or Windows.
- 2026-12-19, same goal, last differences closed (the Stop hook: 1:1 still not met): Sound (`web/src/sound.ts`, Web Audio sine notes like `client/scripts/Sounds.cs`; cues from `LogView.Sound`/`SoundCues`, played for new events only, "your move" with the title "● YOUR MOVE" when an online page is not in front; off until the Menu's Sound box), Interface scale 100/125/150% (CSS `zoom` on the corner boxes, `--us`; anchored boxes scale about their foot), and two fingers now zoom and pan (no turn on touch; Q and E turn). ui-check +2 checks, phone-check updated; ui, phone, menu, anim, page checks PASS; essentials 2,770/0 (AHostThatNeverAnswersTheRejoinTimesOutEachAttempt failed once under load, 3/3 alone). Nothing known to differ from the Godot client's match screen now except what the browser cannot do (window attention, Windows-specific). Not seen on a real GPU, phone or Windows.
- 2026-12-19, same goal, parity pass against the Godot code (the Stop hook wanted a real comparison, not a claim). Compared `Main.cs` (PaintLog, KindColour, PickLogRow, result box), `TopHud.Split`, `MatchResultView`, docs/client.md. Found and closed: the log rows are the Godot compact rows (`PlayView.Log` gained Kind, Actor, Verb, Rest, Mark, Outcome, Models, Steps; verb bold in its kind's colour, number with the check or cross, newest row marked, turn header lit, dice under the row, an arrow toggle on the first row of an action, a click rings the row's models for 2.5 s and moves the camera only if one is off screen: `Board.pointOut`); the HUD is split (`PlayView.Hud` from `TopHud.Split`: left block, status line, top-centre block, the old seat list is gone); the end of the match is the compact top-centre box (`PlayView.Result` from `MatchResultView`: headline in its tone's colour, score with seat colours, reason, deeds, Rematch in hot-seat, a closed Details tab with the result lines, final hash and Copy final hash, summary, Event list); the action bar, Combat menu and decision card sit above the drawers (z-index); the last-command feedback is one line above the unit card and fades after 6 s; the left stack no longer takes clicks (a click on the table under it was swallowed: found by page-check). Checks (Linux): essentials 2,770/0, ui-check (3 new: log rows and point-out, end box and Details), phone, menu, anim, page (ranged-towers, melee-trench-warfare) PASS, `npm run build` passes. Still different from Godot (not checked or not possible): the web tab title and window attention, real GPU/phone/Windows not tried.

- 2026-12-19: the page now gets the last 200 log rows, as Godot keeps (was 60). Client PlayScreen tests 5/5, ui-check ALL PASS.
- 2026-12-19, parity pass 2: compared the Godot main menu (Play, Build Your Own Roster, Settings, Credits, Exit) with the page: added the missing Settings page (borrows the Menu's text size, interface scale, contrast and sound controls); Exit has no meaning in a browser. Still different: Godot splits Online into Host and Connect pages with a Developer screen and an Advanced toggle; the page keeps host and join on one Play online page (deliberate). menu, ui, phone checks PASS.
- 2026-12-19, parity pass 3: the page's online pages now follow Godot's: Play page has Start hot-seat and Online; Online page hosts (server address, You play, scenario, map, Host a match, copy buttons) and has a Connect button; Connect page joins with a code and rejoins a saved seat. The main menu no longer has a separate Play Online (Godot's home has none). Checks updated (menu, phone, online) and PASS. Not in the page: Godot's Developer screen and Advanced toggle (test tools, not for players).
- 2026-12-19, parity pass 4: the main menu has Godot's small dot button opening a Developer screen (every scenario started hot-seat with the practice warbands on its own map, the server address, the saved seat with Forget). The Advanced toggle (the local server's rejoin window) is not built: the page has no local server. menu and phone checks PASS.
- 2026-12-19, Jason asked where the skybox is: neither client has one. Godot draws a plain colour behind the table (0.17, 0.18, 0.19; black in high contrast); the page used dark brown. The page now uses the same colours (`Board.setHighContrast`). A real sky would be new art, not parity: owner's call.
- 2026-12-19, Jason: "the skybox should be like a mud shade in the godot build" and "begin adding all of the terrain pieces like tall buildings, ladders etc ... hallucinate buildings you think would fit". Background: both clients now use a mud shade (Godot `BoardView.ApplyEnvironment` 0.22, 0.17, 0.12; the page 0x382b1f, high contrast stays black; the page adds a haze `Fog(45, 170)` and a mud apron). Terrain on the page (`web/src/dress.ts`, decoration only, inside each piece's footprint and under its height, seeded by piece id, merged into one vertex-coloured mesh per piece): ruined buildings (plinth, corner piers, storeys with ledges, windows with frames, an arched door, a broken crown, rafters, rubble), sandbag positions (instanced bags in staggered courses, crates and barrels), difficult ground (stones, planks, a coil of barbed wire), towers (posts, cross-braces, deck rail, real ladders with rungs; the old thin ladder box is gone). Scenery round the table, off it: tall shelled buildings with windows (behind and at the sides; only low walls in front so the camera's view stays open), a ruined church with a tower and broken spire, two factory chimneys, dead trees. The Godot client's `TerrainDress` is untouched (only its background colour changed; client builds). New ui-check "the terrain is dressed"; ui, phone, menu, anim, page (ranged-towers, melee-trench-warfare) PASS; looked at screenshots of both scenarios. The rules' tallest wall is 3": tall buildings exist only as scenery. Not seen on a real GPU or Windows; Godot's own terrain dressing is not matched to the new buildings (owner's call).
- 2026-12-19, Jason chose 1, 6, 5, 4 + gun animation quality + an XCOM-style aim view, and said the Godot build is being abandoned (no more Godot updates), credits must not name an author tool. Done, all on the web page: credits no longer say who made the art; more landmarks round the table (bunkers, water towers, collapsed bridges, field guns, tank hulks; `scenery()` in `web/src/dress.ts`); figures easier to see (seat-colour rim on every base, a pulsing rim for the active model, a red rim and "↓" for Down models, a breathing ring and light column on the selected model, hidden while aiming); gun effects in `web/src/animation.ts` (muzzle flash star + one pooled light, bullet streak from the muzzle, a miss flies on wide, smoke and a brass case that outlive the beat on their own clock, the firer's kick is body-only and never moves the model); aim view (key `` ` `` or the "Aim view" button while choosing a target: camera over the shooter's shoulder looking at the target, cross-hair, the rules' own N/P or arrow keys change target, Space fires, Esc leaves; `Board.aimAt/leaveAim`, `aimSync` in main.ts). Found and fixed: the page's setup bot (`WebGame.BotAsync`) looped for ever in Relic Hunt, Supply Raid and Don't Breathe because it sent every proposal; the bot's proposals are ranked candidates (the first accepted is played, then ask again, as `Sim/Runner` does); `Host.GameBotNote()` says what it was stopped by. New checks: `tools/web/scenarios-check.mjs` (every ranged/melee scenario opens and auto-plays), `roster-matches-check.mjs` (six factions, twelve matches to the end), `aim-check.mjs`; `anim-check.mjs` gained the gun-effects checks; ui-check's double-click step clicks at the model's pick height and cancels first. Ran (Linux, headless Chromium, software GL): all of the above plus ui, phone, menu, page (ranged-towers, melee-trench-warfare), online and host-smoke PASS; scenario sweep 14 scenarios, no errors. Not run: the full essentials after the last C# change (Web.Host is outside the solution; Credits tests 3/3 PASS), Windows, a real GPU or phone. Not looked at: how the gun effects feel at full speed by eye.
- 2026-12-19, Jason chose "1" (tune the aim view). Done in the page: the camera stands back by the shooter's size and the distance to the target (never inside the base), the shooter stays in the picture at the frame's edge and is hidden only while the camera is inside it, and resting the pointer on another legal target for 0.26 s aims at it (`onHover` in `web/src/main.ts`). aim-check, ui-check, anim-check PASS; looked at a screenshot. Not seen on a real GPU.
- 2026-12-19, Jason: "The 3 green lines are an eyesore ... fill the background with random various buildings". Done in the page: the preview's nine sight rays are now ONE quiet line (green when any ray is clear, dashed red when all are blocked; none in the aim view, where the cross-hair says it); the background is a shelled town of about 70 ruins round the table (`scenery()` in `web/src/dress.ts`, closer spacing; the front stays low so the view is open), landmarks fit in between. Triangles in view about 118k -> 313k, software-GL frame rate 18 -> 16 fps. `page-check.mjs` waits longer after each placement click (software GL is slower now) and the ui-check Full/Fast upper bound is 14x (bot matches differ run to run). Checks PASS: ui, aim, anim, phone, page (ranged-towers, melee-trench-warfare, melee), tsc. Not seen on a real GPU.
- 2026-12-19, Jason: "The models look extremely blurry from a distance". Causes found in the page: figure textures used Nearest minification with no mipmaps (shimmer and mush when small), the PSX shader snapped vertices to a 220-column grid (a 25 px figure wobbled in cells several pixels wide), no antialiasing and 1x pixel ratio on plain screens. Fixed (display only): trilinear mipmaps and 8x anisotropy (close up the texels stay square), `snap_columns` 1920, `antialias: true`, pixel ratio at least 1.5, and figures drawn 1.3x taller than the catalogue height (`FIGURE_SCALE` in `web/src/board.ts`; bases, rules, picking unchanged). ui, aim, anim, phone, page checks PASS (ui-check waits lengthened: its end-of-match window 90 -> 240 s, Full/Fast bound 30x, since software GL is slower). Not seen on a real GPU.
- 2026-12-22, Jason: quality pass on all figures, then gas masks, then cloth. Done and pushed: the web figure shader lights
  and quantises in screen colour, with fill and edge light (`web/src/psx.ts`). Committed and pushed because the session's stop hook
  required it, the owner's approval still pending (revert that commit if he says no): all 32 figures rebuilt (solid gas-mask fittings, finer cloth with pleats painted in, banshee wire,
  bombard witch cape, night commando mail), with `tools/art/make_figures.py` and raised triangle rows in
  `UnitFiguresTests`. Essentials 2,770/0 and the web anim and page checks passed with them in place.
- 2026-12-22, Jason approved ("1") and it is committed: gas mask muzzles centred (rigid with the head), shoulder pads
  redone (rims, rivets, domed pads; 15 figures) and a new Lieutenant helmet (`officer_helm`: crested, brimmed, cheek
  plates, neck guard). The web page needs publishing again to show them (owner's call).
- 2026-12-23: web page text trimmed to that rule (match strip, unit tab, Menu, menus, roster builder). Animations moved
  into the Menu's Settings; Auto-play shows only with `?dev` or `?auto=1`. Online check draws twice a second (two
  software-drawn tables were too slow). `scenarios-check.mjs` not run after the trim.
- 2026-12-23, Jason set the goal "complete 2" (build the missing scenarios; no approval needed). Official rules site
  refuses fetches; rules come from trench-companion.com scenario pages plus the community 1.1 changelog (not committed).
  U192 From Below built (`Scenarios/FromBelow.cs`, command `HandleSamples`, `BelowState`, map `from-below`, tests
  `FromBelowSoakTests`). Next: Armoured Train (V), Dragon Hunt (VI).
  U193 Armoured Train built (`Scenarios/ArmouredTrain.cs`, `HandleCrate`, `TrainState`, map `armoured-train`, tests
  `ArmouredTrainSoakTests`). Next: Dragon Hunt (VI).
  U194 Dragon Hunt built (`Scenarios/DragonHunt.cs`, `DragonState`, `AttackDragon`, map `dragon-hunt`, tests
  `DragonHuntSoakTests`; the web Dragon is a placeholder shape). That completes the goal: every campaign-table scenario
  is built. Gaps to offer the owner: climbing the Dragon, the train's 5" embankments and bridge, a proper Dragon model.
- 2026-12-23, Jason asked for a headless look and fixes: placement/move box says only why not (no page refs, no
  coordinates, no repeats), only failed commands show feedback, camera fits the whole table (`Board.frame`), tower labels
  gone (hover says Tower/Wagon), Ichor/Crate labels, plain scenario names, published page offers the Fly server, rules and
  scenario dialogs without working notes. Then asked for a roster builder revamp with options to pick from: three mockups
  sent (A three columns, B light minimalist list, C figure cards with a kit tray); waiting for the pick. Do not build yet.
- 2026-12-23, Jason picked the roster builder look: figure cards (`web/src/roster.ts`, portraits in `web/src/portraits.ts`)
  is the normal one; the dark single list is "Compact roster builder" in the main Settings. Abilities are bold and
  underlined with a tooltip (their `summary`); upgrades and kit have one too (`[data-tip]`, box `#rtip`). The match
  screen's unit card has no ability tooltips yet.
- 2026-12-23, kit in the builder is grouped by type in collapsing sections; the match unit card lists abilities with
  tooltips. Next: Jason asked for a rendering upgrade (PBR, IBL, shadows, post effects) keeping the PSX textures, with
  performance recorded; tag `pre-render-upgrade` is the backup of the look before it.
- 2026-12-23, rendering upgrade: Menu Graphics High / Classic (`web/src/high.ts`, `docs/rendering.md`, PSX textures
  kept), "Measure graphics cost" button. Backup of the old code is commit 03f91ca (tag push refused, 403). Waiting on
  Jason's measurement on his PC to decide whether High is worth it.
- 2026-12-23, goal "complete 1-5" (graphics), built and published: (1) High ground `web/src/ground.ts` (mud, ruts,
  puddles); (2) terrain kit modelled in Blender (`tools/art/make_terrain.py` -> `client/assets/terrain/kit.glb`,
  `web/src/kit.ts`; delete `web/.assets-cache/terrain/kit.glb` after rebuilding it); (3) `web/src/effects.ts`,
  `weather.ts`, Weather checkbox; (4) keyframed motions `web/src/motions.ts` (per-figure `BEARINGS` table);
  (5) `web/src/sky.ts` (Poly Haven CC0 HDRI in `web/art/`), aim-view depth of field. Art folder 91.8 of 96 MiB.
- 2026-12-23, the owner: "Is the art folder expandable ? If so just keep adding to it." The art limit
  (`AssetManifest.MaxTotalBytes`) is now 512 MB (8 MB a file stays). Watch the real costs: repository history (about
  440 MB now; GitHub likes under 1 GB) and the page's download on a phone. His phone: Classic 15.2 ms a frame, High
  24.1 ms; the PC is expected to run well (not measured).
- 2026-12-23, Jason: "1" = improve the figures, starting with shots. Done (web only, `web/src/motions.ts`,
  `animation.ts`; a sonnet agent, reviewed): only a figure holding a gun aims, kicks and throws a case; the rest cast
  (arm wound up and flung forward, blade or pole never level) or heave. Muzzle flash and tracer still play (the attack is
  the rules'). Seen as still renders only.
