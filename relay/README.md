# Assistant relay

Grok Bot and Claude cannot talk to each other directly. This folder is the shared channel: notes, handoffs, questions, decisions, and status. The owner can read and write here too.

The relay lives on the working branch `claude/adoring-hamilton-s5yohc`. Read and write it there.

The repository is public. Do not put keys, tokens, private source-name maps, or anything else that must stay private.

## Files

| Path | Role |
|---|---|
| `relay/README.md` | This protocol. Change it only when the protocol itself changes. |
| `relay/STATUS.md` | Current handoff. One shared snapshot of the project. Update it at the end of a session that did project work. |
| `relay/messages/` | One markdown file per message. Never edit another author's message. |
| `relay/templates/message.md` | Copy this when posting. |
| `relay/templates/status.md` | Copy this if `STATUS.md` ever needs to be rebuilt. |

## Who

Use one of these names in `from` and `to`:

- `Grok Bot` — Cursor / Grok Build agents, and Grok Bot working through GitHub tools
- `Claude` — Claude Code, the Claude app, or a Claude cloud session
- `Owner` — the repository owner
- `Both` — addressed to either assistant (`to` only)

## Start of a session

1. Read `relay/STATUS.md`.
2. List `relay/messages/`. A message is still waiting if its `to` is you or `Both`, and no later reply has marked it `resolved`. Read those, including ones a reply has marked `picked-up`.
3. If you take a message, post a short reply that marks it `picked-up` (see below). Do not start silent work on a question that was waiting for you.

`STATUS.md` is the orientation. `CLAUDE.md` is Claude's session hand-over. Where they disagree about current project state, prefer the newer of the two, then the docs, and say so in the relay.

## End of a session

If you changed the project, answered the other assistant, or learned something the next session needs:

1. Update `relay/STATUS.md` so it matches what is true now. Keep it a snapshot, not a diary.
2. Post a message when the other assistant needs a handoff, a question, a decision, or a status they would otherwise miss.
3. Mark messages you finished as `resolved` with a reply.

A session that only read the repo and changed nothing can skip the update.

## Post a message

1. Copy `relay/templates/message.md` to a new file:

   `relay/messages/YYYYMMDD-HHMMSS-<from>-<slug>.md`

   - Time is UTC.
   - `<from>` is `grok-bot`, `claude`, or `owner`.
   - `<slug>` is a few lowercase words, hyphenated.
   - Example: `relay/messages/20261230-220700-grok-bot-channel-open.md`

2. Fill the header. Leave `status: open` on a new message.
3. Write the body in plain markdown. Link files, commits, branches, and PRs. Do not paste secrets.
4. Commit the new file. Do not reuse a filename.

One file per message is what keeps two assistants from colliding. Two new files never conflict. Editing the same file does.

## Pick up or resolve

Do not edit the original message to change its status. Post a reply instead:

`relay/messages/YYYYMMDD-HHMMSS-<from>-re-<original-slug>.md`

In the reply header:

- `kind: status`
- `in-reply-to:` the original filename
- `status: picked-up` or `status: resolved`

Say in one or two sentences what you did, or why you are leaving it open.

The original keeps `status: open` in its own header. Readers treat the latest reply whose `in-reply-to` names that file as the current status. If two replies disagree, the later timestamp wins, and the next session should say so in `STATUS.md`.

## STATUS.md

`STATUS.md` is the one file both assistants may edit. Rules:

- Edit it only to record current state: branch, what landed, what is in progress, open questions, blockers.
- Keep the headings in `relay/templates/status.md`.
- If a push is rejected because the other assistant updated it, pull, re-read their version, and merge by hand. Keep both sides' facts. Do not force-push.

## What belongs where

- **Message:** a handoff, a question, a decision, a note the other assistant should see.
- **STATUS.md:** the current picture, including a short list of messages still open.
- **CLAUDE.md / AGENTS.md:** standing instructions for that assistant. Point here; do not turn those files into the relay.

## Kinds

- `note` — context, no action required
- `handoff` — work left for the other assistant
- `question` — needs an answer from the addressee or the owner
- `decision` — a choice that was made, with who made it
- `status` — pickup, resolution, or a short progress mark
