# M7.3 Windows UI check

**Verdict: FAIL.** 330 PASS, 16 FAIL, 120 NOT TESTED (90 automated checks that did not run, 24 optional checks the match gave no chance for, 6 manual checks).

| Run | |
|---|---|
| Started | 2026-12-11 15:08:57 -08:00 |
| Computer | <computer>; Microsoft Windows NT 10.0.26200.0; PowerShell 5.1.26100.9818 |
| Repository folder | <repo> |
| Commit | no .git folder (ZIP download); folder name: Trench-Sim-e1e18f9767a688cfa1bc7b6fd64dcfdc728e14c4 |
| .NET SDK | 10.0.402 |
| Desktop session | session 1, interactive: True, SESSIONNAME=Console |
| Screen locked at start | no |
| Godot | <appdata>\TrenchSim\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe (given with -GodotPath); --version: 4.7.2.stable.mono.official.ed1daf0bf |
| Runner command | dotnet run --project <repo>\tools\UiCheck -- --godot <appdata>\TrenchSim\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe --out <repo>\test-results\20261211-145825-automated\ui-check\windows-20261211-150857\detail |
| Runner exit code | 1 |
| Runner time | 1,098 s |
| Ended | 2026-12-11 15:27:26 -08:00 |
| Duration | 1,109 s |
| Screen locked at the end | no |

## FAIL

- **host-exit**: host Godot exit code 1 (0 = all its checks passed)
- **host: event-list-scrolls-with-keys**: Tab reached the event list: False; Home , End , Page Up 
- **host: connection-in-words**: card opened False, closed again True, last command unchanged True
- **hotseat-exit**: hot-seat Godot exit code 1 (0 = all its checks passed)
- **hotseat: shift-tab-reverses-play**: OptionButton "The scenario's practice warband" < OptionButton "The scenario's practice warband" < OptionButton "The scenario's own map" < OptionButton "The scenario's own map" < OptionButton "ranged (normal roster)" < Button "Back" < Button "Online"
- **hotseat: tab-reaches-every-control-play-connect**: 8 stops: LineEdit "match code" > Button "Join match" > Button "Refresh saved seats" > CheckButton "Advanced" > LineEdit "ws://127.0.0.1:5080/match" > OptionButton "The scenario's practice warband" > Button "Host match" > Button "Connect"; never reached: Button "Back"
- **hotseat: shift-tab-reverses-play-connect**: Button "Connect" < Button "Host match" < OptionButton "The scenario's practice warband" < LineEdit "ws://127.0.0.1:5080/match" < Button "Back" < CheckButton "Advanced" < Button "Refresh saved seats" < Button "Join match"
- **hotseat: roster-builder**: lieutenant with pistol and sword: 60 ducats, legal False; a second Lieutenant is not refused in words; yeoman with rifle and Trench Mole: 105 ducats
- **hotseat: connect-cancel**: while connecting: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus Button "Join match"; after Cancel: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus LineEdit "match code"
- **hotseat: connect-timeout**: after 15.1 s: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus LineEdit "ws://127.0.0.1:53344/match"
- **hotseat-mines-exit**: hot-seat Godot exit code 1 (0 = all its checks passed)
- **hotseat-mines: mines-filled**: placed 1, duds 0, drawn 1, Lay disabled; mine-1 placed at (19.2", 30.0").
- **hotseat-mines: mines-laid**: log: ; drawn 0; seat shown Seat Two (defender Seat Two): 0 duds, 0 unknown
- **pvp-runner**: InvalidOperationException: pvp-a finished before 'code' (see <repo>\test-results\20261211-145825-automated\ui-check\windows-20261211-150857\detail\pvp\pvp-a.log)
- **pvp-a: pvp-type-server**: LineEdit "ws://127.0.0.1:5080/match" = "ws://127.0.0.1:5080/match"
- **pvp-a: pvp-create**: match screen with the code did not appear

## NOT TESTED

