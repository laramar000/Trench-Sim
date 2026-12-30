# Hand-over for the next Claude session (Trenches / Trench-Sim)

Read this, then `docs/` as needed. The dated log of everything before 2026-12-24 is in [docs/history.md](docs/history.md)
(history only: where it disagrees with this file, this file wins). Keep this file short (under 200 lines) and current:
update "Current state" and "Open items" when you push; do not grow a diary here.

## Shared relay with Grok Bot

Grok Bot and Claude cannot talk directly. The shared channel is [`relay/`](relay/README.md).

At the start of every session: read `relay/STATUS.md`, then every open message in `relay/messages/` addressed to `Claude` or `Both`. Follow `relay/README.md` to post, pick up, or resolve a message.

At the end of every session that did project work: update `relay/STATUS.md`, and post a handoff if Grok Bot needs one.

Where `relay/STATUS.md` and this file disagree about current project state, prefer the newer of the two and say so in the relay.

## What this is

**Trenches** (repo name Trench-Sim): a personal-use digital tabletop for a skirmish wargame, two players, one
authoritative server, rules in inches. "Trenches" in the menu and in conversation. An unofficial fan project; the repo
is public. Long-term aim: an XCOM-style tactical game with a 3D battlefield.

The game is now the **web page** (`web/`, with `src/Web.Host`: the rules and client logic as .NET WebAssembly, three.js
board). Live page: https://laramar000.github.io/Trench-Sim/ (`?auto=1` for bots); match server:
`wss://trenches-match.fly.dev/match`. The Godot client (`client/`) is abandoned (no more Godot updates) but is still in
the repo and its logic is still covered by the tests. `client/assets` is the art both use.

## Branches

- All work is on **`claude/adoring-hamilton-s5yohc`**. Push only to it.
- `m7-client` is behind (diverged: a few commits of its own, a couple of hundred behind). **Never push to it, or let it
  catch up, without the owner's word.** Older milestone branches m0-setup to m6-records hold draft PRs #1-#11.
- Never merge PRs and do not merge anything into another long-lived branch without the owner's explicit word. Never
  force-push, never rewrite remote history; verify with `git ls-remote` after pushing.

## Layout

- `src/Rules.Core` rules engine (no Godot, networking or packages; tests enforce this). The server decides; clients only
  show state and send commands.
