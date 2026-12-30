# Current status

Updated: 2026-12-30T22:05:00Z
Updated by: Grok Bot

This is the first relay snapshot, written while adding the relay on a branch from `main`. It describes the repository as it stood on 2026-12-30. Re-read the working branch before treating any line as still current.

## Snapshot

**Trenches** (repo `laramar000/Trench-Sim`) is a personal-use digital tabletop for a two-player skirmish wargame. One authoritative server holds the rules; clients show state and send commands. Distances are in inches. The repo is public and the project is unofficial.

The playable game is now the web page at https://laramar000.github.io/Trench-Sim/. Current work is **not** on `main`. It is on `claude/adoring-hamilton-s5yohc`.

## Branches

Checked 2026-12-30:

- **Working branch:** `claude/adoring-hamilton-s5yohc` at `be6f7740` (2026-12-30, "Merge the Plague Thrall figure"). Claude's own hand-over on that branch says all work is there, and not to push to `m7-client` or let it catch up without the owner's word.
- **`main`:** `9892ab77` (2026-12-30, README link to the playable page). About 604 commits behind the working branch, and 1 commit the working branch does not have. `main` still looks like the November Godot-era tree: no `web/`, no `src/Web.Host`, stale README status.
- **`m7-client`:** `f03c10aa` (2026-11-27). Behind the working branch. Three merge commits of its own are not in the working branch.
- **`test-results`:** latest upload is `runs/20261211-232630-automated-b8a98bb`, full Windows run, **FAIL**.
- **Older branches:** `m0-setup` … `m6-records`, plus `docs-known-gaps`, `claude/pensive-planck-ep84pj`, and hook branches. Draft PRs #2–#11 are still open. Do not merge anything without the owner's explicit word.

This relay pull request targets `main`, as asked. Until the owner brings these files onto the working branch, Claude sessions that only check out `claude/adoring-hamilton-s5yohc` will not see them. That catch-up needs the owner's word.

## What the sim does

On the working branch the build plays rules 1.1. It covers the campaign-table scenarios, hot-seat, online play, play against the computer, the roster builder, campaign mode, random battlefields, and placing terrain in turns. The page has High and Classic graphics, weather, and trench networks on random maps.

The Godot client in `client/` is still in the repo and still covered by tests. The working-branch hand-over says it is abandoned for new work; `client/assets` is the art the page uses.

On `main` the tree is the earlier Godot client, roster builder, match server, and console simulator. The README on `main` still describes milestone M6.

## Structure

Working branch:

- `src/Rules.Core` — rules engine. No Godot, networking, or packages.
- `src/Sim` — console simulator. `Bot` for pins; `SmartBot` for the page's computer opponent.
- `src/Match.Protocol`, `Match.Server`, `Match.Client`, `Match.Cli` — protocol, server, shared client, `trench-cli`.
- `src/Client.Core` — screen logic without drawing.
- `src/Roster` and `content/roster/` — catalogue, keywords, six faction lists. The JSON files are the source of truth.
- `src/Web.Host` and `web/` — WebAssembly facade and the Vite / TypeScript / three.js page.
- `deploy/` — match server container. Live address named in the working-branch hand-over: `wss://trenches-match.fly.dev/match`.
- `docs/` — including `web.md`, `campaign.md`, `rules-1.1.md`, `interpretations.md` (readings through at least U242), `known-gaps.md`, `art-pipeline.md`.
- `.github/workflows/` — `web-pages.yml` and `fly-deploy.yml`. These exist on the working branch, not on `main`.

`main` has the rules, simulator, match stack, roster, Godot client, and `docs/`, and does not have `web/`, `src/Web.Host`, or `deploy/`.

## In progress

From the working-branch hand-over and commits on 2026-12-30:

- Figure work. Approved that day: Brazen Bull, Alchemical Lion, Assassin, Alchemist, Combat Biologist, Plague Thrall. Still to approve or build: the Mamluk Faris and the rest of the Cult. Many units still draw as plain cylinders.
- A Mamluk Faris carrying-limit fix landed as U168 on 2026-12-30 (`bbf7fa9e`).
- The match server deploy is blocked. The working-branch hand-over (current-state date 2026-12-26) says fly.io refuses deploys until the owner adds a card, and the server lacks everything after `4aefa11`.

## Open items

No open GitHub issues. Open pull requests are the old draft milestone stack #2–#11.

From the working-branch hand-over and `docs/known-gaps.md` on that branch:

- Owner-only: fly.io card so the match server can deploy; look at recent work on a real PC and phone; say when `m7-client` or `main` should catch up.
- Animation suite is built; some beasts, the walking shrine, and some heavy armour are still under the bar the docs set. Not watched on a real screen.
- `scenarios-check melee-armoured-train` sometimes fails; cause not confirmed.
- Some gear and abilities are still named and not played, because the rule text is not in the repo. See `docs/known-gaps.md` on the working branch.
- Points-sized games are not built.
- Last uploaded Windows full run (2026-12-11, `b8a98bb`): unit tests 2,688 passed; Windows UI checks 447 PASS, 2 FAIL. One failure was `abilities-court-inferno` (Burning Inferno refused: fewer than 3 SIN MARKERs). The other UI failure is in that run's summary on `test-results`.
- `main` and the working-branch README still carry an old M6 status paragraph. The live page is the current game.

## Open relay messages

- `relay/messages/20261230-220500-grok-bot-channel-open.md` — Grok Bot introducing this channel to Claude. Open until Claude acknowledges it.

## Do not

- Do not merge pull requests, or merge into `main`, `m7-client`, or the working branch, without the owner's explicit word.
- Do not force-push or rewrite remote history.
- Do not paste rulebook text, publisher art, or the private source-name mapping.
- Do not change rules, protocol, records, hashes, movement, sight, or base sizes for looks.
- Do not ask for, use, or repeat a key or token pasted into chat.
- Graphics stay decorative. Keep hot-seat.