- **pvp-b-hard-killed**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a-exit**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin-exit**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-both-same-final-hash**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-both-same-event-count**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-both-same-events**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-both-agree-on-outcome**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-no-events-lost-or-repeated-across-kill**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-record-verifies-completed**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-record-hash-matches-both-clients**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-record-event-count-matches-both-clients**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-record-outcome-matches**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-opponent-sees-only-chosen-unit**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-both-same-unit-looks**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-both-same-dice**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-rejoin-shows-no-old-dice**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-both-same-status-strip**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-refused-mid-match**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-server-refusal-note**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-status-strip**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-preview-dice**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: board-move-glides**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: board-redraws-changed-parts**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: unit-card-closed-send**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-move-followed**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b|pvp-b-rejoin: board-move-glides**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b|pvp-b-rejoin: board-redraws-changed-parts**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: board-next-eligible**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-choose-unit-sends-nothing**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-switch-unit-sends-nothing**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-first-action-activates-chosen**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-no-switch-after-action**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-eligible-units-marked**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-activated-unit-greyed**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-activated-look-resets**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-opponent-drop-pauses**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: result-details**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-match-completed**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-event-log-tags**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: log-outcome-marks**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-nothing-to-send**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-labels-show-blood**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-dice-tray-inside**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-dice-offscreen-tray**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-dice-does-not-block-battlefield**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-dice-click-closes**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-dice-fades**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: turn-alert**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: sound-cues**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: match-summary**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: match-summary**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-dice-off**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-dice-shown-once-as-logged**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: event-effects**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: pvp-panel-follows-state**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: hud-objectives-now**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: hud-on-battlefield**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: combat-menu**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: activation-ends-itself**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: board-melee-links**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: dice-why-shown**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: log-action-expands**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-a: panel-engaged-with**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b: pvp-type-server**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b: pvp-type-code**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b: pvp-play-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b: pvp-join-online-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b: pvp-join-connect-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b: pvp-join-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b: pvp-join**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-play-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-rejoin-online-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-rejoin-connect-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-type-server**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-refresh-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-saved-seat-listed**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-rejoin-saved-enter**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-rejoin-same-seat**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-rejoin-caught-up**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-plays-on-after-rejoin**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: result-details**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-match-completed**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-event-log-tags**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: log-outcome-marks**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-nothing-to-send**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-labels-show-blood**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: pvp-dice-shown-once-as-logged**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **pvp-b-rejoin: event-effects**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **godot-pvp-b: engine errors**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **godot-pvp-b-rejoin: engine errors**: automated check that did not report in this run (the run stopped before it, or it was not reached).
- **host: board-send-charge** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **host: board-send-fight** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **abilities: abilities-treat** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **abilities: abilities-decision-perversion** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **abilities: abilities-decision-spell** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **abilities: abilities-court-inferno** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **abilities: abilities-decision-serpent-moon** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **abilities: abilities-decision-scatter** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-b|pvp-b-rejoin: pvp-preview-dice** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: charge-confirm-button** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: shoot-confirm-button** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: fight-opens-after-charge** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: fight-from-combat-menu** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: board-fight-targets** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: pvp-dice-stacked** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: pvp-dice-beside-model-clear** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-b-rejoin: pvp-dice-stacked** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-b-rejoin: pvp-dice-beside-model-clear** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: board-melee-sequence** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: board-casualty-sequence** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: board-bodies** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **pvp-a: board-blast-sequence** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **gvt-a: board-blast-sequence** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **gvt-a: tower-descend** (optional): the match gave no chance for it in this run (for example no legal target); the Client.Core tests send every action through a real server.
- **editor-build-button** (manual): Pressing Build in the Godot editor (the same build ran from the command line: godot-build-solutions).
- **editor-play-button** (manual): Pressing Play (F5) in the Godot editor (the main scene was launched from the command line: godot-launch-scene).
- **mouse** (manual): Using the client with the mouse (every automated check uses the keyboard).
- **clipboard-copy-code** (manual): Copy code puts the match code on the Windows clipboard.
- **window-close-button** (manual): Closing a client with its title-bar X (the check closes the client from inside), then rejoining.
- **visual-readability** (manual): Judging by eye that text at 150 % and high contrast read well (the sizes, widths and colours were checked automatically; see the screenshots).

## PASS