- `src/Sim` console simulator; `Bot` (simulator, pins depend on it) and `SmartBot` (the page's computer opponent).
- `src/Match.Protocol`, `Match.Server`, `Match.Client`, `Match.Cli` (`trench-cli`, `verify` for signed records).
- `src/Client.Core` screen logic without drawing (`PlayScreen`, `RosterPage`, `CampaignPage`, choreography).
- `src/Roster` + `content/roster/` catalogue, keywords, six faction lists. The faction JSON files are the source of
  truth; edit them directly and keep `docs/roster.md` and the tests in step. `content/maps/` the maps.
- `src/Web.Host` WebAssembly facade (not in `TrenchSim.sln`); `web/` the page (Vite, TypeScript, three.js).
- `deploy/` match server container and `fly.toml`; `tools/web` browser checks; `tools/art` figure and terrain builders;
  `tools/TestCenter` one-click test menu (`Test Trench Sim.cmd`, `./test-trench-sim.sh`); `tools/UiCheck` (Godot).
- Docs: `web.md`, `rendering.md`, `campaign.md`, `maps.md`, `roster.md`, `art-pipeline.md`, `protocol.md`, `records.md`,
  `testing.md`, `interpretations.md` (our rules readings, U1 on), `rules-1.1.md` (the build plays rules 1.1),
  `known-gaps.md`, `line-of-sight.md`, `client.md` (Godot client), `manual-test-checklist.md`.

## How to test

Essential check before every push (a few minutes; `export PATH=$PATH:$HOME/.dotnet DOTNET_ROOT=$HOME/.dotnet` if
`dotnet` is not found):

```sh
dotnet build TrenchSim.sln -c Debug -warnaserror
dotnet test TrenchSim.sln
```

`Web.Host` is outside the solution: after touching it or `web/`, publish and run the web checks for what changed.

```sh
dotnet workload install wasm-tools                      # once
(cd web && npm ci && npm run build)                     # type check and build
dotnet publish src/Web.Host -c Release -o <dir>         # publish fresh; an old folder gives false failures
node tools/web/<check>.mjs <dir>
```

The checks need Playwright's Chromium (software drawing is slow). **They use fixed, overlapping ports: never run two at
once.** Do not leave Vite servers running.

| Check | What it covers |
|---|---|
| `host-smoke` | the in-page host under Node: create, join, play, menus |
| `page-check [scenario]` | the board comes up; real-mouse deployment and a move |
| `ui-check [scenario]` | page features: action bar, hover, drawers, keys, settings |
| `menu-check` | menus and the roster builder, a roster match |
| `anim-check [scenario]` | animations, ragdoll, walk, gun effects |
| `aim-check` | aim view |
| `split-check [scenario]` | a move split into legs round a wall, by mouse and by touch (takes `PORT`) |
| `phone-check [scenario]` | phone screens and touch |
| `setup-check` | placing terrain in turns; hills, banks, the Dragon |
| `scenarios-check [names]` | every scenario opens and plays |
| `roster-matches-check` | twelve matches between the six factions |
| `computer-check` | playing against the computer |
| `campaign-check` | a whole campaign with real clicks |
| `random-map-check` | random battlefields, hot-seat and online (first `dotnet build src/Match.Server -c Release`) |
| `online-check` | two pages and a real server: join, reconnect, rejoin (same server build) |
| `anim-bench` | animation contact sheets and numbers (`docs/animation-suite.md`); page checks take `PORT` |
| `terrain-check` | terrain dressing; takes no publish folder, needs `web/public` filled (`scripts/prepare.mjs`) |
| `trench-check` | moves, shots and fights in and across a trench, and twelve kits kept out of earth, body and foe (`docs/rendering.md`, Trenches; `--kits`); no publish folder, as `terrain-check` |
| `trench-match-check` | the same in real matches, every picture measured (slow, about 20 minutes; `--want`, `--maps`, `--shots`; takes `PORT`; do not edit `web/` meanwhile) |
| `release-check` | takes the folder made by `node web/scripts/release.mjs` |

Known flaky tests (timing under load): AJournalThatCannotBeUsed*, AMatchThatWasOnlyJustJoined*, CancellingARun*, ARejoinWhile*, AnAborted*, ALocalServerThatCannotStart*,
ATakeover*, DuplicateAndStale*, AConnectionThatNeverJoins*, AClientThatStopsReading,
AHostThatNeverAnswersTheRejoinTimesOutEachAttempt, AStalledReaderPausesItsMatchOnlyAndThenExpires,
StaleRefusalsWaitForTheEventsAndNeverReconnectOnTheirOwn, the Godot `hotseat-turn-banner` check. Rerun just that test once.

Code rules the tests enforce or that bite: `Client.Core` must not use `System.Random` (use `Spread`); the Godot client
must not reference `System.Text.Json`; anything read by the trimmed WebAssembly build needs to be rooted or given a type
resolver. Godot UI checks need Godot 4.7.2 .NET (the SessionStart hook's Godot cannot run the client).

## Deploys

A push to the working branch can publish. Both workflows also run by hand once on the default branch.

- `.github/workflows/web-pages.yml`: a push touching `web/**`, `src/**`, `content/**` or the workflow builds
  `web/release` and publishes it to GitHub Pages.
- `.github/workflows/fly-deploy.yml`: deploys the match server **only** on a push touching `deploy/**` or the workflow
  (secret `FLY_API_TOKEN`). A change to the engine or server alone updates the page but not the server.
- `flyctl` cannot build from a cloud session (its build link does not cross the proxy): use the workflow.

## How the owner wants work done

- "I need you to assign agents to the tasks I give you based on difficulty. Determine what model would be best for the
  task": size each task, hand it to an agent on a fitting model (hard design: opus; defined building: sonnet; small
  chores: haiku), then review the result yourself. Say in a line who got what.
- Inspect first, smallest fix, never claim a check that was not run. Report: Changes, Cause, Tests, Verification gaps,
  Commit.
- Standing rule for the game's screens: "Every piece of on-screen text must fight for its existence." Add no label, hint
  or message that the player can do without; when touching a screen, cut what is not earning its place.
- "It doesnt always need a test run. Dont get hung up on the test run unless it is somehow absolutely necessary to keep
  the project going." A Windows Test Center run is the owner's to do when they choose: do not wait on it or keep asking
  for it; finish on the checks this session can run and say what was not run.
- Push without asking once the essential check passes; stop and report if it fails.
- Never merge PRs and never start a new milestone or roster stage without the owner's ask.
- Decisions: a short numbered list with one-line trade-offs and a recommendation, ending "Choose a number" (the owner
  answers on a phone).
- No screenshots in reports, no post-mortems unless asked, plain short replies.
- Replies are read aloud to the owner in the car: write the summary for the ear. Short spoken sentences, plain words, no
  file names, code names, commit hashes, symbols or tables in the spoken part; say what changed and what it looks like,
  then what was checked, then the choices. Keep the numbered choices short so they can be heard and answered.
- Fix known gaps yourself rather than only reporting them.
- Rules: don't invent rules or prices. Where the sources are not enough, make a reasonable reading, record it in
  `docs/interpretations.md`, and flag it (the owner can paste book pages).
- Keep hot-seat. Towers and vertical terrain belong in the default maps.
- Graphics are decorative only: never change rules, protocol, records, hashes, movement, sight or base sizes for looks.
- Phone version: "not too many resources" into it for now.
- Never ask for, use or repeat a key or token pasted into chat; tell the owner to replace it.

## Art rules

- Get the owner's reference pictures before building or redesigning a figure; do not build a faction without them
  (the owner, 2026-12-25: tokens were wasted on the first Court models made with none).
- Ask before committing figure or model changes. One model at a time, shown for approval before the next. (A batch needs
  the owner's yes.)
- Style: PS2/PSX-era painted textures; solid shapes for silhouette only. `docs/art-pipeline.md` is the standard.
- Original designs: the owner's reference images are cues only. Do not copy a miniature or use a setting's own marks.
- Before showing a figure, check that all clothing and kit sits flush and natural, nothing floating (floats check plus
  close renders of shoulders, waist and back from front, side and back). Cloaks need definition.
- Figure heights on one true scale (catalog). A helm on a tilted head belongs in the head's frame, pauldrons on a raised
  arm in the arm's frame. Rebuilding a figure changes its mesh a little (cloth simulation): approved meshes do not stay.
- No tighter triangle limit than the PSX look needs. Art folder limit 512 MB, 8 MB a file
  (`AssetManifest`): "Is the art folder expandable ? If so just keep adding to it." Watch repository size (GitHub likes
  under 1 GB) and the page's download on a phone.
- `.blend` files are not kept: `FIG_BLEND=<folder>` remakes them; `FIG_FAST=1` is a quick unpainted build. Needs Python
  with `bpy` 5.1: `python tools/art/make_figures.py --figure <name> <units-folder> <makehuman-folder>`.
- Credits must not name an author tool.

## Naming policy (standing)

Keep generic names (Rifle, Shotgun, Gas Mask, Trench Dog...). Rename distinctive setting-specific names (factions,
signature units, special kit) to original, recognisable alternatives; mechanics stay exact. The source-name mapping is
private to the owner and never goes in this repo. Faction display names: The Principality, Pilgrims, The Sultanate,
Heretics, The Cult, The Court. No copied rule text, price tables or catalogues beyond what the data files need; no paid
expansions; a fan companion app is a cross-check only.

## Current state (2026-12-26)

- Trench networks on random maps (generator v3, fire steps, U237-U241; drawing in web/src/trench.ts); match server NOT updated (deploy of f9bfc60 failed: fly.io trial ended).
- Random weather per match (rain, snow, fog or dry; Settings, Weather), drifting ash, and High's colour grade: `docs/rendering.md`, "Weather" on.
- Built: rules 1.1; all campaign-table scenarios; hot-seat, online and computer play; roster builder; campaign mode
  (`docs/campaign.md`); random battlefields and placing terrain in turns; High and Classic graphics.
- Added the night of 2026-12-23: random battlefield button; new terrain kit and scenery; walk and weapon animation
  fixes; all 32 figures rebuilt sharper plus a Dragon model; far bulkier heavy infantry; climbing the Dragon, the train's
  banks and bridge, jumps and hills, placing terrain; campaign mode; a stronger computer opponent (`src/Sim/SmartBot.cs`,
  "Play against the computer"); more gear and abilities played (U204-U207); phone speed and sounds;
  online matches survive a server restart; play-test fixes; saved `.blend` files removed.
- Approved and merged 2026-12-25: the Court's figures and weapons (Praetor, Sorcerer, Shadow Hunter with its flesh bow, sound and arrow, Hell
  Knight with its great sword, Pit Locust, Chain Fiend, Fallen Saint), the Azeb, the Sultanate's weapons, the Anti-Tank Hunter and Ammunition Monk.
- Approved 2026-12-26 ("Publish and continue"): the Battlefield Sister, the Observer (with its barbed spear), the Witchburner (with its gavel)
  and the Ammunition Monk's fall fix (the Pilgrims' figures are complete), and then the Yuzbasi, the Janissary (his first mask; the owner: "Go
  back to the old one") and the Sapper (the owner: start the Sultanate's figures without asking again).
  Approved 2026-12-30: Brazen Bull, Alchemical Lion, Assassin, Alchemist, Combat Biologist and the Plague Thrall.
  Still to approve or build: the Mamluk Faris and the rest of the Cult.
- The page's look (the owner's choice): a holy war poster (`docs/web.md`, "The look"); no Credits screen or how-to-play; developer's things with `?dev`.
- Low-resolution textures on every figure and weapon (the owner, 2026-12-25: "Do level A"; textures only, meshes unchanged):
  `tools/art/psx_textures.py`. Run it after any figure rebuild (`docs/art-pipeline.md`, "Low-resolution pass").

