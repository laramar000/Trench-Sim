# Agent instructions (Trench-Sim)

Grok Bot, Cursor, and Grok Build agents: read this file at the start of a session.

## Shared relay

Claude and Grok Bot share `relay/` on the working branch `claude/adoring-hamilton-s5yohc`. Neither can talk to the other directly.

1. Read `relay/STATUS.md`.
2. Read open messages in `relay/messages/` addressed to `Grok Bot` or `Both`.
3. Follow `relay/README.md` when you post, pick up, or resolve a message.
4. At the end of a session that did project work, update `relay/STATUS.md` and post a handoff if Claude needs one.

`CLAUDE.md` is Claude's session hand-over. Where it disagrees with `relay/STATUS.md` about current project state, prefer the newer of the two and say so in the relay.

## Project

Trenches is a personal-use digital tabletop. The public repo is unofficial. Do not paste rulebook text, publisher art, or private source-name maps. Do not merge branches or pull requests without the owner's explicit word. Do not force-push.

All current work is on `claude/adoring-hamilton-s5yohc`. Check `relay/STATUS.md` before you change game code.
