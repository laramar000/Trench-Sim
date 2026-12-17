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