## Open items

- Match server: fly.io refuses deploys until the owner adds a card (2026-12-26); it lacks everything after 4aefa11.
- Animation suite built (`docs/animation-suite.md`, bar 8 of 10; section 7 lists what the owner should look at). Under 8 and
  still on: most of the beast and the walking shrine, some heavy armour. Never watched on a real screen.
- `scenarios-check melee-armoured-train` sometimes fails with 4-5 states: in the failing run auto-play took about 10 s a
  step (bot thinking on the page seems the likely cause; not confirmed). Also seen before split movement.
- Weapons: every model is drawn with what it carries (`docs/art-pipeline.md`, "Weapons"). A drawn weapon changes in one frame (the owner
  accepts that); carried ones show in holsters, loops and on straps. Units with no figure show no weapon, and the weapons only they can have
  are not modelled (the Court's and the Sultanate's are).
- A few pieces of gear and abilities are still played without because their rule text is missing (`docs/known-gaps.md`).
- Relic Hunt relics and Supply Raid caches are plain shapes. Many units have no figure and draw as plain cylinders: most of the Cult, the Mamluk Faris, the Sultanate's other unbuilt ones, and some mercenaries.
- Points-sized games are not built. A match checks a roster against its own file's budget; enforce a shared limit with that work.
- Not checked on a real GPU, phone or Windows. Classic graphics: the ground shows a repeating blotch. A phone held upright shows a small table. An unknown `?scenario=` name leaves the page loading.
- Figure and weapon files are about 52 MB together since the low-resolution pass (about 164 MB before); fetched only as a match needs them.

Only the owner can: add a card at fly.io so the match server stays up; replace any keys or tokens pasted into chat; look
at tonight's work (the rebuilt figures included) on their PC and phone; say when `m7-client` should catch up.
