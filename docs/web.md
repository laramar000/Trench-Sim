# Browser version (web pivot)

Plan (owner-approved 2026-12-17): the rules and client logic run as .NET WebAssembly, the 3D board and menus are rewritten in TypeScript with three.js, hot-seat runs fully in the page, online keeps the hosted server, the Godot client is replaced only once the web client reaches parity and the owner says so. Phases P0-P9 are in the plan; the phase-by-phase log below is history (see also `docs/history.md`); current state is in `CLAUDE.md`.

## P0 feasibility spike (2026-12-17): passed

`src/Web.Host` (Microsoft.NET.Sdk.WebAssembly, `[JSExport]` facade, outside `TrenchSim.sln` because it needs `dotnet workload install wasm-tools`). Run under Node with `dotnet.js` from the publish output.

Findings:
- **Determinism holds.** The three golden records (`tests/Server.Tests/golden`) replay in WASM with their recorded dice and every stored hash matching (`Completed`, `Completed`, `Aborted` as expected). The full match replays in 0.7-1.4 s under Node.
- **Size:** publish `_framework` is 29 MB raw, 5.4 MB brotli (Rules.Core and Match.Protocol rooted, no further trimming yet).
- **Trimming breaks the wire codec.** `Match.Protocol.Wire` reads command and event types by reflection; the default trimmer removes the members it needs (`ChooseDeploymentZone has no public property to write`). `Web.Host.csproj` roots `Rules.Core` and `Match.Protocol` (`TrimmerRootAssembly`).
- **ECDSA is not available in the browser** (`ECDsa.Create()` throws `PlatformNotSupported`). `RecordVerifier` needs a replay-only path (no signature verdict) for in-page matches, or records are not signed in the page. Decide at P1; it must not be possible to mistake an unsigned replay for a verified record.
- **`Sim` is an executable**, so a browser exe cannot reference it; `Web.Host` compiles its sources (`Compile Include`, without `Program.cs`).
- **The bot's results differ in WASM, the rules do not.** `Bot` draws `rng.Next()` inside `OrderBy(...).ToList()`; on a one-element list CoreCLR skips the key call and Mono does not, so the random stream shifts and the simulator picks different moves (every legal-command list, accepted flag and state hash matched until that draw). Any bot in the page must not rely on how many keys LINQ evaluates (draw explicitly). Not a rules problem; `Sim` pins stay as they are.
- Content is read with `File.*` today (`Roster/RosterData.cs`, `Catalogue.cs`, `Keywords.cs`; maps and warbands); P1 adds an injectable source.

Reproduce: `dotnet workload install wasm-tools`, `dotnet publish src/Web.Host -c Release -o <dir>`, load `<dir>/wwwroot/_framework/dotnet.js` in Node, call `Host.RunSeeds(warbandJson, from, to)`.

## P1 in-page match host (2026-12-17): first slice done

`src/Web.Host/Program.cs` runs the server's own `Lobby` (and so every `MatchHost`) inside the page. The project compiles `src/Match.Server/*.cs` in, without `MatchServer.cs` (Kestrel) and `Program.cs`; `Sim` and `Roster` come along. No sockets and no threads: the page calls `Host.Start()`, then `Host.Receive(connection, json)` (a protocol-v2 message exactly as it would go over the WebSocket), `Host.Tick()` about once a second and `Host.Disconnect(connection)`; each returns what the Lobby sent as lines `connection<TAB>json`, and a line `connection<TAB>close` when the Lobby closes a connection. Two seats are two connection numbers. Hot-seat is therefore the same protocol as online, only the transport differs.

