# Match records, version 1

Every match that started is written to disk as a signed record when it ends. A record is for checking a result afterwards. It is never used to put a match back into play: a restarted server goes on with a match from its own private journal (below), never from a record.

Code:
- `src/Match.Protocol/MatchRecord.cs`: the format, signing and key ids.
- `src/Match.Protocol/RecordVerifier.cs`: the verifier. It reads untrusted bytes and never throws.
- `src/Match.Server/RecordStore.cs`, `RecordWriter.cs`, `DurableFile.cs`, `ServerData.cs`: the server's data folder, durable writes and recovery.
- `src/Match.Server/MatchJournal.cs`: the journal of a match in play, and reading it back.
- `src/Match.Cli/Verify.cs`: `trench-cli verify`.

## What a record proves, and what it does not

A record that verifies as `Completed` proves two things:
- the holder of the signing key wrote it, unchanged since;
- every event follows the rules from the recorded setup and the recorded dice, and each hash matches.

**It does not prove the dice were fair.** The server rolls every die and holds the key, so a dishonest server could choose its dice and sign the result. There is no commit-reveal scheme in M6. A record is only as trustworthy as the person who runs the server.

## Format

One JSON object, UTF-8, at most 16 MiB and 100,000 events:

```json
{"format":"trench-sim.match-record","recordVersion":1,"body":{...},
"signature":{"alg":"ES256","keyId":"sha256:<hex>","value":"<base64url>"}}
```

- **body**: `matchId`, `code`, `createdAt`, `closedAt`, `engine`, `scenario`, `contentFingerprint`, `events` and `result`,
  and since trench-maps stage S5 the optional `map` and `mapHash` (left out when null, as in every earlier record).
  - `engine`: `rulesVersion` (`1.1`; `1.0.2` before 2026-12-08), `stateHashVersion` (5), `replayCompatibility` (4 since rules 1.1; 3 from U124; 2 before), `protocolVersion` (2) and `build` (the git commit the server was built from).
  - `events`: every event as `{seq, event, hash}`, in the protocol's wire form. The first is `MatchCreated`, which holds the whole setup.
  - `contentFingerprint`: `sha256:` and the SHA-256 of the setup. `--content` compares it with a content folder.
  - `map`: the id of the server's map file the match was played on, when the layout is one of them. `mapHash`:
    `sha256:` and the SHA-256 of the setup's battlefield and Objectives; the verifier refuses a record whose
    `mapHash` does not match its setup (`BadSetup`).
  - `result`: `{kind, events, hash, winner, reason, seat}`. `kind` is `Completed`, `Aborted` or `Unrecorded`.
- **signature**: ECDSA P-256 with SHA-256. The 64-byte signature is in IEEE P1363 form, encoded as base64url.
  - The signed bytes are `trench-sim.match-record\n1\n<keyId>\n` followed by the body exactly as it appears in the file, byte for byte.
  - `keyId` is `sha256:` and the hex SHA-256 of the public key's SubjectPublicKeyInfo.

## Verdicts

`trench-cli verify <record.json> [--key <public.pem>]... [--content <folder>] [--quiet]` checks a record offline, without connecting to anything; `--quiet` prints only the verdict line. It trusts only keys given with `--key` and the `*.pub` files in `~/.trench-sim/trusted-keys/` (or `$TRENCH_SIM_HOME/trusted-keys/`). It never trusts a key named inside the record.

| verdict | exit | meaning |
|---|---|---|
| `Completed` | 0 | Signed by a trusted key, and every event replays with matching hashes to a `MatchEnded` that agrees with the result. **Only this verdict counts as a finished match.** |
| `Aborted` | 10 | Signed and replays, but the match stopped before the rules ended it (expired rejoin, fault, or a shutdown with nothing kept). Not a draw or a victory. |
| `Unrecorded` | 11 | Signed stub: the server stopped before it could write this match's record and could not go on with the match. No result. |
| `Invalid` | 20 | The record is damaged or forged: bad signature, malformed JSON, broken setup or sequence, an illegal event, a hash mismatch, or a result that does not match the events. |
| `Unverifiable` | 30 | This verifier cannot judge it: unsupported record version, signature algorithm or rules version, or no trusted key with its id. |
| usage | 64 | Bad arguments, or the file or a key cannot be read. |

One rules version is supported at a time. A record from another `rulesVersion`, `stateHashVersion` or `replayCompatibility` is `Unverifiable`, never replayed under different rules. Golden records in `tests/Server.Tests/golden/` keep this version's output fixed.

The checks run in this order: size and UTF-8; format and record version; algorithm; trusted key; signature; body; engine versions; Unrecorded stub; setup (exactly one `MatchCreated`, first); each event replayed with `Reducer.Apply` and its hash compared; the result.

## The server's data folder

`trench-server --data <folder>` (default `~/.trench-sim/server/`, created 0700):

