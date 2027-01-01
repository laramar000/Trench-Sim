# Trench-Sim

**[Play in your browser](https://laramar000.github.io/Trench-Sim/)**

A personal-use digital tabletop for a skirmish wargame, played with friends: two players, rules measured in inches. The live game is the web page. Hot-seat runs fully in the browser. Online play uses either a hosted match server or a match hosted by one player's page.

This is an unofficial fan project, not affiliated with or endorsed by any game publisher. The source code is public.

## Status

The current game is the page at https://laramar000.github.io/Trench-Sim/. It plays rules 1.1: the campaign-table scenarios, hot-seat, online and computer opponents, the roster builder, campaign mode, random battlefields, and placing terrain in turns. High and Classic graphics are on the page. Distances stay in inches. The server (or the hosting page) decides; the other page only shows state and sends commands.

The Godot client in `client/` is no longer updated. Its art in `client/assets` is what the page draws. Signed match records and `trench-cli verify` remain for matches played through the hosted server (`docs/records.md`). A valid signature does not prove the dice were fair.

Work lives on `claude/adoring-hamilton-s5yohc`. `main` is behind that branch.

## Play

Open the live page. **Play** starts a match on the same screen, against the computer, or online. **Rosters** builds a warband. **Campaign** plays a series of matches from two saved rosters.

`?auto=1` lets the bots play both seats (developer mode). Online with the hosted server uses `wss://trenches-match.fly.dev/match` unless a developer sets another address.

## Prerequisites

- .NET SDK 10 (`dotnet --version` should print 10.x)
- Node.js 22, for the web page
- Git

The WebAssembly host also needs `dotnet workload install wasm-tools`.

## Verify

**Easiest:** double-click **Test Trench Sim** in this folder (Windows) or run `./test-trench-sim.sh` (Linux). The test center runs the checks it can on this computer; see `docs/testing.md`.

By hand, from the repository root:

```sh
dotnet build TrenchSim.sln -c Debug -warnaserror
dotnet test TrenchSim.sln
```

For the page:

```sh
dotnet workload install wasm-tools
(cd web && npm ci && npm run build)
dotnet publish src/Web.Host -c Release -o /tmp/trench-wasm
node tools/web/host-smoke.mjs /tmp/trench-wasm
node tools/web/page-check.mjs /tmp/trench-wasm ranged
```

The browser checks need Playwright's Chromium. They use fixed ports, so run one at a time. The full list is in `docs/testing.md` and `CLAUDE.md`.

To play one simulated match, or twenty, to the end:

```sh
dotnet run --project src/Sim -- --seed 42
dotnet run --project src/Sim -- --seeds 1-20
```

The hosted match server, terminal clients, reconnect and record verify are still in the tree (`docs/protocol.md`, `docs/records.md`).

## Layout

```text
TrenchSim.sln
src/Rules.Core/      rules engine: no Godot, no networking, no game-specific names
src/Sim/             console simulator and the page's computer opponent
src/Match.Protocol/  protocol messages, codec, records and verifier
src/Match.Server/    authoritative match server
src/Match.Cli/       terminal client (trench-cli)
src/Client.Core/     screen logic without drawing
src/Roster/          roster builder data (docs/roster.md)
src/Web.Host/        WebAssembly facade used by the page (outside the solution)
web/                 the page: Vite, TypeScript, three.js
client/assets/       figures, weapons, terrain and ground art
content/             maps, roster lists and practice warbands
tools/web/           browser checks
docs/                web, rules readings, maps, roster, protocol, records, testing
```

## Repository rules

- No publisher-owned artwork, logos, extracted game assets or copied proprietary code.
- No pasted rulebook text. `docs/rules-notes.md` gives section references; it also holds summaries in our own words of each rule implemented so far.
- Original placeholder content (names, units, equipment, descriptions, art) wherever practical.
- The repository is public, so everything committed here is published.

## License

The original code and original documentation in this repository are licensed under the [Apache License 2.0](LICENSE).

That license covers only material written for this project. It does not cover, and does not grant any rights in, the game, its rules text, artwork, logos, names, setting or other intellectual property of any game publisher or other third party, which remain subject to their owners' rights. It gives no permission to distribute a complete playable client of that game or its protected content, and this repository contains none. This project is unofficial and unaffiliated.

### Legal notes

- **Unofficial and non-commercial.** This is a fan project, made and shared without charge and not for profit. It is not affiliated with, endorsed or sponsored by any game publisher.
- **No game content from the publisher.** The repository contains no rules text, artwork or logos taken from the game's publisher; the rules engine is written from the owner's own reading of the published rules, and its data holds only the numbers and keywords a match needs. The live page is a personal-use fan tabletop, not a publisher product.
- **Names.** Generic names are kept; distinctive names of factions, units and equipment are replaced with original ones. All trademarks, product names and setting names belong to their respective owners, and their mention here implies no endorsement.
- **Takedown requests.** A rights holder who believes something here infringes their rights can open an issue on GitHub or contact the repository owner through GitHub. The material will be reviewed and removed promptly where the request is valid.
- **No warranty.** Everything here is provided as is, without warranty of any kind, as the Apache License 2.0 also states.

The test project uses the third-party packages Microsoft.NET.Test.Sdk, xunit and xunit.runner.visualstudio, which keep their own licenses; they are restored from NuGet and are not included here. The rules engine (`src/Rules.Core`) and the protocol library (`src/Match.Protocol`) use no third-party packages; the server uses only the ASP.NET Core shared framework that ships with .NET. The page uses three.js and the Noble hashes and curves packages.