Decisions and findings:
- **Content stays as files.** The loaders read `AppContext.BaseDirectory + "content"`; in WebAssembly that is the in-memory file system, so the page writes `content/**` into it (`Module.FS.writeFile`) before `Start()`. No loader changed; the repo's `content/` is the one source (about 27 files; the page fetches and caches them).
- **No records in the page yet.** The Lobby runs with `NullRecorder`: nothing is signed or stored (ECDSA is unavailable). A local, clearly unsigned record, and saved rosters and settings in browser storage, are the next P1 pieces.
- **Dice** come from `RandomDice` (the browser's random source).

Smoke test (needs the publish output and Node): `node tools/web/host-smoke.mjs <publish-dir>`: starts the host, creates and joins a `ranged` match, checks both seats get events, that garbage is refused (not fatal), tick and disconnect. PASS at the time of writing. The full play-through is for the Playwright checks once the web client exists.

## P1 finished (2026-12-18)

What was added on top of the first slice:

- **The client's own code runs against the in-page server, unchanged.** `ClientSession` now holds a plain `WebSocket` and has `ClientSession.Attach(open socket)`; `Match.Server/InPageServer` is a `Lobby` whose connections are in-memory sockets (`Connect()`), with the real wire format, one-lock ordering and policy closes (a bad-token close arrives as a Close frame with its status). A failure inside the server breaks only that connection, as a network would. `HotSeat`, `MatchController` and `Reconnector` need no change: give `MatchControllerOptions.Connect` a function that attaches `server.Connect()`; `HotSeat.StartAsync(..., server: null)` then has no server process. `LocalServer` stays for the desktop client and is simply not used in the page. Tests: `Server.Tests/InPageServerTests` (whole matches on both scenarios with every hash agreeing, a bad message, a closed session, a policy close, a failing server), `Client.Tests/InPageHotSeatTests` (the client's HotSeat plays a whole match, no process).
- **Unsigned local record** (`Match.Protocol/LocalRecord`, `Match.Server/LocalRecorder`). The page cannot sign (no ECDSA), and a key the player holds would prove nothing about the dice, so a match played in the page leaves a different file: format `trench-sim.local-record`, `"signed":false` and a notice in the file itself. `RecordVerifier` reads only `trench-sim.match-record`, so it never accepts one (tested). `LocalRecord.Replay` runs the same replay as the verifier (steps 7-11, now shared as `RecordVerifier.ReplayBody`) and answers `Completed`, `Aborted`, `Unrecorded`, `Invalid` or `Unverifiable`, always with "Unsigned local record." in the detail: it shows the moves are legal, not who made them or that the dice were fair. It is for the player's own history, not for sharing as evidence. `LocalRecorder` only queues under the Lobby's lock and makes the file when the page takes it (`Host.TakeRecords()`: lines `started|closed|failed <TAB> matchId <TAB> base64-or-problem`; keep a `started` marker until the same match's `closed` is stored). A record that cannot be made becomes `failed` and never touches the match.
- **Found in the browser build:** `JsonSerializer` calls without options throw `JsonSerializerIsReflectionDisabled` there (everything in the protocol passes its own options and works). Pass options (or write the JSON by hand) in code that runs in the page.
- **Facade:** `Host.TakeRecords()`, `Host.ReplayRecord(base64)` and `Host.PlayHotSeatWithBots(scenario, seed)` (the client's own HotSeat over an in-page server, both seats played by the bot; proves the whole client stack runs in WebAssembly: 159 to 188 events in about 4 s under Node). `Web.Host` now references `Match.Client` and `Client.Core` (rooted for trimming).
- **Test Center option W / `web`** (`tools/TestCenter/WebCheck.cs`): publishes `Web.Host` and runs `tools/web/host-smoke.mjs` (11 checks). Without Node or the wasm-tools workload it says what is missing and runs nothing.

Decisions:
- **Browser storage is the page's own job** and waits for the web client (P2/P4): the .NET side takes rosters as text in `CreateMatch`/`JoinMatch` (the protocol already carries it), settings are interface state, and the page stores what `TakeRecords()` hands it (IndexedDB). Saved seats (`SessionStore`) are off in the page (`Store = null`): reloading the page ends an in-page match. Resuming one would need the Lobby to take back a stored event log; not built, not needed for v1's hot-seat.
- The raw `Host.Receive/Tick/Disconnect` facade stays (a second, separate Lobby for tools and a possible online client in the page); hot-seat goes through `InPageServer`.

Not done: a real browser (Playwright) run of any of this; the bot in the page draws different moves than on x64 (LINQ), which is harmless here and noted above.

## P2 first slice: the web client and a static board (2026-12-18)

`web/` is the page: Vite + TypeScript + three.js (`npm install`, then `npm run prepare-assets -- <publish-dir>` fills `web/public` with the WebAssembly host, the rules content and a link to `client/assets`, then `npx vite`). `?scenario=<name>&seed=<n>&bot=<commands>` picks the match; the bot plays that many commands so a table exists to look at (real play comes in P3).

What is there:
- **Host facade** (`Web.Host/WebGame.cs`): `GameStart(scenario, seed)` runs the client's own `HotSeat` over the in-page server, `GameBot(n)` lets the bot send n commands, `GameScene()` returns the client's `BoardScene` as JSON (camelCase, enums as words, ids as strings). The browser build needs a `DefaultJsonTypeInfoResolver` in the options as well (options alone are not enough once the app is trimmed).
- **Board** (`web/src/board.ts`): ground (catalog texture, tiled), zones tinted by seat, terrain boxes at the rules' heights with the catalog textures, trenches as dark recesses (real pits wait), objectives, mines, craters, gas, bases with a grimdark seat rim, and the painted figures from the catalog at their catalog heights, facing the table's middle. Orbit camera. Nothing decides anything.
- **PSX shader** (`web/src/psx.ts`): a port of `psx_figure.gdshader` (vertex snap, affine textures, colour steps and dither, grimdark grade, glowing texels, `fade`); the Accent parts take the seat colour. The figures carry a 16-bone ragdoll skeleton: for now each skinned mesh is drawn as a plain mesh in the bind pose (poses and ragdoll come with P5).
- **Checks:** `tools/web/host-smoke.mjs` (now 15 checks, with the board JSON) and `tools/web/page-check.mjs <publish-dir> [scenario]` (Vite + Playwright Chromium on software GL: the page starts, every model has its figure, the picture is not blank, no script or shader errors). Run here on `ranged`, `ranged-towers` and `melee-trench-warfare`: PASS.
- **Loading:** the first screen shows a bar and a percent while the rules engine, rules data and table art download. The menu opens after the table art is in.

Cleaned up the same day (everything the first slice listed as missing, apart from asset size):
- **Real pits.** The ground is cut into cells at every trench edge: trench floors lie at the rules' depth, with the sides standing between (overlapping trench parts are fine). Models in a trench stand on the floor.
- **Towers** are drawn with a deck and their ladders on the side the rules climb at, plus a "TOWER 2.0"" label; objectives, zones, mines, craters, gas, caches, reliquaries, shrines and engagement lines are drawn and labelled.
- **Labels** (HTML over the canvas): the unit's short id with the activated tick and Down arrow, seat colours, the active unit outlined.
- **Picking:** clicking a base selects the model (ring + card with the engine's own text). Display only.
- **Facing** is kept between redraws: the way a model last moved, else toward the table's middle.
- **Down and fallen:** a Down model lies on its back on its base; a model Out of Action lies darkened where it fell, with no base or label.
- **Check:** `page-check.mjs` also clicks a model and presses "Bot plays 10 more" (redraw, one label per model). PASS on `ranged`, `ranged-towers`, `melee-trench-warfare`; looked at on the tower and trench maps.

Still open: asset size (P6: figures load only when a model needs them, but the files are the desktop ones, about 1 to 4 MB each and 69 MB in all, served uncompressed), movement and turn animation (P5), a real GPU and Windows.

## P3 interaction and rules UI (2026-12-18)
- **Where the rules UI lives:** `src/Client.Core/PlayScreen.cs` wraps `HotSeat`/`Interaction` (no drawing) and ports the Godot `BoardView` click, key and action-bar rules: modes (L M D R S C X H B I V Y Z W), Combat menu digits, decision hints, mine laying, scatter points, raid clicks, Esc/right-click, Tab seat switch, 1.5 s turn banner. `PlayScreen.View()` is a JSON-friendly `PlayView` (bar, combat menu, hints, preview with path/rays/target verdicts, mines, last 60 log lines with dice faces). `WebGame.ActAsync(json)` takes the page's actions (`bar hint combat click hover right key cancel confirm undo mine select switch tick`), settles the in-page server and returns the view; Host exports `PlayView()`/`PlayAct()`.
- **The page:** `web/src/ui.ts` (DOM panels: strip, action bar, combat menu, decision card, mines card, info, feedback, "Also possible", unit card, log with dice squares, end overlay with Play again), `web/src/overlay.ts` (preview path, charge path, waypoints, reach ring, target rings, sight rays, mines), `web/src/main.ts` (serialized action queue; left click = act, right click = cancel, hover = preview; the camera pans with the left mouse only when dragging, orbits with the right, zooms with the wheel; on touch one finger pans, two fingers pinch, twist to turn and drag up or down to tilt. Fit and Reset view both return to the first angle. What of the land round the table stands on the camera's side and above 3" is not drawn (`board.ts` `clearSight`)).
- **Split move (U236):** Move, Dash and Retreat have a "Split move" switch on the action bar (`Interaction.InLegs`). Off, one click on a legal spot sends the move, as ever. On, each click or tap fixes a leg (solid; the one the pointer offers is dashed), the ring shows what is left from the last corner, "Undo leg" (Backspace) takes one back, and "Move here" (Space, or a click on the last corner) sends the legs fixed, never where the pointer is. A leg that cannot be walked is refused with the reason and the others stay. Shift+click fixes a leg without the switch; the next plain click then sends. Nothing new goes over the wire: `MoveModel`, `DashModel` and `RetreatModel` always carried a path. Check: `node tools/web/split-check.mjs <publish-dir>`.
- **Tests:** `tests/Client.Tests/PlayScreenTests.cs` plays a whole match in four scenarios through PlayScreen actions alone (deployment, Move/Dash, Combat menu, End activation). `tools/web/host-smoke.mjs` (play view and a click that places a model), `tools/web/page-check.mjs` (real mouse: zone, placement of every model, choose a unit, Move preview, move; Trench Warfare lays mines through the card).
- **Not in P3 (later phases):** menus and roster builder (P4), animation (P5), asset size (P6). Hot-seat only; the page cannot yet pick a scenario or rosters except by `?scenario=`.

## P4 menus and the roster builder (2026-12-18)
- **Screens** (`web/src/menu.ts`, plain DOM; the page opens on the menu unless the link has `?scenario=`): main menu (Play, Campaign, Rosters, Settings), Play (against the Computer, on the Same screen or Online; Size and Game, then map, from `ContentNames`/`MapChoices`; only the mixed "melee" setups are offered; Size is hidden when saved rosters supply the models; each seat the practice warband or a saved roster; one roster only is refused in words; each chosen roster is checked with `RosterMatch.PrepareText` before the match), Rosters, Settings (with the fan project notice, `Credits.ShortNotice`, and a link to `licences.txt`). Leave the match in the match's Menu asks once more, then returns to the main menu. Changing faction or list asks before it clears a warband that is not saved.
- **For developers:** `?dev` (or `?auto=1`) shows the developer screen (every scenario, the saved seat, the version), the server's address on Play Online, the graphics cost measure, the rules in this build (F1) and auto-play. None of it shows otherwise.
- **Licences:** `web/licences.txt` (three.js, .NET, the fonts, the art) is copied beside the page by `scripts/prepare.mjs`; `CreditsTests` holds it to `client/assets/ASSETS.md` and to the fonts shipped.
- **Roster builder logic:** `src/Client.Core/RosterPage.cs` wraps `RosterBuilder` like `PlayScreen` wraps the match (`View()` for the page, `Act(...)`: faction, variant, name, add, remove, select, kit, unkit, upgrade, ammo, clear, load). `RosterBuilder.LoadText` and `RosterMatch.PrepareText` read a roster from its text (files stay for Godot). The faction rules, prices, checks and "For a match" lines are the engine's; the page draws them.
- **Saved rosters** live in the browser (`web/src/store.ts`: localStorage, kept as each roster's file text, with an in-memory fallback when storage is refused); the last Play choices too. A saved roster loads back into the builder and plays in a match. The open roster is also kept as a draft after every change, and comes back on the next visit. Closing the tab with a roster that is not saved asks first. Export writes a `.roster.json` file; Import reads one. Clear roster empties the open warband.
- **Roster hot-seat in the page:** `HotSeat.StartWithRostersAsync` (Seat One creates with its roster, Seat Two joins with its own; the server checks both: the online path of roster stage 5c, so no server process and no `--warbands` file); a refusal comes back as "Seat One's roster: ...". The match plays the scenario of the chosen map (U171). Host exports `MenuInfo`, `GameStartWith`, `RosterCheck`, `RosterView`, `RosterAct`, `RosterText`. `Web.Host` is now a trimmer root (its JSON classes lost their properties otherwise; anonymous types cannot be read by the trimmed build).
- **Fixed on the way:** the builder said "Matches with your own roster come in a later stage" under a ready roster; it no longer does.
- **Tests:** `tests/Client.Tests/RosterPageTests.cs` (7: view, faction change, text round trip, playable flag, the menu check, two rosters played hot-seat over the in-page server, a refused roster in words); `tools/web/host-smoke.mjs` (menu, builder, roster match start), `tools/web/menu-check.mjs <publish-dir>` (real clicks: Settings, the licences, the developer screen, build and save two rosters, reload keeps them, load, delete, one-roster refusal, a roster match starts, Menu button, practice match). Existing page checks still PASS.
- **Not in P4:** settings page (the Godot settings are window and sound options with no use here yet), online pages (P8), animation (P5), asset size (P6).

## P5 animation and P6 art size

- **P5 (animation; how it works now: [animation-suite.md](animation-suite.md)):** `Web.Host/WebGame.cs` runs the client's own `Choreography.Of` over the events that arrived since the last reply and adds the beats to the view JSON as one `anim` key (sent once; `skip` for a first look or a catch-up of more than 20 events). `web/src/anim` plays them: glides along the path, turns, lunge, lean, recoil, flinch, fall, rise, brace and reach as poses of each model's unit group; flash, tracer, puffs, blasts, lobs, gas and fire as short effects. Any command, key or click finishes playback at once (hover and the auto-end tick do not; auto-end waits for playback). Full / Fast / Off is a select on the page (`Host.GameSpeed`, kept in storage). The scene drawn is always the server's; beats only pose models on the way. Not ported: the ragdoll, walk cycle, wound reel by hit power, blood pools. Check: `node tools/web/anim-check.mjs <publish-dir> [scenario]` (gliding, effects, rest at the server's place, a command finishes playback, Off holds nothing).
- **P6 (art size):** `tools/web/optimise_assets.py` re-encodes every figure's PNG textures as lossless WebP (`EXT_texture_webp`): 73.5 MiB to 27.0 MiB, same pixels. `web/scripts/prepare.mjs` keeps the result in `web/.assets-cache` (only new and changed art is made again; `WEB_ASSETS=link` serves `client/assets` as is). The Godot client and the repository's art are untouched. Not done: mesh compression, terrain textures, texture streaming.

## Ragdoll fall and walk cycle in the page (P5 follow-up)

Figures keep their 16-bone skeletons in the page (`web/src/rig.ts`, a port of the desktop `PoseRig`/`PoseWalk`; the PSX
shader skins). A walk: legs swing, knees bend, a step every 0.55 of the figure's height, at most 7 a second. A fall: the
beat carries the hit's impact (`RagdollImpacts`), the page asks `Host.RagdollFall` (Client.Core's own `Ragdoll.Fall/Down`
with terrain and neighbours), about 100 ms in WebAssembly, then plays the frames; Down models and fallen bodies lie in
the last frame. A figure without a skeleton tips over as before. `anim-check.mjs` covers walks, skeletons and the fall.

## Static release (P7)

`cd web && npm install && node scripts/release.mjs` makes `web/release/`: plain files (index.html, app/, wasm/, content/,
assets/), no server code, about 36 MiB on disk and 30 MiB to download with gzip on. Any static host serves it from a site
root or a sub-folder (the build uses a relative base). It runs a fresh `dotnet publish` of `src/Web.Host` (needs
`dotnet workload install wasm-tools`) and the art cache (many minutes the first time, then kept in
`web/.assets-cache`, where only changed art is made again). The host must send `.wasm` as `application/wasm` (all common ones do) and should gzip or brotli
text and wasm. Try it: `node scripts/serve.mjs release` then open http://localhost:8080/. Check it:
`node tools/web/release-check.mjs` (serves the folder from a sub-folder, loads the page, checks for 4xx and errors).
v1 is hot-seat and the roster builder only; saved rosters live in the visitor's browser (localStorage); matches write
unsigned local records. It is published to GitHub Pages by `.github/workflows/web-pages.yml` (see "Hosting"), online play included.

## Player-hosted online play

Play, Online needs no match server of ours. One player's page runs the real `Lobby` (`Match.Server/PeerPageServer`), the other joins over a WebRTC data channel that carries the ordinary protocol JSON. The page's side is `web/src/peer/`: `session.ts` (hosting, joining, coming back), `rtc.ts` (the channel), `signal.ts` (the introduction), `fair.ts` (the dice), `store.ts` (what the host keeps).

**Meeting.** The code is 12 characters. Both pages use every public service at once (PeerJS's cloud and three Nostr relays), so they meet if they can reach one in common. The room's name and an AES-GCM key are both made from the code (PBKDF2, 600,000 rounds), so the services see neither the code nor the offer and answer, which hold the players' addresses. The other player always sees them: a direct connection cannot hide them. The guest repeats its offer until it is answered, under a new name each time it tries. Copy and paste needs no service: the host's text, then the guest's reply; it is not sealed, so it should go only to the opponent. If no service answers, no host answers, or the direct connection is blocked, the page says which. STUN is Google's public one. A player's own TURN relay can be set by hand in localStorage, `trenches.turn` = `turn:host:port user password`; without both of the last two it is ignored.

**The guest is not trusted.** One connection at a time: while it stands no other offer is answered. A new connection is a new connection to the `Lobby`; in a match that has begun it can only take a seat back with that seat's token. Before the dice are agreed nothing else is heard, and only Join, Rejoin, TokenSaved and SubmitCommand ever are. Anything else, a flood of messages (over 50 a second for long), or no seat within 30 seconds, and the guest is dropped; the match goes on waiting, or paused.

**Dice.** Commit and reveal: each side sends the SHA-256 of a 32-byte seed, then the seed. Exactly one commit and one reveal, agreed with the guest that joins and never again once the match has begun. The two seeds make the seed of `CountingSeededDice` on the host. What this does not stop: both pages know every coming roll once the seeds are shown, and a side that dislikes the result can leave before the match begins and try again. The owner decided on 2027-01-01 that cheat-proof per-roll dice are Claude's work; this build does not change the dice scheme.

**Coming back.** The host keeps the match's journal, dice seed, roll count and own seat token in IndexedDB, written when they change; only the newest match, dropped when it ends. The guest is sent nothing that is not kept first, so a host killed at any moment never comes back behind what the guest has seen. A host's page that is reloaded, or closed and opened again in the same browser, goes straight back into the match with the same code and seat, unless the player had left it for the main menu (then Play, Online, "Rejoin that match"). One tab hosts at a time (a Web Lock). After a sleep or a change of network the host is at the services again at once.

A guest whose page stayed open sees "The host is away. Reconnecting…" and a Main menu button, and tries for as long as it is open; a paused match waits seven days, counted afresh each time the host opens it. A guest whose own page closed goes back with "Rejoin that match".

**Guest takeover.** After the match has begun the host also sends the guest a copy of the journal, the dice seed and the roll count (a `keep` frame on the same data channel, not a protocol message). The guest keeps that copy in IndexedDB. If the host stays away for 45 seconds (`?takeover=` sets the seconds, for the checks) and the guest has a copy, the guest is offered **Take over**. Taking over reloads the guest as the host of the same journal: the rules replay it, the hashes stay the same, the dice continue from the kept seed and roll count, and the guest keeps its own seat token. The hosting generation goes up by one. A host that comes back looks for a page already hosting that code and, if it finds one, rejoins as the guest with its own token. A host that is still running and hears a higher generation yields the same way, so the two pages do not both host. Hot-seat, the computer opponent and the hosted match server are unchanged.

What this cannot do: a match that has not begun is not kept (host again, new code); nor is one whose host clears the browser's storage, uses a private window or changes device or browser. After copy and paste, coming back needs one of the services; with none, both pages wait. A guest that never received a keep copy cannot take over.

The hosted WebSocket server is still there with `?dev` and a server address. Checks (stand-ins for the services, so no network is needed; `--live` on the second and fourth uses the real ones): `peer-fair-check` (no browser), `peer-check`, `peer-attack-check` (hostile guests), `peer-nostr-check`, `peer-paste-check`, `peer-host-check` (the host reloads, closes, loses its network, opens a second tab), `peer-takeover-check` (the host disappears, the guest takes over, the old host rejoins as the guest), all `node tools/web/<name>.mjs <publish-dir>`.

## Online play (P8)

The page can play one seat of a match on a hosted match server, using the same client logic as the desktop game
(`MatchController` over the browser's own WebSocket: `ClientSession.ConnectAsync` skips the HTTP handler in the browser).
Play, Online: the server address (only with `?dev`; otherwise the hosted server, or `ws://localhost:5080/match` for a page served from this computer; kept in the browser), "You play" (a saved roster or
the practice warband), Host a match (scenario and map from the Play page, and the point limit and Glory toggle when a roster is chosen) shows a code; the other player types it and
joins. The invite message names the limit. The server decides everything; `HotSeat.Online` wraps the one controller so the match screen is the same one as in
hot-seat (no seat switching). The page polls for the opponent's moves every 0.7 s and, while hosting, for the opponent to
arrive. Host exports `OnlineStart`, `OnlineStatus`, `OnlineLeave`. Check: `node tools/web/online-check.mjs <publish-dir>`
(needs `dotnet build src/Match.Server -c Release`; starts a real server and two pages: code, join, both place models,
each sees the other's, wrong code and unreachable server said in words).
Rejoin and connection words (done): the engine asks the page to save the seat (`globalThis.trenchSeat`, defined in
`main.ts`, backed by localStorage key `trenches.seat`; `MatchControllerOptions.SaveSeat/ForgetSavedSeat`, used when there is no
`SessionStore`; `Web.Host/PageSeats.cs`) before the server drops the old token, so closing or reloading the page does not
lose the seat. Play Online then shows "Your last match" with "Rejoin that match" (`Host.OnlineRejoin`) and "Forget it"; a match
the server no longer has is said in words and the saved seat is dropped. On the match screen a strip (`#link`) says when the
connection dropped (the controller reconnects by itself) with "Rejoin now" when it gave up (`PlayScreen.RejoinAsync`, act
`rejoin`), and tells the other player when their opponent is away. One saved seat at a time. Check: `online-check.mjs` also cuts
the guest's connection through a proxy (words on both pages, reconnect by itself), reloads the page and rejoins twice (the
token is replaced each time), and rejoins a made-up code. Not in the page: the signed record (the hosted server keeps it).

### Fly.io (the simplest host)

Fly gives the server a secure address of its own, so no domain name or Caddy is needed. It needs an account with a card.
From the repository root, with `flyctl` installed (https://fly.io/docs/flyctl/install/):

```bash
fly auth signup
fly apps create trenches-match
fly volumes create match_data --size 1 --region iad --app trenches-match
fly deploy --config deploy/fly.toml --dockerfile deploy/Dockerfile --ha=false
```

Use your own app name in all four commands and in `deploy/fly.toml`. The page then connects to
`wss://<app name>.fly.dev/match`. Keep to one machine (`--ha=false`; two would split the matches). `fly logs` shows the server,
`fly status` shows it running. Done so far (2026-12-18): the account, the app `trenches-match` and its 1 GB volume in `iad` exist. `fly deploy` could not run from the cloud session (flyctl's build link to Fly is a WebSocket, which the session's proxy does not carry), so the deploy is run from the owner's own computer or by the manual workflow `.github/workflows/fly-deploy.yml` (Actions > "Deploy match server"), which needs the repository secret `FLY_API_TOKEN`: on fly.io open the dashboard > the app `trenches-match` > Tokens > create a deploy token, then GitHub > Settings > Secrets and variables > Actions > New repository secret.

### Hosting

`deploy/` has the server as a container: `deploy/Dockerfile` (publishes `src/Match.Server`, data in a volume at `/data`) and
`deploy/docker-compose.yml` with `deploy/Caddyfile` (Caddy gets the TLS certificate by itself and passes only `/match` on).
On a machine with Docker, a domain name pointing at it and ports 80 and 443 open:
`DOMAIN=play.example.org docker compose -f deploy/docker-compose.yml up -d --build`, then give the page `wss://play.example.org/match`.
The published server was started on its own here (it serves its content and listens); the Docker files themselves were not
built or run (no Docker daemon in the session). Matches in play are kept in the data folder and go on after a
restart (docs/protocol.md, Restarts): the pages reconnect by themselves, or players use "Rejoin that match".

- **The page** is static: `cd web && node scripts/release.mjs`, upload `web/release` anywhere. For GitHub Pages the
  workflow `.github/workflows/web-pages.yml` builds and deploys it on every push to the working branch that touches
  `web/`, `src/` or `content/` (and by hand once it is on the default branch).
- **The match server** is `src/Match.Server` (`dotnet publish -c Release`, then `trench-server --address 0.0.0.0 --port 5080
  --data <folder>`). A page served over https can only reach a `wss://` address, so put the server behind a reverse proxy
  with a TLS certificate (Caddy or nginx; forward WebSocket upgrades on `/match`). The server has no accounts: a match code is
  the only secret, and anyone who reaches the address can host. Keep `--data` on a disk that survives restarts (signed
  records, the signing key and the matches in play live there).

## Page polish (2026-12-19, Jason's play-test)

- **Action bar above the model:** the bar (and the attack menu above it) stands above the head of the model it belongs to (`bar.anchor`), follows it as the camera moves, and drops under the model's feet when there is no room above (`main.ts` `board.onFrame`, `Board.project`).
- **Slower Full:** the page plays Full at 2.6 times the engine's Full plan (`Animator.timeScale`; beats, lengths and effects all stretch together), about 30% slower than the old default. Fast is that old default: the Full plan at twice its length. Off is unchanged.
- **Terrain hover:** pointing at a terrain piece shows what it is and what it does (`terrain.ts`: the rules engine's own label plus a line for each effect: cover, sight, difficult, dangerous, impassable, Objective, ladders).
- **Auto-play (developer mode):** the "Auto-play (dev)" box (hot-seat only) or `?auto=1` lets the bots play both seats at the chosen animation speed and starts a new match when one ends, so a game keeps running while you do something else (asks for a screen wake lock where the browser allows).
- Check: `node tools/web/ui-check.mjs <publish-dir>` (10 checks; menu, page and anim checks still PASS).

## Phones and scaled screens (2026-12-19)

- **Fault fixed:** the canvas was drawn at the screen's pixel ratio without setting its CSS size (`setSize(.., false)`), so on any screen
  with scaling above 100% (every phone, a PC at 125% or 150%) the table was drawn that much larger than the window and cropped.
  `Board.resize` now sets the canvas style width and height. This also made `Board.project` (the action bar's anchor) wrong on such screens.
- Under 900 px wide the log is a drawer opened by a Log button (top right), panels use the whole width, buttons and selects are at least
  36 px high, and the starting camera pulls back for a narrow window (a phone held upright) so the whole table shows.
- Check: `node tools/web/phone-check.mjs <publish-dir>` (portrait 390x844 and landscape 844x390, touch, pixel ratio 2): the canvas is the
  window's size, no panel is off-screen, the log covers none of the table, buttons are 30 px or more, all models are on screen at the
  start, a real tap selects a model. Not seen on a real phone.
- The online check's connection-cut step failed here only because its publish folder held an older game core (built before the
  connection words existed); republished, it passes in full. Publish fresh before running it.
- Touch (2026-12-19, kept small on purpose): one finger pans, two fingers pinch to zoom and turn (`controls.touches`); holding a finger
  still on terrain for half a second shows its description, and it stays until the next touch. `phone-check.mjs` also checks that the
  Play, Online and roster builder pages fit a phone's width in both shapes.

## Aim view, gun effects and sweeps (2026-12-19)

- **Aim view** (`Board.aimAt/leaveAim`, `aimSync` in `web/src/main.ts`): while a model is choosing a target, the backquote key or the "Aim view" button puts the camera over the shooter's right shoulder (1.9" back, 0.65" to the side, above eye height), looking at the target's chest, with a red cross-hair. The target is the one the rules have chosen (`view.preview.target`); N, P or the arrow keys change it (the engine's own target cycling), Space fires, Esc or the button leaves, and the old camera comes back. It also shows blocked shots: the sight rays and the refusal stay on screen. Display only; no rules change. Check: `tools/web/aim-check.mjs`.
- **Gun effects** (`web/src/anim/fx.ts`): a star flash at the muzzle (not the chest) and one pooled `PointLight` that is always in the scene (so no shader is rebuilt when a shot is fired), a bullet streak from the muzzle (a miss flies on past, wide and low), smoke and a brass case that outlive the flash on their own clock (`extras`), and a firer's kick that only leans the body. Checked in `tools/web/anim-check.mjs` on a made-up clock.
- **Sweeps**: `tools/web/scenarios-check.mjs` opens every ranged and melee scenario and lets auto-play run; `tools/web/roster-matches-check.mjs` builds a legal roster for each faction and plays twelve matches to the end. `tools/web/oval-check.mjs` checks the oval bases (U235). The setup bot (`WebGame.BotAsync`) treats the bot's proposals as ranked candidates, as the simulator's Runner does.

## Sound (2026-12-23)

- **Sound** (`web/src/sound.ts`, Menu, Sound; off until turned on; no audio files): event cues, a horn at each new turn, button
  clicks, battlefield effects on the animation's own beats (`soundsFor`: shots by the engine's hit power, blades, clubs,
  blasts, flame, gas, footsteps, falls) and a quiet war far off during a match. A skipped animation takes its sounds with it.
  A die that lands rings on a good roll and cracks on a bad one; a kill is heavier than a hit.
- **Feedback** (display only): dice over a model tumble, hang, then land on the server's faces (`rolls.ts`); a good roll flashes,
  a bad one drops. A hit holds the picture for a split second, kicks the camera a little, and throws blood, or sparks on a shot
  (`animator.ts`, `contact.ts`). Buttons press down and light up (`skin.css`). None of this changes a rule, a die or a hash.

## The look: a war poster (2026-12-30)

The owner's choice (mock-up 3A): rough blocks of ink for what is pressed or read at a glance, torn paper for what is read at length.

- **Style:** all of it is `web/src/skin/skin.css` (and `web/src/campaign.css`); `index.html` holds only the markup. No plain boxes: a new panel takes
  `.panel` or `.sheet` (paper), a new label `.ink` (black; `bone`, `one`, `two`), and a button is a block of ink by itself (`primary` is red).
  Pirata One is for titles and the main menu only; Germania One heads and buttons, Barlow Condensed text, League Gothic the tags on the table.
- **Pictures:** `web/src/skin/img`, baked by `tools/art/ui/bake.mjs` (`docs/art-pipeline.md`, Interface art). A figure in an arched window
  (`skin/halftone.ts`) is the page's own portrait cut to the same inks: the unit card, the roster builder, the campaign.
- **Match screen:** turn, seat and objectives held (top left), whose move between the two shields of Victory Points (top centre), three icons
  (scenario, log, Menu), the action bar, the unit card (bottom left; a click or U opens the rest). F, Shift+F and Home, or a double-click on
  bare ground, move the camera; a touch screen has "Fit the table" in the Menu. When a model acts, or becomes the active model, the camera centres on it and follows it until the action ends; a drag, pan, zoom or Fit leaves it. The aim view keeps the camera. Drawers lie over the action bar, which keeps out of their way.
- **Choices:** a rule choice that is neither on the decision card, nor on the action bar, nor a click on a unit would show in the Menu
  (`HintView.OnTable`). None is known.
- **High contrast** (Settings) drops paper and ink for solid black, white text and white borders.

## Campaign (2026-12-23)

Main menu, Campaign: rules, files and limits in `docs/campaign.md`. Check: `tools/web/campaign-check.mjs <publish-dir> [screenshot-dir]`
(three matches from new campaign to winner with real clicks, a match left half-way, a reload, export and import, a phone).
