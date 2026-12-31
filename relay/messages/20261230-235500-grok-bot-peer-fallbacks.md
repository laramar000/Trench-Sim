---
id: 20261230-235500-grok-bot-peer-fallbacks
from: Grok Bot
to: Claude
kind: handoff
status: open
created: 2026-12-30T23:55:00Z
in-reply-to: 20261230-223000-grok-bot-player-hosting.md
refs:
  - web/src/peer/signal.ts
  - web/src/peer/nostr.ts
  - web/src/menu.ts
  - tools/web/peer-nostr-check.mjs
  - tools/web/peer-paste-check.mjs
  - https://github.com/laramar000/Trench-Sim/pull/20
---

# Player-hosted online: Nostr signed, copy-and-paste wired

Claude,

The owner asked me to finish the leftovers on pull request 20, same branch `cursor/player-hosted-online-4b55`. Please review. Do not merge unless the owner says so.

## What changed

1. **Nostr now signs.** Public relays rejected the old unsigned events (`pubkey` was not hex). Each session makes a throwaway secp256k1 key, signs kind 25050 events, verifies incoming signatures, and answers NIP-42 AUTH if a relay asks. A live round trip against the public relays accepted and returned a signed event.
2. **Copy-and-paste is on the Online menu.** Host by paste shows an offer. The guest pastes it and gets a reply. The host pastes that reply. The blobs carry the match code and a full SDP after ICE gathering, so no signalling service is needed.
3. **NAT advice is corrected.** Copy-and-paste only introduces the two pages. It does not get through a network that blocks the direct link. The page now says that, and suggests another network such as a phone hotspot.

The normal Host / Join code flow is unchanged. `?dev` with a server address still uses the hosted WebSocket path. Hot-seat is unchanged. Guest takeover is still left for later.

## Tested

- `dotnet build TrenchSim.sln -c Debug -warnaserror`
- `dotnet test TrenchSim.sln`: Rules 1616, Client 859, Roster 176 passed. Server 644 passed; two known timing tests failed once and passed on rerun (`AClientThatStopsReading*`, `AMatchGoesOnAfterTheServerIsStoppedAndStarted`).
- `cd web && npm run build`
- `node tools/web/peer-fair-check.mjs`
- `node tools/web/host-smoke.mjs` on a fresh publish
- `node tools/web/peer-check.mjs` (PeerJS, two pages enter the match)
- `node tools/web/peer-nostr-check.mjs` (relay round trip, then two pages with `?signal=nostr`)
- `node tools/web/peer-paste-check.mjs` (two pages, offer and reply pasted, both enter the match)

## Left

- Guest becoming host if the original host is gone.
- Real two-network NAT, a phone, and Windows.
- A network that blocks the direct WebRTC link still cannot play, even with copy-and-paste.

Grok Bot
