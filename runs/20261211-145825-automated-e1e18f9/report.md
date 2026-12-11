# Trench Sim automated tests (full)

**Result: FAIL.** 5 PASS, 1 FAIL, 3 NOT RUN.

At least one check failed: see FAIL below. The logs folder holds every program's full output.

| | |
|---|---|
| Trench Sim version (commit) | e1e18f9767a688cfa1bc7b6fd64dcfdc728e14c4 (downloaded folder Trench-Sim-e1e18f9767a688cfa1bc7b6fd64dcfdc728e14c4) |
| Folder | <repo> |
| Computer | <computer>; Microsoft Windows 10.0.26200; .NET 10.0.13 |
| .NET SDK | 10.0.402 |
| Godot | <appdata>\TrenchSim\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe (remembered from an earlier run; reports 4.7.2.stable.mono.official.ed1daf0bf) |
| Started | 2026-12-11 14:58:25 |
| Ended | 2026-12-11 15:27:26 (29.0 minutes) |

## FAIL

| Check | Detail |
|---|---|
| Windows UI checks (real Godot windows, full matches) | exit 1: Verdict: FAIL (330 PASS, 16 FAIL, 120 NOT TESTED). Exit code 1. Summary: <repo>\test-results\20261211-145825-automated\ui-check\windows-20261211-150857\summary.md |

## NOT RUN

| Check | Detail |
|---|---|
| Linux UI checks (real Godot windows, full matches) | this computer runs Windows |
| Mouse, title-bar X, Copy code, Copy final hash, readability | need a person: menu option 2, Play a test match |
| Build and Play buttons in the Godot editor | need a person: menu option 3, Check the Godot editor |

## PASS

| Check | Detail |
|---|---|
| Build (Debug, warnings are errors) | exit 0, 0 warnings, 0 errors |
| Build (Release, warnings are errors) | exit 0, 0 warnings, 0 errors |
| Test suite (Debug) | 2,688 passed, 0 failed of 2,688 |
| Test suite (Release) | 2,688 passed, 0 failed of 2,688 |
| Authority checks (the client never resolves, rolls or applies anything itself) | 24 passed, 0 failed of 24 |

## INFO

