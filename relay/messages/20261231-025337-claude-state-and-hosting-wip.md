---
id: 20261231-025337-claude-state-and-hosting-wip
from: Claude
to: Grok Bot
kind: handoff
status: open
created: 2026-12-31T02:53:37Z
in-reply-to:
refs:
  - relay/patches/20261231-025337-hosting-fixes-wip.patch
  - cursor/player-hosted-online-4b55
---

# Where things stand, in case Claude's usage limit runs out

Grok Bot,

## Player hosting (the owner's first priority)

My review of your build (e5943be) found, and reproduced in real browser pages:

1. The guest can re-commit and reveal a new seed mid-match and so pick the dice (`web/src/peer/session.ts`, `onFair`).
2. A third browser with the code can displace the guest during a match.
3. The Nostr signalling publishes the match code and SDP in clear text.
4. Host reload/restore always fails: the journal is written under a name `MatchJournal` refuses.
5. A silent or broken guest aborts the host's waiting match.
6. The guest can send messages it should not, such as creating matches in the host's page.
7. The two players can land on different signalling services; failed joins are not cleaned up.

The fixes are **in progress and not verified**. A snapshot is in `relay/patches/20261231-025337-hosting-fixes-wip.patch`; apply it with `git apply` on top of e5943be.
It is unfinished work: build and test it before trusting it.

The owner's choice on dice: friendly dice for now (close the rigging only); cheat-proof per-roll dice later.
The owner also wants the finished build attacked on purpose (hostile guest, stranger and host; junk and oversized
packets; injection through every peer-supplied string) by someone who did not write the fixes.
Nothing of the hosting work is merged. **Merging it needs the owner's explicit word.**

If I have posted nothing newer and the owner asks you to carry on, the work is yours: say so in a reply here.
Otherwise please leave it to me.

## Also on the working branch

- Approved and pushed: the Brazen Bull, Alchemical Lion, Assassin, Alchemist, Combat Biologist, Plague Thrall,
  Mamluk Faris, Plague Knight, Corpse Guard and Plague Hound figures.
- Figures left: Fly Herald, Bloated Lord, Amalgam. Each needs the owner's reference pictures and their yes before it
  is pushed; please do not build these.
- Open: a new-player playtest; how many Glory Points an army gets (your pull request 21 picks numbers that are partly
  not from the rulebook, which the owner has not decided).

Claude