godot-version, client-build-Debug, client-build-Release, build-Match.Server, build-Match.Cli, godot-build-solutions, godot-launch-scene, guest-closes-cleanly, cli-played, both-clients-same-models, both-clients-same-events, both-clients-same-seats-vp-turn, letters-match-seats, whose-move-agrees, godot-shows-cli-events, reopen-exit, both-clients-same-final-hash, host: focus-start, host: tab-reaches-every-control-connect, host: shift-tab-reverses-connect, host: type-server, host: set-window, host: set-window-value, host: choose-scenario, host: create-enter, host: create, host: gaps-shown-at-first-match, host: gaps-lists-rules, host: gaps-escape-closes, host: gaps-f1-opens, host: gaps-enter-closes, host: hud-menu-folded, host: rules-button-space, host: gaps-button-space-opens, host: gaps-escape-closes-again, host: hud-menu-opens-and-closes, host: tab-reaches-every-control-match, host: shift-tab-reverses-match, host: decision-card, host: hint-enter, host: hint-sent-shown, host: one-command-at-a-time, host: hint-done-shown, host: zone-event-shown, host: positional-not-offered-explained, host: board-place-preview, host: board-cursor-steps, host: board-place-refused-reason, host: board-refused-preview-not-sent, host: board-escape-cancels, host: board-send-refused-shown, host: board-send-place, host: takeover-shown, host: takeback-enter, host: takeback-confirm-shown, host: takeback-confirm-focus, host: takeback, host: catch-up-deploys, host: catch-up-models, host: opponent-away-shown-after-rejoin, host: board-shown, host: board-models-labelled, host: board-labels-short, host: board-labels-no-overlap, host: layout-battlefield-fills-window, host: log-drawer, host: corner-icons, host: board-see-through-outlines, host: board-see-through-walls, host: board-tab-focus, host: board-fit-angled, host: board-pick-roundtrip, host: board-zoom-pan-fit-keys, host: board-turn-keys, host: board-top-down, host: board-pick-roundtrip-top-down, host: unit-tab, host: unit-card-collapsed, host: art-fallback, host: battlefield-readable, host: unit-figures, host: ground-decor, host: terrain-models, host: ui-theme, host: board-select-key, host: board-previous-key, host: board-click-selects, host: panel-unit, host: board-home-centres, host: board-wheel-zooms-to-pointer, host: board-shaky-right-click-no-pan, host: focus-after-hint-answered, host: board-activate-key, host: board-move-preview, host: board-move-sight-icons, host: board-preview-card-move, host: panel-details-keeps-preview, host: board-mouse-path, host: board-preview-cancel-clears, host: board-hover-inspect, host: board-double-click-centres, host: board-objective-select, host: scenario-card, host: scenario-row-centres, host: combat-no-auto-target, host: board-shoot-preview, host: board-target-line, host: board-shot-guide, host: board-preview-card-target, host: panel-confirm-cancel-fixed, host: board-hover-target-preview, host: board-target-cycle-and-click, host: board-double-click-target-no-send, host: board-camera-keys-change-nothing, host: board-reset-view, host: charge-warns-no-melee-weapon, host: board-charge-preview, host: board-previews-send-nothing, host: unit-card-closed-bar-buttons, host: board-action-bar-shown, host: board-bar-click-starts-action, host: board-move-area-shown, host: board-click-too-far-not-sent, host: board-right-click-cancels, host: board-keys-on-buttons, host: board-esc-cancels-everywhere, host: panel-confirm-shows-action, host: board-no-double-send, host: board-move-glides, host: board-redraws-changed-parts, host: board-send-move, host: log-repaints-changed-rows, host: log-click-points-out, host: key-sheet, host: key-sheet-keys, host: board-send-shoot, host: board-click-dash, host: board-note-shown, host: activation-hints-used, host: live-opponent-events, host: turn-scored, host: vp-shown, host: event-list-shows-newest, host: reconnecting-shown, host: focus-kept-on-redraw, host: gave-up-offers-rejoin-now, host: rejoin-now-enter, host: rejoin-now-works, host: text-150, host: text-150-applied, host: text-150-fits-width, host: layout-text-150, host: contrast-space, host: high-contrast-applied, host: ui-theme-high-contrast, host: event-list-end-returns-to-newest, host: seats-by-letter-not-colour, host: feedback-in-words, host: settings-remembered, host: layout-1000x700, host: layout-1280x800, host: layout-scale-125-1280x800, host: layout-scale-150-1280x800, host: layout-scale-125-1000x700, host: match-on-screen, host: battlefield-fills-window, host: menus-never-cover, host: unit-card-collapsed-sizes, host: no-side-column, host: server-stop-shown, host: server-restart-clear, host: match-result-shown, host: result-overlay, host: copy-final-hash-enter, host: copy-final-hash, guest: type-server, guest: type-code, guest: join-space, guest: join, guest: gaps-shown-on-join, guest: zone-event-shown, guest: positional-not-offered-explained, reopen: type-server, reopen: refresh-enter, reopen: saved-seat-listed, reopen: rejoin-saved-enter, reopen: reopen-same-seat, reopen: opponent-away-on-cut, reopen: focus-kept-on-redraw, reopen: opponent-back-after-rejoin, reopen: server-stop-shown, reopen: server-restart-clear, reopen: match-result-shown, reopen: result-overlay, reopen: copy-final-hash-enter, reopen: copy-final-hash, godot-host: engine errors, godot-guest: engine errors, godot-reopen: engine errors, hotseat: tab-reaches-every-control-menu, hotseat: shift-tab-reverses-menu, hotseat: menu-navigation, hotseat: tab-reaches-every-control-play, hotseat: play-pages, hotseat: menu-look, hotseat: hotseat-play-enter, hotseat: connect-online-enter, hotseat: connect-connect-enter, hotseat: connect-bad-address, hotseat: connect-refused-retry, hotseat: connect-back-cancels, hotseat: play-roster-pickers, hotseat: hotseat-choose-scenario, hotseat: hotseat-start-enter, hotseat: hotseat-started, hotseat: hotseat-server-running, hotseat: hotseat-one-window-both-seats, hotseat: deploy-refused-explained, hotseat: deploy-direct, hotseat: hotseat-both-seats-deploy, hotseat: hotseat-follows-turn, hotseat: hotseat-whose-move-shown, hotseat: hotseat-f2-switches, hotseat: hotseat-f2-kept, hotseat: hotseat-switch-keeps-playback, hotseat: hotseat-log-behind-waits, hotseat: hotseat-speed-choice-skips, hotseat: hotseat-hits-see-through, hotseat: hotseat-action-gestures, hotseat: hotseat-blasts-see-through, hotseat: hotseat-full-match, hotseat: board-frame-time, hotseat: hotseat-turn-banner, hotseat: hotseat-bar-seat-letter, hotseat: hotseat-log-draws-dice, hotseat: hotseat-leave-enter, hotseat: hotseat-server-stopped, hotseat: online-roster-type-server, hotseat: board-new-match-reset, hotseat: online-roster-match, godot-hotseat: engine errors, hotseat-no-server-left, hotseat-record-verifies, hotseat-mines: mines-choose-scenario, hotseat-mines: mines-start-enter, hotseat-mines: mines-hotseat-started, hotseat-mines: mines-card, hotseat-mines: mines-click-places, hotseat-mines: mines-fill, hotseat-mines: mines-lay, godot-hotseat-mines: engine errors, hotseat-mines-no-server-left, abilities-exit, abilities: abilities-match-1-started, abilities: abilities-match-1-to-the-end, abilities: abilities-match-2-started, abilities: abilities-match-2-to-the-end, abilities: abilities-match-3-started, abilities: abilities-match-3-to-the-end, abilities: abilities-rosters-play-to-the-end, abilities: board-blast-sequence, abilities: abilities-action-keys, abilities: abilities-lay-hands, abilities: abilities-action-previews, abilities: abilities-combat-keys, abilities: abilities-actions-narrated, abilities: abilities-decision-talisman, abilities: abilities-decision-markers-success-roll, abilities: abilities-decision-markers-injury-roll, abilities: abilities-decision-morale, abilities: abilities-court-raining-blood, abilities: abilities-court-slavemaster, abilities: abilities-switch-keeps-playback, godot-abilities: engine errors, abilities-no-server-left, pvp-a: pvp-play-enter, pvp-a: pvp-choose-scenario, pvp-a: pvp-create-online-enter, pvp-a: pvp-create-enter, godot-pvp-a: engine errors, pvp-no-server-left, gvt-a-exit, gvt-cli-exit, gvt-both-reach-match-ended, gvt-outcome-agrees, gvt-same-final-hash, gvt-same-event-count, gvt-same-event-text, gvt-record-verifies-completed, gvt-record-hash-matches, gvt-record-event-count-matches, gvt-record-outcome-matches, gvt-a: pvp-choose-scenario, gvt-a: pvp-type-server, gvt-a: pvp-create-enter, gvt-a: pvp-create, gvt-a: trench-drawn, gvt-a: tower-drawn, gvt-a: board-move-glides, gvt-a: board-animation-resilience, gvt-a: board-casualty-resilience, gvt-a: board-casualty-mid-move, gvt-a: board-blast-effects, gvt-a: board-fast-effects, gvt-a: board-redraws-changed-parts, gvt-a: pvp-preview-dice, gvt-a: tower-climb, gvt-a: result-details, gvt-a: pvp-match-completed, gvt-a: event-effects, gvt-a: board-frame-time, gvt-a: board-shot-sequence, gvt-a: board-casualty-sequence, gvt-a: board-bodies, gvt-a: pvp-dice-shown-once-as-logged, gvt-a: pvp-dice-beside-model-clear, gvt-a: pvp-dice-stacked, gvt-a: hud-on-battlefield, gvt-a: hud-objectives-now, gvt-a: pvp-panel-follows-state, gvt-a: panel-engaged-with, gvt-a: pvp-labels-show-blood, gvt-a: pvp-nothing-to-send, gvt-a: pvp-event-log-tags, gvt-a: log-outcome-marks, gvt-a: match-summary, gvt-a: rematch-creates, godot-gvt-a: engine errors, gvt-no-server-left, editor-opens-project

## Files

- `detail/summary.md`: every check with what was seen (the runner's own report).
- `detail/e2e/*.png`: screenshots; `detail/e2e/*.log`: each client's checks in order; `detail/logs/*.txt`: every process's output.
- `console.log`: the runner's complete console output; `run.log`: this script's log; `editor-stdout.txt` / `editor-stderr.txt`: the editor's output.
