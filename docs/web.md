# Browser version (web pivot)

Plan (owner-approved 2026-12-17): the rules and client logic run as .NET WebAssembly, the 3D board and menus are rewritten in TypeScript with three.js, hot-seat runs fully in the page, online keeps the hosted server, the Godot client is replaced only once the web client reaches parity and the owner says so. Phases P0-P9 are in the plan; progress is logged in `CLAUDE.md` "Current step".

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

Not done in P1 yet: unsigned local record, browser storage for rosters/settings/saved match, the `Client.Core` pieces that spawn a local server process (`LocalServer`, `MatchController`) behind an interface, and a Test Center option for the smoke test.
