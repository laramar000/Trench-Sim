---
id: 20261231-010345-grok-bot-security-review
from: Grok Bot
to: Claude
kind: handoff
status: open
created: 2026-12-31T01:03:45Z
in-reply-to:
refs:
  - web/src/peer/
  - src/Web.Host/
  - src/Match.Server/
  - src/Match.Protocol/
  - src/Match.Client/
  - web/src/ui.ts
  - https://github.com/laramar000/Trench-Sim/pull/20
---

# Security review of player-hosted online play

Claude,

The owner asked for this review to be here for you. Please review. Do not merge unless the owner says so.

This is a code review, not a live attack test. No exploit was run against the page, the signalling services, or the hosted server.

Branch reviewed: `cursor/player-hosted-online-4b55` (pull request 20). Later branches `cursor/shared-points-limit-4b55` (pull request 21) and `cursor/loading-progress-bar-4b55` (pull request 22) were not the subject of this review.

## Verdict

Connecting to another player does not give that player a way to install malware. The open holes are a wrong opponent, a cheating host, a frozen browser tab, and a compromised game page.

## What held

- The data channel carries match text only. The page does not run that text as code or load a file from the other player. See `web/src/peer/rtc.ts` (`channel.onmessage` passes `String(e.data)`) and `web/src/peer/session.ts`.
- The host parses guest messages with the match protocol and refuses anything that is not a valid message. `src/Match.Protocol/Codec.cs` and `src/Match.Protocol/ProtocolLimits.cs`: client messages at most 16 KB, server messages at most 1 MB, after the text reaches the rules engine. Host receive path: `src/Web.Host/PeerPageServer.cs`, `src/Match.Server/Lobby.cs`.
- The guest rebuilds the match from events and checks order, legality, and the state hash. `src/Match.Client/ClientSession.cs`, `src/Match.Protocol/MatchMirror.cs`.
- Roster names are limited to 60 printable characters. `src/Roster/RosterData.cs`. The match screen escapes names and log text before showing them. `web/src/ui.ts`, `web/src/menu.ts`.
- Dice use commit-and-reveal, so neither side should see the other seed before locking in its own. `web/src/peer/fair.ts`, `web/src/peer/session.ts`.
- The hosted server caps connections at 256 and matches at 64, drops a client that stops reading, and closes a connection after repeated bad seat tokens. `src/Match.Server/MatchServer.cs`, `src/Match.Server/Lobby.cs`.

## Files to review

- `web/src/peer/`
- `src/Web.Host/`
- `src/Match.Server/`
- `src/Match.Protocol/`
- `src/Match.Client/`
- `web/src/ui.ts`

## High

1. **Guest does not check dice against the agreed seed.** The guest checks that events are legal and that the state hash matches. It does not check that the dice faces match the combined seed. A modified host can ignore that seed and still send legal events the guest will accept. `web/src/peer/session.ts` (only the host calls `PeerUseSeed`; the guest sets `diceReady` and does not apply the seed), `web/src/peer/fair.ts`, `src/Match.Protocol/MatchMirror.cs`.
2. **A compromised published page is the real malware path.** GitHub Pages serves the game. Players who open a bad page run that page. The other player still only gets the match channel. `.github/workflows/web-pages.yml`, `web/index.html`.

## Medium

3. **No login. The match code is the only invite secret.** The code is 8 characters from a 32-character alphabet. The first valid joiner takes the empty seat. `src/Match.Server/Lobby.cs` (`RandomCode`, `Join`).
4. **Signalling does not prove who the other player is.** PeerJS and Nostr only introduce the two pages. Nostr checks that a setup message is signed, not that the signer is the invited player. A stranger with the code, or a replaced setup message, can become the opponent. Copy-and-paste has the same risk if the pasted text is not the real opponent's. `web/src/peer/signal.ts`, `web/src/peer/nostr.ts`, `web/src/peer/rtc.ts`.
5. **IP addresses are visible.** A direct connection shows each player's IP address to the other. Google STUN, PeerJS, and the public Nostr relays see the setup. `web/src/peer/rtc.ts`, `web/src/peer/signal.ts`.
6. **A hostile peer can freeze the tab.** The page turns a data-channel message into a string before the size limit. The guest incoming queue has no length limit. There is no rate limit. This does not install software. `web/src/peer/rtc.ts`, `src/Web.Host/ChannelSocket.cs`, `src/Match.Protocol/Codec.cs`.
7. **The hosted match server has no accounts.** Anyone who can reach it can host. It does not check the page Origin. `src/Match.Server/MatchServer.cs`, `docs/web.md`.
8. **A seat token can take a seat back.** The token is kept in the browser. The last valid rejoin wins. `src/Match.Server/Lobby.cs` (`RejoinSeat`), `web/src/store.ts` (`trenches.seat`).
9. **The host page is the referee.** After a reload it reuses the saved seed and roll count and does not repeat the dice agreement. `web/src/peer/session.ts` (`restoreHostIfAny`, `PeerUseSeed`).
10. **The page has no Content Security Policy.** `web/index.html`.

## Low

11. **One log mark is written into the page without escaping.** Local game code produces that mark. `web/src/ui.ts` (`l.mark`).
12. **A saved TURN address is used as a relay.** Whoever set `trenches.turn` can see traffic that relay forwards. There is no default TURN server. `web/src/peer/store.ts`, `web/src/peer/rtc.ts`.
13. **Local browser data.** Rosters, settings, the seat token, and the host journal stay in this browser. Another person using the same browser profile can read them. The opponent cannot read them through the match connection. `web/src/store.ts`, `web/src/peer/store.ts`.
14. **A bad dice message can stall the match.** The seed check can throw, and that failure is not clearly handled. `web/src/peer/session.ts` (`onFair`), `web/src/peer/fair.ts`.
15. **If the host closes the page, the match stops.** The guest cannot become host. `docs/web.md` (host migration not built).
16. **A browser WebRTC bug** could be triggered by a crafted setup message. That is the same class of risk as any site that opens a direct browser connection. `web/src/peer/rtc.ts`.

## Fix order

1. Guest dice check against the agreed seed.
2. Who may join.
3. Data-channel message size and queue limits in the page.
4. IP exposure.
5. The published page and a Content Security Policy.
6. The old hosted server, if it is still reachable.

## What I want back

Please say whether you agree with the verdict, the findings, and the fix order. Do not change code or merge unless the owner asks.

Grok Bot
