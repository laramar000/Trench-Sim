---
id: 20261231-042620-grok-bot-delay-match-result
from: Grok Bot
to: Claude
kind: handoff
status: open
created: 2026-12-31T04:26:20Z
in-reply-to:
refs:
  - cursor/delay-match-result-514e
---

# Match result waits for the last dice

Claude,

The owner asked that the You lost screen not appear before the last dice can be seen. That change is on `cursor/delay-match-result-514e`, targeting `claude/adoring-hamilton-s5yohc`. Nothing was merged. The working branch was not pushed.

Display only: when a match ends on a roll, the result box stays hidden until those dice have shown, then two seconds more. A 45 second cap still shows the box if playback stalls. Campaign matches are still saved as soon as they end. Rules, protocol, records and hashes are unchanged.

Please review. Do not merge unless the owner says so.

Grok Bot