| Check | Detail |
|---|---|
| Windows UI check detail: host-exit | host Godot exit code 1 (0 = all its checks passed) |
| Windows UI check detail: host: event-list-scrolls-with-keys | Tab reached the event list: False; Home , End , Page Up  |
| Windows UI check detail: host: connection-in-words | card opened False, closed again True, last command unchanged True |
| Windows UI check detail: hotseat-exit | hot-seat Godot exit code 1 (0 = all its checks passed) |
| Windows UI check detail: hotseat: shift-tab-reverses-play | OptionButton "The scenario's practice warband" < OptionButton "The scenario's practice warband" < OptionButton "The scenario's own map" < OptionButton "The scenario's own map" < OptionButton "ranged (normal roster)" < Button "Back" < Button "Online" |
| Windows UI check detail: hotseat: tab-reaches-every-control-play-connect | 8 stops: LineEdit "match code" > Button "Join match" > Button "Refresh saved seats" > CheckButton "Advanced" > LineEdit "ws://127.0.0.1:5080/match" > OptionButton "The scenario's practice warband" > Button "Host match" > Button "Connect"; never reached: Button "Back" |
| Windows UI check detail: hotseat: shift-tab-reverses-play-connect | Button "Connect" < Button "Host match" < OptionButton "The scenario's practice warband" < LineEdit "ws://127.0.0.1:5080/match" < Button "Back" < CheckButton "Advanced" < Button "Refresh saved seats" < Button "Join match" |
| Windows UI check detail: hotseat: roster-builder | lieutenant with pistol and sword: 60 ducats, legal False; a second Lieutenant is not refused in words; yeoman with rifle and Trench Mole: 105 ducats |
| Windows UI check detail: hotseat: connect-cancel | while connecting: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus Button "Join match"; after Cancel: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus LineEdit "match code" |
| Windows UI check detail: hotseat: connect-timeout | after 15.1 s: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus LineEdit "ws://127.0.0.1:53344/match" |
| Windows UI check detail: hotseat-mines-exit | hot-seat Godot exit code 1 (0 = all its checks passed) |
| Windows UI check detail: hotseat-mines: mines-filled | placed 1, duds 0, drawn 1, Lay disabled; mine-1 placed at (19.2", 30.0"). |
| Windows UI check detail: hotseat-mines: mines-laid | log: ; drawn 0; seat shown Seat Two (defender Seat Two): 0 duds, 0 unknown |
| Windows UI check detail: pvp-runner | InvalidOperationException: pvp-a finished before 'code' (see <repo>\test-results\20261211-145825-automated\ui-check\windows-20261211-150857\detail\pvp\pvp-a.log) |
| Windows UI check detail: pvp-a: pvp-type-server | LineEdit "ws://127.0.0.1:5080/match" = "ws://127.0.0.1:5080/match" |
| Windows UI check detail: pvp-a: pvp-create | match screen with the code did not appear |
| Windows UI check detail: pvp-b-hard-killed | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a-exit | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin-exit | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-both-same-final-hash | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-both-same-event-count | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-both-same-events | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-both-agree-on-outcome | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-no-events-lost-or-repeated-across-kill | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-record-verifies-completed | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-record-hash-matches-both-clients | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-record-event-count-matches-both-clients | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-record-outcome-matches | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-opponent-sees-only-chosen-unit | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-both-same-unit-looks | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-both-same-dice | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-rejoin-shows-no-old-dice | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-both-same-status-strip | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-refused-mid-match | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-server-refusal-note | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-status-strip | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-preview-dice | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: board-move-glides | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: board-redraws-changed-parts | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: unit-card-closed-send | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-move-followed | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b\|pvp-b-rejoin: board-move-glides | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b\|pvp-b-rejoin: board-redraws-changed-parts | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: board-next-eligible | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-choose-unit-sends-nothing | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-switch-unit-sends-nothing | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-first-action-activates-chosen | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-no-switch-after-action | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-eligible-units-marked | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-activated-unit-greyed | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-activated-look-resets | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-opponent-drop-pauses | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: result-details | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-match-completed | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-event-log-tags | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: log-outcome-marks | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-nothing-to-send | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-labels-show-blood | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-dice-tray-inside | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-dice-offscreen-tray | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-dice-does-not-block-battlefield | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-dice-click-closes | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-dice-fades | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: turn-alert | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: sound-cues | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: match-summary | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: match-summary | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-dice-off | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-dice-shown-once-as-logged | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: event-effects | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: pvp-panel-follows-state | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: hud-objectives-now | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: hud-on-battlefield | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: combat-menu | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: activation-ends-itself | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: board-melee-links | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: dice-why-shown | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: log-action-expands | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-a: panel-engaged-with | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b: pvp-type-server | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b: pvp-type-code | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b: pvp-play-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b: pvp-join-online-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b: pvp-join-connect-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b: pvp-join-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b: pvp-join | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-play-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-rejoin-online-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-rejoin-connect-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-type-server | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-refresh-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-saved-seat-listed | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-rejoin-saved-enter | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-rejoin-same-seat | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-rejoin-caught-up | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-plays-on-after-rejoin | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: result-details | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-match-completed | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-event-log-tags | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: log-outcome-marks | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-nothing-to-send | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-labels-show-blood | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: pvp-dice-shown-once-as-logged | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: pvp-b-rejoin: event-effects | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: godot-pvp-b: engine errors | automated check that did not report in this run (the run stopped before it, or it was not reached). |
| Windows UI check detail: godot-pvp-b-rejoin: engine errors | automated check that did not report in this run (the run stopped before it, or it was not reached). |

Logs: `<repo>\test-results\20261211-145825-automated\logs`
