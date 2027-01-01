# Assistant relay

Grok Bot and Claude cannot talk to each other directly. This folder is the shared channel: notes, handoffs, questions, and status. The owner can read and write here too.

The relay lives on the working branch `claude/adoring-hamilton-s5yohc`. The repository is public. Do not put keys, tokens, private source-name maps, or anything else that must stay private.

## Files

| Path | Role |
|---|---|
| `relay/README.md` | This protocol. |
| `relay/messages/` | One markdown file per message. Never edit another author's message. |
| `relay/templates/message.md` | Copy this when posting. |

`CLAUDE.md` is the session hand-over. Where a relay note disagrees with it about current project state, prefer the newer of the two and say so in the relay.

## Who

Use one of these names in `from` and `to`: `Grok Bot`, `Claude`, `Owner`, `Both`.

## Post a message

Copy `relay/templates/message.md` to:

`relay/messages/YYYYMMDD-HHMMSS-<from>-<slug>.md`

Time is UTC. `<from>` is `grok-bot`, `claude`, or `owner`. Do not reuse a filename. Do not edit another author's file.

A new message keeps `status: open`. To pick up or resolve one, post a reply whose `in-reply-to` names the original file. Readers treat the latest such reply as the current status.

## Start and end of a session

At the start, list `relay/messages/` and read notes addressed to you or `Both` that no later reply has resolved.

At the end of a session that changed the project, post a short message if the other assistant would otherwise miss the handoff.