```text
server.lock          held while the server runs; a second server on the same folder refuses to start
keys/signing.key     PKCS#8 private key, 0600
keys/signing.pub     public key (PEM), to copy into players' trusted-keys folders
matches/<id>.json    one record per match
matches/open/<id>.json  open-match markers
matches/live/<id>.jsonl journals of matches in play, 0600 in a 0700 folder
```

**Signing key.** On first start (no `keys/` folder) the server creates the key, written 0600 in a 0700 `keys/` folder, and prints its id and the public PEM. Afterwards it loads that key and keeps the same identity across restarts; it never makes a new one on its own. It refuses to start, with a message naming the path and the problem and never any of the key, when:
- `signing.key` is missing, unreadable, not a PKCS#8 PEM key, not P-256, or does not match `signing.pub`;
- `signing.key` or `keys/` grants any group or other permission (any owner-only mode is accepted, such as 0600 or 0400 for the key and 0700 or 0500 for the folder). The server does not change the modes; the owner runs `chmod 600` or `chmod 700`;
- `signing.key` or `keys/` is a symbolic link, including a dangling one (which is not taken as a first start).

The key's mode is read from the open file, so it is the mode of what is read. These checks are guaranteed and tested on Linux. On macOS the same checks run but are best effort; on Windows file modes do not exist and the key relies on the user profile's permissions. `--new-signing-key` creates a key only after both old key files have been moved away (for example to `keys/retired/`), and only in a `keys/` folder that passes the same checks; records signed with the old key still verify with its `.pub`.

**Writing a record.** When a match starts, the server writes an open-match marker. When the match ends (finished or aborted), one background writer:
1. signs the record;
2. writes it to a temporary file, flushes it to disk, renames it into place without overwriting, and flushes the folder;
3. reads it back and verifies it with the server's own key;
4. only then deletes the journal and the marker, and reports it written.

If the disk refuses the write (step 2: an I/O or access error), the writer tries again after 0.1, 0.5 and 2 seconds. Every attempt writes the same signed bytes. If an earlier one got as far as the rename and could not flush the folder, the matching file is kept and only the folder is flushed again. A record that does not read back as written (step 3), or another file already under the record's name, is not retried. Other markers and records wait while a record is retried.

If it still fails, the journal and the marker stay, the failure is logged, and the record is never reported as `Completed`. The running server does not try it again; on the next start they are settled (below).

**The journal.** From the moment the second player joins, every step of a match is appended to its journal and flushed to disk *before* anything in it is sent to a player. So a restarted server knows everything a player has seen: no die that was shown is ever rolled again. New dice are used only for rolls nobody has seen.
- One line per step, `<first 16 hex digits of the JSON's SHA-256> <JSON>`. The first line is the header: format and version, `matchId`, `code`, `createdAt`, `scenario`, `map`, `warbands`, `contentFingerprint` and `engine`. Each later line may hold `events` (with their hashes), the `answer` to the command that made them, the `seats` whose tokens changed, and `closed` (the result, on the same line as the last events). A line counts whole or not at all.
- Seat tokens are in it only as SHA-256 hashes, as in memory. Like a record, it holds the players' secret picks in the clear, so it is for the server's owner only. It is not signed and `verify` does not read it: it proves nothing to anybody else.
- If a write fails, or the journal passes 64 MiB, it is deleted and the match goes on without one: an incomplete journal would put the players back to before something they saw. That match is then lost if the server restarts.
- There is no journal before the second player joins, without a data folder, or with `--rejoin-window` zero.

**Recovery on start.** Before accepting connections the server:
- deletes leftover temporary files;
- settles each journal:
  - its match has a record that verifies: the journal is deleted;
  - the match was still in play: every event is replayed through the rules and its hash checked, a last line cut short by a crash is dropped (nobody was sent it), and the match is put back, paused, with the same code and seats and a fresh rejoin window (`docs/protocol.md`, Restarts);
  - the match had closed, but its record was not written: the real signed `Completed` or `Aborted` record is written now;
  - it is damaged, a link, or from a build with another `rulesVersion`, `stateHashVersion` or `replayCompatibility`: it is set aside as `<id>.jsonl.bad` and never played on;
- settles each other marker. A record that is present and verifies is kept and the marker cleared. Otherwise any record that is there is set aside as `<id>.json.bad`, and a signed `Unrecorded` stub takes its place. A marker it cannot read is set aside as `.bad`.

So a match whose record was never safely written shows as `Unrecorded`, never as `Completed`, a draw or a victory. A folder from an older server has no `matches/live/`; its open matches become `Unrecorded` as before.

**Durability.** Linux only. There the server flushes each file and its folder (`fsync`), so a record reported as written survives a power cut. On macOS and Windows the same steps run, but folder flushes are not available or not guaranteed, so durability is best effort.
