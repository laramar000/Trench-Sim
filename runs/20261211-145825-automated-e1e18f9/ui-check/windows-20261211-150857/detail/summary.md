# M7.3 automated UI check

2026-12-11 23:27 UTC. Logs and screenshots are in this folder (logs/, e2e/).

| Result | Check | Detail |
|---|---|---|
| INFO | environment | Microsoft Windows 10.0.26200; .NET 10.0.13; repository <repo>; Godot <appdata>\TrenchSim\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe |
| PASS | godot-version | exit 0: 4.7.2.stable.mono.official.ed1daf0bf |
| PASS | client-build-Debug | dotnet build client/Client.csproj -c Debug -warnaserror: exit 0, 0 Warning(s), 0 Error(s) |
| PASS | client-build-Release | dotnet build client/Client.csproj -c Release -warnaserror: exit 0, 0 Warning(s), 0 Error(s) |
| PASS | build-Match.Server | exit 0, 0 Warning(s), 0 Error(s) |
| PASS | build-Match.Cli | exit 0, 0 Warning(s), 0 Error(s) |
| PASS | godot-build-solutions | godot --headless --build-solutions --quit: exit 0; no errors in the output |
| PASS | godot-launch-scene | godot --path client --quit-after 120 (main scene, real window, 120 frames): exit 0; no errors in the output |
| INFO | server-start-time | 1.5 s from starting the server to "Listening on" |
| PASS | guest-closes-cleanly | second Godot client exit code 0 |
| PASS | cli-played | trench-cli (both seats, bots) deployed 8 models and showed 34 events |
| PASS | both-clients-same-models | host: [A] Sharpshooter (a1): Standing\|[A] Skirmisher (a2): Standing\|[A] Bulwark (a3): Standing\|[A] Banner Carrier (a4): Standing\|[B] Marksman (b1): Down, 1 Blood Marker\|[B] Runner (b2): Standing\|[B] Shieldbearer (b3): Standing\|[B] Lamp Keeper (b4): Standing \|\| reopened: [A] Sharpshooter (a1): Standing\|[A] Skirmisher (a2): Standing\|[A] Bulwark (a3): Standing\|[A] Banner Carrier (a4): Standing\|[B] Marksman (b1): Down, 1 Blood Marker\|[B] Runner (b2): Standing\|[B] Shieldbearer (b3): Standing\|[B] Lamp Keeper (b4): Standing |
| PASS | both-clients-same-events | 62 event lines on the host, 62 on the reopened client |
| PASS | both-clients-same-seats-vp-turn | host: Turn 2 of 4. Phase: Activation.\|Seat One [A]: Ash Company. VP 0, zone west.\|Seat Two [B]: Lantern Guard. VP 0, zone east. \|\| reopened: Turn 2 of 4. Phase: Activation.\|Seat One [A]: Ash Company. VP 0, zone west.\|Seat Two [B]: Lantern Guard. VP 0, zone east. |
| PASS | letters-match-seats | Match code 55GUMYRF. You are Seat One [A]. \|\| Match code 55GUMYRF. You are Seat Two [B]. |
| PASS | whose-move-agrees | host: Activation. Your move. \|\| reopened: Activation. Opponent's move (Seat One). |
| PASS | godot-shows-cli-events | all 34 events trench-cli printed are in Godot with the same number and text |
| INFO | server-restart-recovery | Recovered from an earlier stop: 1 match(es) recorded as Unrecorded, 0 bad record(s) set aside, 0 temporary file(s) removed. Listening on ws://127.0.0.1:53214/match (protocol trench-sim.v2). Ctrl+C stops. |
| FAIL | host-exit | host Godot exit code 1 (0 = all its checks passed) |
| PASS | reopen-exit | reopened Godot exit code 0 |
| PASS | both-clients-same-final-hash | host: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6 \|\| reopened: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6 |
| PASS | host: focus-start | focus at start: LineEdit "ws://127.0.0.1:5080/match" |
| PASS | host: tab-reaches-every-control-connect | 16 stops: LineEdit "ws://127.0.0.1:5080/match" > SpinBox > OptionButton "ranged (normal roster)" > Button "Create match" > OptionButton "The scenario's own map" > Button "Hot-seat: play both sides in this window" > LineEdit "match code" > Button "Join match" > Button "Refresh saved seats" > OptionButton "Text 100%" > CheckButton "High contrast" > OptionButton "Scale 100%" > OptionButton "Dice: Normal (4 s)" > OptionButton "Animations: Full" > CheckButton "Sound" > Button "Back" |
| PASS | host: shift-tab-reverses-connect | Button "Back" < CheckButton "Sound" < OptionButton "Animations: Full" < OptionButton "Dice: Normal (4 s)" < OptionButton "Scale 100%" < CheckButton "High contrast" < OptionButton "Text 100%" < Button "Refresh saved seats" < Button "Join match" < LineEdit "match code" < Button "Hot-seat: play both sides in this window" < OptionButton "The scenario's own map" < Button "Create match" < OptionButton "ranged (normal roster)" < SpinBox < LineEdit "ws://127.0.0.1:5080/match" |
| PASS | host: type-server | LineEdit "ws://127.0.0.1:53215/match" = "ws://127.0.0.1:53215/match" |
| PASS | host: set-window | SpinBox = "10" |
| PASS | host: set-window-value | rejoin window spin box = 10 |
| PASS | host: choose-scenario | OptionButton "ranged (normal roster)" selected "ranged" with Enter, Down, Enter |
| PASS | host: create-enter | Tab reached Button "Create match", then Enter |
| PASS | host: create | Match code 55GUMYRF. You are Seat One [A]. Give the code to your opponent. |
| PASS | host: gaps-shown-at-first-match | visible=True |
| PASS | host: gaps-lists-rules | 8 lines |
| PASS | host: gaps-escape-closes | visible=False |
| PASS | host: gaps-f1-opens | visible=True |
| PASS | host: gaps-enter-closes | visible=False (Enter on the OK button) |
| PASS | host: hud-menu-folded | menu open False; code line shown False; HUD: [A] SEAT ONE · Waiting for the server to start the match · Turn limit 4 · before the game · VP A 0 – B 0 · objectives now: ◆1 – ◆2 – ◆3 – ◆4 – ◆5 – |
| PASS | host: rules-button-space | Tab reached Button "Rules in this build (F1)", then Space |
| PASS | host: gaps-button-space-opens | visible=True |
| PASS | host: gaps-escape-closes-again | visible=False |
| PASS | host: hud-menu-opens-and-closes | opened with everything shown: True; closed again: True |
| PASS | host: tab-reaches-every-control-match | 11 stops: IconButton "" > Button "Leave" > Button "▸ No unit selected" > Battlefield > SignalIcon "" > IconButton "" > IconButton "" > IconButton "" > IconButton "" > IconButton "" > IconButton "" |
| PASS | host: shift-tab-reverses-match | IconButton "" < IconButton "" < IconButton "" < IconButton "" < IconButton "" < IconButton "" < SignalIcon "" < Battlefield < Button "▸ No unit selected" < Button "Leave" < IconButton "" |
| PASS | host: decision-card | card (410, 296), (460, 128) (needs (454, 128); VBoxContainer (436, 104) min (430, 104), Label (436, 26) min (430, 26), VBoxContainer (436, 72) min (284, 72), Button (436, 34) min (284, 34), Button (436, 34) min (280, 34)) on the battlefield (0, 0), (1280, 800): True; title "YOUR CHOICE: which deployment zone you take"; choices Take the west deployment zone / Take the east deployment zone; the Menu lists Take the west deployment zone / Take the east deployment zone; corner icons (996, 6), (276, 36) |
| PASS | host: hint-enter | Tab reached Button "Take the west deployment zone", then Enter |
| PASS | host: hint-sent-shown | SENT: Sent: Take the west deployment zone. Waiting for the server… |
| PASS | host: one-command-at-a-time | Nothing to send: waiting for the server's answer to the last command. |
| PASS | host: hint-done-shown | DONE: Done: Take the west deployment zone. |
| PASS | host: zone-event-shown | [7] One deploys first. |
| PASS | host: positional-not-offered-explained | No choice to make here.\|Place your models on the battlefield: click a spot in your zone; the bar shows which model is next, and a click on another chip (or N and P) chooses it. (Keys: L, arrows, Space.) |
| PASS | host: board-place-preview | cursor (3.0", 18.0"); Place: looks legal (preview; the server decides); panel: No unit selected\|Placing a model in your deployment zone.\|PLACE A1 → (3.0", 18.0")\|PREVIEW · the server decides; labels:  |
| PASS | host: board-cursor-steps | start (3.0", 18.0"); Right (3.5", 18.0"); Shift+Right (5.5", 18.0") |
| PASS | host: board-place-refused-reason | after 1 steps of 2" to (7.5", 18.0"): Place: refused. A deployed model must be wholly within its deployment zone. (1.0.2 p. 146; preview; the server decides) |
| PASS | host: board-refused-preview-not-sent | notice: Not sent: the preview says the server would refuse. A deployed model must be wholly within its deployment zone. (1.0.2 p. 146) Confirm again to send it anyway; the server decides.; last command unchanged: True; events 7 -> 7 |
| PASS | host: board-escape-cancels | mode None; 0 preview labels left |
| PASS | host: board-send-refused-shown | last command: REFUSED BY THE RULES: Refused by the rules: A deployed model must be wholly within its deployment zone. (rule: 1.0.2 p. 146); battlefield: REFUSED BY THE RULES: Refused by the rules: A deployed model must be wholly within its deployment zone. (1.0.2 p. 146); events 7 -> 7 |
| PASS | host: board-send-place | last command: DONE: Done: Place a1 at (3.0", 18.0").; event: [8] One sets up a1 at (3.000", 18.000").; on the battlefield: [A] Sharpshooter (a1): Standing, at (3.0", 18.0"), on the ground, base 1.0".; notice: DONE: Place a1 at (3.0", 18.0"). The server accepted it; the battlefield shows its result. |
| PASS | host: takeover-shown | Connection: This seat was opened from another window. This window will not take it back on its own. |
| PASS | host: takeback-enter | Tab reached Button "Take the seat back…", then Enter |
| PASS | host: takeback-confirm-shown | This seat was opened from another window. Taking it back closes it there. Take it back? |
| PASS | host: takeback-confirm-focus | focus in the dialog: Button "OK" |
| PASS | host: takeback | Connection: Connected.\|Your opponent disconnected. The match is paused until they rejoin, at the latest 23:15:38 UTC (server time). If they do not, the match is aborted with no result. |
| PASS | host: catch-up-deploys | 8 deployment events after taking the seat back |
| PASS | host: catch-up-models | [A] Sharpshooter (a1): Standing\|[A] Skirmisher (a2): Standing, activated this turn\|[A] Bulwark (a3): Standing, ACTIVE\|[A] Banner Carrier (a4): Standing, activated this turn\|[B] Marksman (b1): Standing, activated this turn\|[B] Runner (b2): Standing, activated this turn\|[B] Shieldbearer (b3): Standing, activated this turn\|[B] Lamp Keeper (b4): Standing |
| PASS | host: opponent-away-shown-after-rejoin | Connection: Connected.\|Your opponent disconnected. The match is paused until they rejoin, at the latest 23:15:38 UTC (server time). If they do not, the match is aborted with no result. |
| PASS | host: board-shown | 8 models (8 on the table in MODELS), 9 terrain pieces, 2 zones; Table 36.0" x 36.0"; camera angled, facing north. |
| PASS | host: board-models-labelled | A1 \| A2 ✓ \| A3 \| A4 ✓ \| B1 ✓ \| B2 ✓ \| B3 ✓ \| B4 |
| PASS | host: board-labels-short | 15 labels: ZONE B / ZONE A / ◆1 / ◆2 / ◆3 / ◆4 / ◆5 / A1 / A2 ✓ / A3 / A4 ✓ / B1 ✓ / B2 ✓ / B3 ✓ / B4 |
| PASS | host: board-labels-no-overlap | 15 id, zone, objective and note labels apart |
| PASS | host: layout-battlefield-fills-window | window (1280, 800); row starts 0px down the page, 800px tall (wanted 800); battlefield (0, 0), (1280, 800); unit card (8, 455.6), (380, 336.4) (on the battlefield: True) |
| PASS | host: log-drawer | closed at first: True; the icon opened it along the right edge (832, 208), (440, 584) of the battlefield (0, 0), (1280, 800) with the newest row in view: True; the icon closed it: True; Esc closed it: True; nothing sent: True |
| PASS | host: corner-icons | CentreButton "Centre (Home)", FitButton "Fit (F)", ResetView "Reset view (Shift+F)", ScenarioButton "Scenario (G)", KeysButton "Keys (?)", LogButton "Combat log", MenuButton "Menu"; inside the top-right corner; Menu, log, keys and scenario open and close; nothing sent |
| PASS | host: board-see-through-outlines | outlined obj-2,wall-1 (faded obj-2,wall-1); not worked out again while still: True (25 -> 27); after a zoom faded = hiding and outlined: True; none outlined top-down: True |
| PASS | host: board-see-through-walls | camera behind wall-1 from a1, facing angled, facing north; hiding obj-2,wall-1; drawn obj-1 1.0, obj-2 0.3, obj-3 1.0, obj-4 1.0, obj-5 1.0, wall-1 0.3, wall-2 1.0; top-down: obj-1 1.0, obj-2 1.0, obj-3 1.0, obj-4 1.0, obj-5 1.0, wall-1 1.0, wall-2 1.0; camera back to angled, facing north |
| PASS | host: board-tab-focus | focus on Battlefield |
| PASS | host: board-fit-angled | camera angled, facing north |
| PASS | host: board-pick-roundtrip | 8 models; largest error 0.000" |
| PASS | host: board-zoom-pan-fit-keys | zoomed in: True; panned left: True; F fits again: True |
| PASS | host: board-turn-keys | E turned to 90 and kept the table in view: True; Q back to 0 |
| PASS | host: board-top-down | camera top-down, facing north |
| PASS | host: board-pick-roundtrip-top-down | 8 models; largest error 0.000" |
| PASS | host: unit-tab | closed at first: True; tab "▾ A1 · Sharpshooter · Standing"; 34px closed, 336px open |
| PASS | host: unit-card-collapsed | closed: only the tab "▾ A1 · Sharpshooter · Standing" at (8, 758), (280, 34) (open card (8, 455.6), (380, 336.4)); no box, words, buttons or keys; it opens again |
| PASS | host: art-fallback | 8 models; real catalog: 8 from art, 0 plain, ground from art True; missing files: 0 from art, 8 plain, ground from art False, noted: ground/missing-for-ui-check.png: file not found / units/missing-for-ui-check.glb: file not found; put back: (8, 0, True) |
| PASS | host: battlefield-readable | 8 models sampled; seats 0.17 apart, hue 151 degrees, least saturation 0.14; fog: False; shadows: False; a1 body 7b756a ground 4a4b4a ratio 1.92 distance 0.28 rim 545962 \| a2 body 716f6d ground 3e3a31 ratio 2.27 distance 0.37 rim 62646a \| a3 body 7f796e ground 3f3b32 ratio 2.59 distance 0.42 rim 525355 \| a4 body 807a6e ground 423932 ratio 2.64 distance 0.42 rim 5f6164 \| b1 body 827b6e ground 4a4b4a ratio 2.09 distance 0.32 rim 60534e \| b2 body 7e766a ground 4a4b49 ratio 1.96 distance 0.29 rim 65544f \| b3 body 80766a ground 3c3a31 ratio 2.57 distance 0.42 rim 675550 \| b4 body 302a17 ground 4a4b4a ratio 1.63 distance 0.26 rim 5e443e |
| PASS | host: unit-figures | 8 models, 8 figures, 0 plain; each inside its base, at its height, accent = body colour, muted sandstone base top with a muted body-colour rim, outlined and in the unit light, base at the rules' radius; catalog 39 entries; art problems:  |
| PASS | host: ground-decor | 11 decals drawn of 11 for this layout; 9 terrain pieces, 9 textured; ground textured True; all flat and clear of terrain |
| PASS | host: terrain-models | 9 pieces; each drawn with its models, inside its footprint and under its height |
| PASS | host: ui-theme | heading font Pirata One; 23 section titles in it at 23px, gold, fitting; iron and parchment buttons with Godot's margins; all as wanted |
| PASS | host: board-select-key | N selected Sharpshooter (a1); A1 · Sharpshooter |
| PASS | host: board-previous-key | P selected Lamp Keeper (b4) |
| PASS | host: board-click-selects | clicked at (784.42, 372.8155) for Marksman (b1); selected Marksman (b1) |
| PASS | host: panel-unit | panel: B1 · Marksman\|Seat Two [B] · Standing\|✓ Activated this turn\|Move 6.0" · Range 20.0" · Armour 0 · No melee weapon\|— Opponent's unit: it takes no orders from you.\|The match moved on, so the preview was cleared. |
| PASS | host: board-home-centres | selected Marksman (b1) at (29.9, 15.3); camera looks at (29.9, 15.3) |
| PASS | host: board-wheel-zooms-to-pointer | zoomed in: True; table point under the pointer (6.187595367431641, -0.025348663330078125) -> (6.187596321105957, -0.025348663330078125) |
| PASS | host: board-shaky-right-click-no-pan | camera (18, 56.37641, 57.47519) -> (18, 56.37641, 57.47519) |
| PASS | host: focus-after-hint-answered | focus after the answer: IconButton "" |
| PASS | host: board-activate-key | N selected Sharpshooter (a1); A: DONE: Done: Activate a1. |
| PASS | host: board-move-preview | from [A] Sharpshooter (a1): Standing, ACTIVE, at (3.0", 18.0"), on the ground, base 1.0".; Move: looks legal (preview; the server decides); path (3.0", 18.0") 0.0" -> (4.0", 18.0") 1.0" -> (4.0", 19.0") 2.0"; labels: 1.0" |
| PASS | host: board-move-sight-icons | accepted path; 4 enemies, 4 icons: b1 partly seen, b2 partly seen, b3 partly seen, b4 partly seen |
| PASS | host: board-preview-card-move | card: MOVE LOOKS LEGAL (preview; the server decides) \| 2.0" used of 6.0" (4.0" left) \| straight line 1.4"; panel: A1 · Sharpshooter\|Seat One [A] (yours) · Standing\|● Activating now\|Move 6.0" · Range 24.0" · Armour 0 · No melee weapon\|MOVE → (4.0", 19.0")\|PREVIEW · the server decides\|2.0" used of 6.0" (4.0" left)\|straight line 1.4"; ghost at (4.0", 19.0"); real model unmoved: True |
| PASS | host: panel-details-keeps-preview | details button: Details ▸; opened with every detail shown: True; closed: True; before (a1, Move, MoveModel { Seat = One, Model = a1, Path = System.Collections.Immutable.ImmutableArray`1[Rules.Core.Geometry.Point2] }, DONE: Done: Activate a1., 46); after (a1, Move, MoveModel { Seat = One, Model = a1, Path = System.Collections.Immutable.ImmutableArray`1[Rules.Core.Geometry.Point2] }, DONE: Done: Activate a1., 46) |
| PASS | host: board-mouse-path | Backspace removed the waypoint: True; hover moved the cursor to (4.5", 17.0") (wanted (4.5, 17.0)): True; Shift+click fixed a waypoint and sent nothing: True |
| PASS | host: board-preview-cancel-clears | ghost before Esc: True, after: ; labels: 0; mode None; last command unchanged: True |
| PASS | host: board-hover-inspect | pointing at Marksman (b1): True; panel: POINTING AT B1 · Marksman\|Seat Two [B] · Standing\|26.0" from A1 (base to base); ring: True; id size 36 (selected 36); selection kept: True; nothing sent: True; battlefield texts 0 -> 0 |
| PASS | host: board-double-click-centres | Sharpshooter (a1): centred at the same zoom (45.8) and selected: True; again: zoom 27.5, closer: True; objective obj-1 centred: True; nothing sent: True |
| PASS | host: board-objective-select | O: obj-1 centred at the same zoom: True; panel: Controlled now: nobody (if scored now) \| 2 VP to its controller at the end of each turn \| Not scored yet (wanted 'Controlled now: nobody (if scored now)'); O again: obj-2; nothing sent: True |
| PASS | host: scenario-card | 29 lines, 5 objective rows, turn 1;  |
| PASS | host: scenario-row-centres | card closed: True; selected obj-5 (wanted obj-5); centred at the same zoom: True; nothing sent: True |
| PASS | host: combat-no-auto-target | after S: mode Shoot, target none, preview none, sent nothing True, confirm box hidden; after C: mode Combat, target none, preview none, sent nothing True, menu (221.09634, 360.29388), (272, 262) |
| PASS | host: board-shoot-preview | Shoot: refused. The target is beyond the weapon's range. (1.0.2 pp. 42-44; preview; the server decides); 9 rays, 6 clear; labels: Partly seen · No cover |
| PASS | host: board-target-line | 1 line(s); TargetLine { Attacker = a1, Target = b1, From = (3.5", 18.0"), To = (29.4", 15.3"), Tone = Refused, LongRange = False } colour (1, 0.3, 0.25, 1), tag False; wanted a1 -> b1 (Refused, long range False), base edges 0.492" and 0.492" of 26.99" apart |
| PASS | host: board-shot-guide | guide for b1 (target b1), caption Partly seen · No cover (rules: Partly seen · No cover) at (786.00085, 263.6151), (151.3164, 20.587265), eye at (836.95435, 211.11761), (49.409435, 49.409435), outline none (cover none); Guide: sight points seen, head 3 of 3, body 3 of 3, legs 0 of 3 |
| PASS | host: board-preview-card-target | card: SHOOT REFUSED (preview; the server decides) \| target [B] Marksman (b1), activated \| Rules (the server decides): \| Distance 26.0", weapon range 24.0" \| Line of sight: partly visible, 6 of 9 sight rays clear, blocked by obj-5 \| Target not in cover \| Guide: sight points seen, head 3 of 3, body 3 of 3, legs 0 of 3 \| The target is beyond the weapon's range. (1.0.2 pp. 42-44); panel: A1 · Sharpshooter\|Seat One [A] (yours) · Standing\|● Activating now\|Move 6.0" · Range 24.0" · Armour 0 · No melee weapon\|SHOOT → B1 · Marksman\|PREVIEW · the server decides\|Rules (the server decides):\|Distance 26.0", weapon range 24.0"\|Line of sight: partly visible, 6 of 9 sight rays clear, blocked by obj-5\|Target not in cover\|Guide: sight points seen, head 3 of 3, body 3 of 3, legs 0 of 3\|✕ not valid: B3 (out of range), B4 (out of range), B2 (out of range)\|REFUSED: The target is beyond the weapon's range. |
| PASS | host: panel-confirm-cancel-fixed | Confirm at (20, 655.9), (170, 34) for Move, (20, 655.9), (170, 34) for Shoot; Cancel at (291, 655.9), (85, 34) |
| PASS | host: board-hover-target-preview | pointing at Marksman (b1): True; panel: POINTING AT B1 · Marksman\|Rules (the server decides):\|Distance 26.0", weapon range 24.0"\|Line of sight: partly visible, 6 of 9 sight rays clear, blocked by obj-5\|Target not in cover\|Guide: sight points seen, head 3 of 3, body 3 of 3, legs 0 of 3\|✕ The target is beyond the weapon's range.; expected facts: Distance 26.0", weapon range 24.0" \| Line of sight: partly visible, 6 of 9 sight rays clear, blocked by obj-5 \| Target not in cover; ✕ The target is beyond the weapon's range.; target kept: True; nothing sent: True |
| PASS | host: board-target-cycle-and-click | 4 enemy targets; N went to the next: True; a click picked Marksman (b1): True |
| PASS | host: board-double-click-target-no-send | double-click on the chosen target Marksman (b1) (preview legal: False): target kept: True; nothing sent: True; still choosing: True |
| PASS | host: board-camera-keys-change-nothing | after arrows, + -, Q E, Home, F and the wheel: mode Shoot (was Shoot), target b1 (was b1), selected a1 (was a1), preview version 49 (was 49); nothing sent: True |
| PASS | host: board-reset-view | turned and top-down first: True; after Shift+F: yaw 0, top-down False, whole table in view True; action kept: True |
| PASS | host: charge-warns-no-melee-weapon | a1: no Melee Weapon True; the panel says it cannot Fight: True; panel: A1 · Sharpshooter\|Seat One [A] (yours) · Standing\|● Activating now\|Move 6.0" · Range 24.0" · Armour 0 · No melee weapon\|CHARGE → B1 · Marksman\|PREVIEW · the server decides\|Rules (the server decides):\|Distance 26.0"; a charge target must be within 12"\|Line of sight: partly visible, 6 of 9 sight rays clear, blocked by obj-5\|Target not in cover\|It can charge but cannot Fight: it has no Melee Weapon (1.0.2 pp. 45-46, 49)\|✕ not valid: B3 (out of range), B4 (out of range), B2 (out of range)\|REFUSED: The target of a charge must be within 12". |
| PASS | host: board-charge-preview | Charge: refused. The target of a charge must be within 12". (1.0.2 p. 36; preview; the server decides); Distance 26.0"; a charge target must be within 12". Line of sight: partly visible, 6 of 9 sight rays clear, blocked by obj-5. Target not in cover. It can charge but cannot Fight: it has no Melee Weapon (1.0.2 pp. 45-46, 49).; labels:  |
| PASS | host: board-previews-send-nothing | mode None; last command unchanged: True; hint still offered: End Sharpshooter (a1)'s activation |
| PASS | host: unit-card-closed-bar-buttons | bar before: Move / Dash / End activation; choosing a move: Move here / Cancel (Confirm "Move here"); card shows tab; the bar's Cancel stopped choosing and sent nothing: True |
| PASS | host: board-action-bar-shown | bar: Move / Dash / End activation; offered: Move / Dash; available: Move / Dash / Retreat / Shoot / Charge / Fight / Combat |
| PASS | host: board-bar-click-starts-action | Move offered: True; mode Move; bar:  |
| PASS | host: board-move-area-shown | 319 points drawn of 319 in the area; reach 6" |
| PASS | host: board-click-too-far-not-sent | mode Move; pending ; notes: a1: TOO FAR; last command unchanged: True |
| PASS | host: board-right-click-cancels | mode None; pending ; labels: ; last command unchanged: True |
| PASS | host: board-keys-on-buttons | bar: Move · M / Dash · D / End activation; actions Move, Dash; panel keys line hidden with no action: True |
| PASS | host: board-esc-cancels-everywhere | Move Esc: started True, keys line True, cancelled True; Move right-click: started True, keys line True, cancelled True; Dash Esc: started True, keys line True, cancelled True; Dash right-click: started True, keys line True, cancelled True |
| PASS | host: panel-confirm-shows-action | Confirm "Move here", disabled: False |
| PASS | host: board-no-double-send | Confirm, then Space and Confirm again while waiting: 1 command(s) sent (one confirmation sends 1) |
| PASS | host: board-move-glides | glides 1 -> 2; last (a1, (3, 18), (8, 18), 0.25); drawn at (8, 18); server (8, 18) |
| PASS | host: board-redraws-changed-parts | terrain drawn 9 -> 9 times; models not at the server's position: []; far enemy b2 unchanged: True, kept its nodes: True |
| PASS | host: board-send-move | Move: looks legal (preview; the server decides); last command: DONE: Done: Move a1 to (8.0", 18.0").; event: [47] a1 moves to (8.000", 18.000") (cost 6.000").; now [A] Sharpshooter (a1): Standing, ACTIVE, at (8.0", 18.0"), on the ground, base 1.0".; notice: DONE: Move a1 to (8.0", 18.0"). The server accepted it; the battlefield shows its result. |
| PASS | host: log-repaints-changed-rows | 0 of 47 rows painted again after picking row 47 (newest: True); rows marked •: 0 |
| PASS | host: log-click-points-out | row 47 names a1; ringed a1; camera kept while on screen: True (zoom 45.8); off screen first: True, then centred at the same zoom: True; nothing selected or sent: True |
| PASS | host: key-sheet | ? opened 43 lines; same as the Menu's: True; Esc closed it: True |
| PASS | host: key-sheet-keys | 44 keys, each a bold key cap inside the sheet, the sheet inside the window, at text 100/150% and scale 100/150% |
| PASS | host: board-send-shoot | Shoot: looks legal (preview; the server decides); last command: DONE: Done: Shoot b1 with a1.; new events: [48] a1 shoots b1 at long range. / [49] Success Roll 8 (-1 dice): Success. / [50] Injury Roll on b1: 7 (0 injury dice): Down. |
| PASS | host: board-click-dash | clicked (6.0", 18.0"); last command: DONE: Done: Dash a1 to (6.0", 18.0").; event: [52] a1 Dash roll 9: Success. |
| PASS | host: board-note-shown | notes: a1: DASH (wanted a DASH note above a1) |
| PASS | host: activation-hints-used | 3 hint buttons pressed (activate / end activation) |
| PASS | host: live-opponent-events | 3 opponent event lines arrived while connected; 0 times not connected; 14 opponent event lines before the host played |
| PASS | host: turn-scored | [62] Phase: Activation. |
| PASS | host: vp-shown | Activation. Your move.\|Turn 2 of 4. Phase: Activation.\|Seat One [A] (you): Ash Company. VP 0, zone west.\|Seat Two [B]: Lantern Guard. VP 0, zone east. |
| PASS | host: event-list-shows-newest | event list scrolled to 1718 of 2362 |
| PASS | host: reconnecting-shown | Connection: Connection lost; reconnecting… |
| PASS | host: focus-kept-on-redraw | before: Button "Leave"; after the screen was redrawn: Button "Leave" |
| PASS | host: gave-up-offers-rejoin-now | Connection: Could not reconnect. The server may still hold your seat until its rejoin window ends: use Rejoin now. |
| PASS | host: rejoin-now-enter | Tab reached Button "Rejoin now", then Enter |
| PASS | host: rejoin-now-works | Connection: Connected. |
| PASS | host: text-150 | OptionButton "Text 150%" selected "Text 150%" with Enter, Down, Enter |
| PASS | host: text-150-applied | default font size 27 |
| PASS | host: text-150-fits-width | all text within 1280px |
| PASS | host: layout-text-150 | Confirm 113/248px, Undo 79/124px, Cancel 94/125px |
| PASS | host: contrast-space | Tab reached CheckButton "High contrast", then Space |
| PASS | host: high-contrast-applied | background (0, 0, 0, 1), text (1, 1, 1, 1) |
| PASS | host: ui-theme-high-contrast | section titles in the heading font: none; buttons Godot's own: True |
| FAIL | host: event-list-scrolls-with-keys | Tab reached the event list: False; Home , End , Page Up  |
| PASS | host: event-list-end-returns-to-newest | after End:  of  |
| PASS | host: seats-by-letter-not-colour | 8 model lines, all with [A]/[B] |
| PASS | host: feedback-in-words | DONE: Done: End Sharpshooter (a1)'s activation. |
| FAIL | host: connection-in-words | card opened False, closed again True, last command unchanged True |
| PASS | host: settings-remembered | file while changed: text=2 contrast=1 dice=1 topdown=0 scale=0 sound=0 anim=0; after turning back: text=0 contrast=0 dice=1 topdown=0 scale=0 sound=0 anim=0; a file with text=1 contrast=1 dice=3 topdown=1 scale=0 sound=0 anim=0 read again and shown: True; defaults back: True; file <repo>\test-results\20261211-145825-automated\ui-check\windows-20261211-150857\detail\e2e\settings-host.cfg |
| PASS | host: layout-1000x700 | window (1000, 700); battlefield (0, 0), (1000, 700); unit card (8, 365), (380, 327); Confirm and Cancel on the first screen and fit: True (Confirm 79/170px, Undo 55/85px, Cancel 66/85px); nothing past the right edge |
| PASS | host: layout-1280x800 | window (1280, 800); battlefield (0, 0), (1280, 800); unit card (8, 465), (380, 327); Confirm and Cancel on the first screen and fit: True (Confirm 79/170px, Undo 55/85px, Cancel 66/85px); nothing past the right edge |
| PASS | host: layout-scale-125-1280x800 | window 1280x800 at 125%: content (1024, 640) (scaled: True); Confirm and Cancel on the first screen: True; note that they are below: False; words fit: True (Confirm 79/170px, Undo 55/85px, Cancel 66/85px); battlefield top 0, row (0, 0), (1024, 640), panel (8, 324.6), (380, 307.4), Confirm at 588+34; nothing past the right edge |
| PASS | host: layout-scale-150-1280x800 | window 1280x800 at 150%: content (853.3333, 533.3333) (scaled: True); Confirm and Cancel on the first screen: True; note that they are below: False; words fit: True (Confirm 79/159px, Undo 55/79px, Cancel 66/80px); battlefield top 0, row (0, 0), (853, 534), panel (8, 296.90002), (358.25998, 229.09998), Confirm at 482+34; nothing past the right edge |
| PASS | host: layout-scale-125-1000x700 | window 1000x700 at 125%: content (800, 560) (scaled: True); Confirm and Cancel on the first screen: True; note that they are below: False; words fit: True (Confirm 79/148px, Undo 55/74px, Cancel 66/74px); battlefield top 0, row (0, 0), (800, 560), panel (8, 307.82), (336, 244.18), Confirm at 508+34; nothing past the right edge |
| PASS | host: match-on-screen | 1280x800, 1920x1080, 1000x700 at text 100/150% and scale 100/125/150%: nothing to scroll; HUD, Confirm, Cancel, the choices shown, last command, corner icons and the open combat log inside the window |
| PASS | host: battlefield-fills-window | at every size, text size and scale the battlefield is the window's whole width and height under the HUD |
| PASS | host: menus-never-cover | 7 sizes, text sizes and scales: the Menu, opened with its icon while the log drawer was open, closed the drawer (one open at a time), is opaque with high-contrast text, inside the window, and covers none of: Cancel, Confirm, battlefield control, unit card |
| PASS | host: unit-card-collapsed-sizes | 7 window sizes, text sizes and scales: closed, the unit card is only its tab, inside the battlefield; opened, the card is back inside it |
| PASS | host: no-side-column | nothing beside the battlefield at any size: the unit card, last command and log are on it |
| PASS | host: server-stop-shown | Connection: Connection lost; reconnecting… |
| PASS | host: server-restart-clear | Connection: The match is no longer on the server (UnknownMatch). No result was recorded as a win or loss. \|\| actions: Nothing to send: the match is over. |
| PASS | host: match-result-shown | Result: The match is no longer on the server (UnknownMatch). No result was recorded as a win or loss.\|Final state hash: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6\|Events: 62\|This window did not receive the server's abort message: the hash is this client's copy after the last event it received. \|\| last event [62] |
| PASS | host: result-overlay | result box (330, 159), (620, 379.80005) in the battlefield (0, 0), (1280, 800): centred True, just under the HUD (inset 151) True, width 620 (at most 620), height 380 (at most 60% of 633) True; corner icons (996, 6), (276, 36) |
| PASS | host: copy-final-hash-enter | Tab reached Button "Copy final hash", then Enter |
| PASS | host: copy-final-hash | clipboard: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6; shown: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6 |
| PASS | guest: type-server | LineEdit "ws://127.0.0.1:53216/match" = "ws://127.0.0.1:53216/match" |
| PASS | guest: type-code | LineEdit "match code" = "55GUMYRF" |
| PASS | guest: join-space | Tab reached Button "Join match", then Space |
| PASS | guest: join | Match code 55GUMYRF. You are Seat Two [B]. |
| PASS | guest: gaps-shown-on-join | rules dialog at the first match |
| PASS | guest: zone-event-shown | [4] Seat One must decide: choose a deployment zone. |
| PASS | guest: positional-not-offered-explained | Nothing to do until the opponent moves. |
| PASS | reopen: type-server | LineEdit "ws://127.0.0.1:53216/match" = "ws://127.0.0.1:53216/match" |
| PASS | reopen: refresh-enter | Tab reached Button "Refresh saved seats", then Enter |
| PASS | reopen: saved-seat-listed | Rejoin match 55GUMYRF as Seat Two |
| PASS | reopen: rejoin-saved-enter | Tab reached Button "Rejoin match 55GUMYRF as Seat Two", then Enter |
| PASS | reopen: reopen-same-seat | Match code 55GUMYRF. You are Seat Two [B]. |
| PASS | reopen: opponent-away-on-cut | Connection: Connected.\|Your opponent disconnected. The match is paused until they rejoin, at the latest 23:16:12 UTC (server time). If they do not, the match is aborted with no result. |
| PASS | reopen: focus-kept-on-redraw | Tab reached Leave: True; after the screen was redrawn: Button "Leave" |
| PASS | reopen: opponent-back-after-rejoin | Connection: Connected. |
| PASS | reopen: server-stop-shown | Connection: Connection lost; reconnecting… |
| PASS | reopen: server-restart-clear | Connection: The match is no longer on the server (UnknownMatch). No result was recorded as a win or loss. \|\| actions: Nothing to send: the match is over. |
| PASS | reopen: match-result-shown | Result: The match is no longer on the server (UnknownMatch). No result was recorded as a win or loss.\|Final state hash: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6\|Events: 62\|This window did not receive the server's abort message: the hash is this client's copy after the last event it received. \|\| last event [62] |
| PASS | reopen: result-overlay | result box (330, 159), (620, 379.80005) in the battlefield (0, 0), (1280, 800): centred True, just under the HUD (inset 151) True, width 620 (at most 620), height 380 (at most 60% of 633) True; corner icons (996, 6), (276, 36) |
| PASS | reopen: copy-final-hash-enter | Tab reached Button "Copy final hash", then Enter |
| PASS | reopen: copy-final-hash | clipboard: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6; shown: eefced7309eba328d5828c214e715764fb73f605dacfe5b5278b95ecfeafbee6 |
| PASS | godot-host: engine errors | none in the output |
| PASS | godot-guest: engine errors | none in the output |
| PASS | godot-reopen: engine errors | none in the output |
| FAIL | hotseat-exit | hot-seat Godot exit code 1 (0 = all its checks passed) |
| PASS | hotseat: tab-reaches-every-control-menu | 6 stops: Button "Play" > Button "Build Your Own Roster" > Button "Settings" > Button "Credits" > Button "Exit" > Button "·" |
| PASS | hotseat: shift-tab-reverses-menu | Button "·" < Button "Exit" < Button "Credits" < Button "Settings" < Button "Build Your Own Roster" < Button "Play" |
| PASS | hotseat: menu-navigation | menu panel centred: off by (0, -1) px; Settings: settings shown True, Back there True, Esc returned True; Build Your Own Roster: roster shown True, Back there True, Esc returned True; Credits: credits shown True, Back there True, Back returned True; Play: play shown True, Back there True, Esc returned True; developer: shown True, Back returned True |
| PASS | hotseat: tab-reaches-every-control-play | 7 stops: Button "Start hot-seat" > Button "Online" > Button "Back" > OptionButton "ranged (normal roster)" > OptionButton "The scenario's own map" > OptionButton "The scenario's practice warband" > OptionButton "The scenario's practice warband" |
| FAIL | hotseat: shift-tab-reverses-play | OptionButton "The scenario's practice warband" < OptionButton "The scenario's practice warband" < OptionButton "The scenario's own map" < OptionButton "The scenario's own map" < OptionButton "ranged (normal roster)" < Button "Back" < Button "Online" |
| PASS | hotseat: play-pages | Play: Start hot-seat and Online; Online: address, Host and Connect; Back returns to Play; Connect: match code (focused), Join and Rejoin |
| FAIL | hotseat: tab-reaches-every-control-play-connect | 8 stops: LineEdit "match code" > Button "Join match" > Button "Refresh saved seats" > CheckButton "Advanced" > LineEdit "ws://127.0.0.1:5080/match" > OptionButton "The scenario's practice warband" > Button "Host match" > Button "Connect"; never reached: Button "Back" |
| FAIL | hotseat: shift-tab-reverses-play-connect | Button "Connect" < Button "Host match" < OptionButton "The scenario's practice warband" < LineEdit "ws://127.0.0.1:5080/match" < Button "Back" < CheckButton "Advanced" < Button "Refresh saved seats" < Button "Join match" |
| PASS | hotseat: menu-look | menu theme on: Play rust, Exit rust words, focus frame with a left bar, title in bone; high contrast plain; 10 sizes on the menu and Play screens: nothing past the edge, no words cut, no overlaps |
| FAIL | hotseat: roster-builder | lieutenant with pistol and sword: 60 ducats, legal False; a second Lieutenant is not refused in words; yeoman with rifle and Trench Mole: 105 ducats |
| PASS | hotseat: hotseat-play-enter | Tab reached Button "Play", then Enter |
| PASS | hotseat: connect-online-enter | Tab reached Button "Online", then Enter |
| PASS | hotseat: connect-connect-enter | Tab reached Button "Connect", then Enter |
| PASS | hotseat: connect-bad-address | ""hello there" is not a server address. It looks like ws://127.0.0.1:5080/match.", Cancel False, Retry False, screen play, code "ABCDEFGH", focus Button "Join match" |
| PASS | hotseat: connect-refused-retry | first: "Nothing answered at that address. Is the server running, and is the port right?", Cancel False, Retry True, screen play, code "ABCDEFGH", focus LineEdit "match code"; after Retry: "Nothing answered at that address. Is the server running, and is the port right?", Cancel False, Retry True, screen play, code "ABCDEFGH", focus LineEdit "match code" |
| FAIL | hotseat: connect-cancel | while connecting: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus Button "Join match"; after Cancel: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus LineEdit "match code" |
| FAIL | hotseat: connect-timeout | after 15.1 s: "Connecting…", Cancel True, Retry False, screen play, code "ABCDEFGH", focus LineEdit "ws://127.0.0.1:53344/match" |
| PASS | hotseat: connect-back-cancels | connecting True, menu True, stayed True; back on Play: "Cancelled. Nothing was joined.", Cancel False, Retry True, screen play, code "ABCDEFGH", focus Button "Start hot-seat" |
| PASS | hotseat: play-roster-pickers | one seat's roster: "Choose a saved roster for both seats, or the practice warbands for both."; hosting with Binoculars: "Your roster Picker Lookouts has what the game cannot play yet: model 1, Lieutenant: Binoculars (the engine has no equipment yet)" |
| PASS | hotseat: hotseat-choose-scenario | OptionButton "ranged (normal roster)" selected "ranged" with Enter, Down, Enter |
| PASS | hotseat: hotseat-start-enter | Tab reached Button "Start hot-seat", then Enter |
| PASS | hotseat: hotseat-started | HOT-SEAT: you control Seat One [A]. Switch to Seat Two with F2 (the seat follows the turn).\|Local server ws://127.0.0.1:53346/match (process 22520); it stops when you leave or close this window. |
| PASS | hotseat: hotseat-server-running | local server ws://127.0.0.1:53346/match; Connection: Connected. |
| PASS | hotseat: hotseat-one-window-both-seats | Match code 5PQXPW2E. You are Seat Two [B]. \|\| HOT-SEAT: you control Seat Two [B]. Seat Two to move. Switch to Seat One with F2 (the seat follows the turn).\|Local server ws://127.0.0.1:53346/match (process 22520); it stops when you leave or close this window. |
| PASS | hotseat: deploy-refused-explained | pointed at (6.0", 18.0"): reason box 'A deployed model must be wholly within its deployment zone.' at (439.10666, 369.5), (305.00003, 61) (ghost at (415.10666, 400)); rules: A deployed model must be wholly within its deployment zone.; after a click: sent 0 -> 0, notice Not sent: A deployed model must be wholly within its deployment zone. (1.0.2 p. 146) Choose another point; the keys can still send it (Space twice) for the server to decide. (now: Not sent: A deployed model must be wholly within its deployment zone. (1.0.2 p. 146) Choose another point; the keys can still send it (Space twice) for the server to decide.); the click: Place at (6.0, 18.0): Refused; controls taking clicks there: ColorRect @ColorRect@3, ScrollContainer @ScrollContainer@6, VBoxContainer @VBoxContainer@7, VBoxContainer @VBoxContainer@372, VBoxContainer @VBoxContainer@365, BoxContainer BattlefieldAndPanel, Battlefield @SubViewportContainer@344; after: Battlefield @SubViewportContainer@344; under the pointer Battlefield; seat shown Seat Two -> Seat Two |
| PASS | hotseat: deploy-direct | mode Place; bar Place here / Cancel / ▶ b1 / b2 / b3 / b4; to place b1,b2,b3,b4; HUD: [B] SEAT TWO · YOUR MOVE · Turn limit 4 · Deployment · Place b1 in ZONE B: click a spot · VP A 0 – B 0 · objectives now: ◆1 – ◆2 – ◆3 – ◆4 – ◆5 –; one click at (1.3", 2.6"): answer Accepted, sent 0 -> 1; event [8] Two sets up b1 at (1.300", 2.600").; b1 drawn at (1.3, 2.6) |
| PASS | hotseat: hotseat-both-seats-deploy | 2 placements by Seat One and 2 by Seat Two, all sent from the battlefield of the seat shown |
| PASS | hotseat: hotseat-follows-turn | seats shown in turn: Seat Two, Seat One, Seat Two, Seat One |
| PASS | hotseat: hotseat-whose-move-shown | HOT-SEAT: you control Seat Two [B]. Seat Two to move. Switch to Seat One with F2 (the seat follows the turn).\|Local server ws://127.0.0.1:53346/match (process 22520); it stops when you leave or close this window. |
| PASS | hotseat: hotseat-f2-switches | before F2: Seat Two; after: Seat One; Match code 5PQXPW2E. You are Seat One [A]. |
| PASS | hotseat: hotseat-f2-kept | after 30 frames: Seat One |
| PASS | hotseat: hotseat-switch-keeps-playback | One -> Two by F2 with a made-up shot playing: 3 beats drawn on their time, 0 shown at once, [MuzzleFlash Tracer HitPuff], tracers drawn 1, cut short by nobody, still afterwards |
| PASS | hotseat: hotseat-log-behind-waits | log of 11 events handed with the last 3 missing, then whole, while a made-up shot played: waited out 1, still playing after it True, cut short 0 time(s) [], tracer drawn 1, events shown again 0 |
| PASS | hotseat: hotseat-speed-choice-skips | same speed picked mid-playback: still playing True; Off picked mid-playback: playing before True, shown at once with no tracer drawn True; speed put back to "Animations: Full" True |
| PASS | hotseat: hotseat-hits-see-through | a made-up hit and blow: 336 red spatter and 9 pale flash squares seen over the frames; most opaque 0.49 (at most 0.55), largest 0.38" (at most 0.4) |
| PASS | hotseat: hotseat-action-gestures | aim: lift -0.083..0.000, lean 0.16 rad, push 0.00 in ok, back at rest True; shot: lift 0.000..0.000, lean 0.00 rad, push 0.12 in ok, back at rest True; dig in: lift -0.128..0.000, lean 0.40 rad, push 0.00 in ok, back at rest True; tend: lift 0.000..0.000, lean 0.00 rad, push 0.25 in ok, back at rest True; rally: lift 0.000..0.053, lean 0.14 rad, push 0.00 in ok, back at rest True; walk: 61 frames posed, thigh swung up to 26.0 degrees, back at rest True; wound: reels started 2 (2), body recoils on the hit 2 (2), trunk reeled 0.09 rad by a pistol, 0.29 rad by a blast, model moved at most 0.000", back at rest on its place True; gestures 3 (3), recoils 3 (3) |
| PASS | hotseat: hotseat-blasts-see-through | a made-up grenade blast with fire, gas and shrapnel, then a Martyrdom blast: 2717 squares over the frames, all drawn at their size True, at most 61 at once (at least 12); largest 1.32" (at most 1.4); most opaque square wider than 0.3" 0.51 (at most 0.62) |
| PASS | hotseat: hotseat-full-match | [116] MATCH ENDED: draw (VictoryPoints).; 75 clicks and placements by both seats in this window; 116 events; Seat Two "Activate Marksman (b1)": no answer \| Seat Two "Activate Lamp Keeper (b4)": no answer \| Seat One "Activate Sharpshooter (a1)": no answer |
| PASS | hotseat: board-frame-time | idle frames 8499 mean 0.08 ms max 21.42 ms; animating frames 693 mean 0.30 ms max 18.18 ms; updates 163 mean 11.52 ms max 179.18 ms; terrain builds 1 (0 while animating); models drawn 463 (4 while animating) |
| PASS | hotseat: hotseat-turn-banner | 40 seat changes, each with the server's words (4 decisions): SEAT A: YOUR TURN \| SEAT B: YOUR TURN \| SEAT B DECIDES: choose who activates first \| SEAT A DECIDES: choose who activates first; banners whose time ran out stayed 1.50-1.51 s |
| PASS | hotseat: hotseat-bar-seat-letter | 42 looks at the action bar, each starting with the shown seat's letter |
| PASS | hotseat: hotseat-log-draws-dice | 6 of 6 log rows with a roll draw its dice; log open: True |
| PASS | hotseat: hotseat-leave-enter | Tab reached Button "Leave", then Enter |
| PASS | hotseat: hotseat-server-stopped | local server ws://127.0.0.1:53346/match no longer accepts connections; screen after Leave: menu, focus Button "Play" |
| PASS | hotseat: online-roster-type-server | LineEdit "ws://127.0.0.1:53354/match" = "ws://127.0.0.1:53354/match" |
| PASS | hotseat: board-new-match-reset | new matches started 1; the hot-seat match left 8 remembered models (b1 Marksman r0.49, a1 Sharpshooter r0.49, b2 Runner r0.49, a2 Skirmisher r0.49); now 0 remembered, 0 on this table (); not of this table or not as it draws them: []; the hot-seat match's own still remembered: []; facings kept 0; playing False; casualty figures 0 |
| PASS | hotseat: online-roster-match | hosted AHCLLYDK with Picker Line.roster.json; second player joined with Picker Saints.roster.json: Welcome; the window shows Picker Line / Picker Saints · Lieutenant (a1), Lieutenant (b1) |
| PASS | godot-hotseat: engine errors | none in the output |
| PASS | hotseat-no-server-left | no Match.Server process uses the hot-seat folder |
| PASS | hotseat-record-verifies | trench-cli verify 406c40f271cf5071a1e4c4b79170f098.json --key signing.pub: exit 0: Completed: Completed: a draw (VictoryPoints). Match 406c40f271cf5071a1e4c4b79170f098 (code 5PQXPW2E, ranged), written by build unknown under rules 1.1. Final hash c8a9d839f2fb5b48d3cd62da96e18bd478608090f96425c16d8e6731ac3cfa4a: hash matches. This proves the signing server wrote this record and that every event follows the rules from the recorded dice. It does not prove the dice were fair: the server that holds the key chose them. \|\| the window showed c8a9d839f2fb5b48d3cd62da96e18bd478608090f96425c16d8e6731ac3cfa4a |
| FAIL | hotseat-mines-exit | hot-seat Godot exit code 1 (0 = all its checks passed) |
| PASS | hotseat-mines: mines-choose-scenario | OptionButton "ranged, Trench Warfare, 1 v 1 (test roster)" selected "ranged-1v1-trench-warfare" with Enter, Down, Enter |
| PASS | hotseat-mines: mines-start-enter | Tab reached Button "Hot-seat: play both sides in this window", then Enter |
| PASS | hotseat-mines: mines-hotseat-started | HOT-SEAT: you control Seat One [A]. Switch to Seat Two with F2 (the seat follows the turn).\|Local server ws://127.0.0.1:53358/match (process 18372); it stops when you leave or close this window. |
| PASS | hotseat-mines: mines-card | title YOUR CHOICE: lay 12 Mine Markers, 4 secret duds; Lay disabled; area TableRect { X0 = 18, Y0 = 0, X1 = 30, Y1 = 36, Width = 12, Depth = 36, CentreX = 24, CentreY = 18 }; seat Seat Two |
| PASS | hotseat-mines: mines-click-places | clicked at (666.4698, 616.8277); placed 1, drawn 1; note: mine-1 placed at (19.2", 30.0").; click: Mines at (19.2, 30.0): mine-1 placed at (19.2", 30.0"). |
| PASS | hotseat-mines: mines-fill | Tab reached Button "Fill in at random", then Enter |
| FAIL | hotseat-mines: mines-filled | placed 1, duds 0, drawn 1, Lay disabled; mine-1 placed at (19.2", 30.0"). |
| PASS | hotseat-mines: mines-lay | Tab reached Button "Lay the mines", then Enter |
| FAIL | hotseat-mines: mines-laid | log: ; drawn 0; seat shown Seat Two (defender Seat Two): 0 duds, 0 unknown |
| PASS | godot-hotseat-mines: engine errors | none in the output |
| PASS | hotseat-mines-no-server-left | no Match.Server process uses the hot-seat folder |
| PASS | abilities-exit | abilities Godot exit code 0 (0 = all its checks passed) |
| PASS | abilities: abilities-match-1-started | R6 Faith.roster.json against R6 Iron.roster.json |
| PASS | abilities: abilities-match-1-to-the-end | [181] MATCH ENDED: One wins (VictoryPoints). |
| PASS | abilities: abilities-match-2-started | R6 Monastery.roster.json against R6 Brass.roster.json |
| PASS | abilities: abilities-match-2-to-the-end | [177] MATCH ENDED: Two wins (VictoryPoints). |
| PASS | abilities: abilities-match-3-started | R6 Court.roster.json against R6 Iron.roster.json |
| PASS | abilities: abilities-match-3-to-the-end | [166] MATCH ENDED: Two wins (VictoryPoints). |
| PASS | abilities: abilities-rosters-play-to-the-end | [181] MATCH ENDED: One wins (VictoryPoints). \| [177] MATCH ENDED: Two wins (VictoryPoints). \| [166] MATCH ENDED: Two wins (VictoryPoints). |
| PASS | abilities: board-blast-sequence | 5 events seen live with 2 explosions and 3 marker bursts; 2 explosion and 3 burst beats came due (2 explosions and 3 bursts drawn, 0 grenades thrown); still showing 0, playing False |
| PASS | abilities: abilities-action-keys | I Aim: ok; V Fortify: ok; Y Orthodoxy: ok; Z LayHands: ok; H Treat: ok; B Detonate: ok |
| PASS | abilities: abilities-lay-hands | a Laying on of Hands was previewed and sent |
| PASS | abilities: abilities-action-previews | I Aim: its words and Confirm button; V Fortify: its words and Confirm button; Y Orthodoxy: its words and Confirm button; Z LayHands: its words and Confirm button; B Detonate: its words and Confirm button |
| PASS | abilities: abilities-combat-keys | 4 Shoot, 2nd weapon: ok; 5 Fight, 2nd weapon: ok; 6 Throw grenade: ok; 7 Blast a point: ok; 0 Trample: ok, 0 Grind to Dust: ok |
| PASS | abilities: abilities-actions-narrated | Aim ok; Fortify ok; Orthodoxy ok; LayHands ok; Detonate ok |
| PASS | abilities: abilities-decision-talisman | 2: match-1: [Use a Talisman: the failed Risky roll does not end the activation / Keep the Talisman: the activation ends] chose "Use a Talisman: the failed Risky roll does not end the activation" \| match-2: [Use a Talisman: the failed Risky roll does not end the activation / Keep the Talisman: the activation ends] chose "Keep the Talisman: the activation ends"; 1 "uses a Talisman" rows; 4 activations ended by a failed Risky roll |
| PASS | abilities: abilities-decision-markers-success-roll | 4: match-1: [Spend no Blood Markers / Spend 1 Blood Marker / Spend 2 Blood Markers] chose "Spend 2 Blood Markers" \| match-1: [Spend no Blood Markers / Spend 1 Blood Marker] chose "Spend 1 Blood Marker" \| match-1: [Spend no Blood Markers / Spend 1 Blood Marker] chose "Spend 1 Blood Marker"; 5 spend rows |
| PASS | abilities: abilities-decision-markers-injury-roll | 1: match-3: [Spend no Blood Markers / Spend 1 Blood Marker] chose "Spend 1 Blood Marker"; 5 spend rows |
| PASS | abilities: abilities-decision-morale | 2: match-1: [Failed Morale Check: become Shaken / Failed Morale Check: Sound Retreat (the warband flees)] chose "Failed Morale Check: become Shaken" \| match-3: [Failed Morale Check: become Shaken / Failed Morale Check: Sound Retreat (the warband flees)] chose "Failed Morale Check: become Shaken" |
| PASS | abilities: abilities-court-raining-blood | a1 picked b1 through the bar; sent |
| PASS | abilities: abilities-court-slavemaster | a2 "Command Chain Fiend (a4)": sent;a2 "Command Chain Fiend (a4)": sent;a2 "Command Chain Fiend (a4)": sent; 3: match-3: [Order the Chain Fiend to Fight / Order the Chain Fiend to Move / Order the Chain Fiend to Shoot / Sacrifice the Chain Fiend] chose "Order the Chain Fiend to Move" \| match-3: [Order the Chain Fiend to Fight / Order the Chain Fiend to Move / Order the Chain Fiend to Shoot / Sacrifice the Chain Fiend] chose "Order the Chain Fiend to Fight" \| match-3: [Sacrifice the Chain Fiend] chose "Sacrifice the Chain Fiend" |
| PASS | abilities: abilities-switch-keeps-playback | 104 switches following the turn, 2 while playing, 1 playing an action after the switch, 0 cut short; e.g. #147 One->Two playing after: 3 beats drawn, 0 at once, [MuzzleFlash Tracer HitPuff Flinch Turn Fall Recoil] |
| PASS | godot-abilities: engine errors | none in the output |
| PASS | abilities-no-server-left | no Match.Server process uses the abilities folder |
| FAIL | pvp-runner | InvalidOperationException: pvp-a finished before 'code' (see <repo>\test-results\20261211-145825-automated\ui-check\windows-20261211-150857\detail\pvp\pvp-a.log) |
| PASS | pvp-a: pvp-play-enter | Tab reached Button "Play", then Enter |
| PASS | pvp-a: pvp-choose-scenario | OptionButton "melee (shooting and close combat)" selected "melee" with Enter, Down, Enter |
| PASS | pvp-a: pvp-create-online-enter | Tab reached Button "Online", then Enter |
| FAIL | pvp-a: pvp-type-server | LineEdit "ws://127.0.0.1:5080/match" = "ws://127.0.0.1:5080/match" |
| PASS | pvp-a: pvp-create-enter | Tab reached Button "Host match", then Enter |
| INFO | pvp-a: wait | WAIT create timed out after 20s |
| FAIL | pvp-a: pvp-create | match screen with the code did not appear |
| PASS | godot-pvp-a: engine errors | none in the output |
| PASS | pvp-no-server-left | no Match.Server process uses this match's data folder |
| PASS | gvt-a-exit | Godot client exit code 0 (0 = all its checks passed) |
| PASS | gvt-cli-exit | trench-cli --bot exit code 0 |
| PASS | gvt-both-reach-match-ended | Godot: [170] MATCH ENDED: Two wins (VictoryPoints). \|\| trench-cli: [170] MATCH ENDED: Two wins (VictoryPoints). |
| PASS | gvt-outcome-agrees | Godot (Seat One): You lost: victory points after the final turn. \|\| trench-cli (Seat Two): [170] MATCH ENDED: Two wins (VictoryPoints). |
| PASS | gvt-same-final-hash | Godot: 75434bf85119258d8fac148cd622b0eadf9d535c935bfcd5c42d8ed20e274ab5 \|\| trench-cli: 75434bf85119258d8fac148cd622b0eadf9d535c935bfcd5c42d8ed20e274ab5 |
| PASS | gvt-same-event-count | Godot: 170 \|\| trench-cli: 170 |
| PASS | gvt-same-event-text | 147 events trench-cli printed are in Godot's list with the same number and text |
| INFO | gvt-commands | Godot (Seat One): Activate DONE 16, Charge DONE 3, Dash DONE 2, End DONE 15, Move DONE 10, Place DONE 4, Shoot DONE 3, Take DONE 1 |
| PASS | gvt-record-verifies-completed | trench-cli verify 74567cfc57c799a7356dbc9ebb31a70b.json --key signing.pub: exit 0: Completed: Completed: Seat Two won (VictoryPoints). Match 74567cfc57c799a7356dbc9ebb31a70b (code CPHKCSDL, ranged-towers), written by build unknown under rules 1.1. Final hash 75434bf85119258d8fac148cd622b0eadf9d535c935bfcd5c42d8ed20e274ab5: hash matches. This proves the signing server wrote this record and that every event follows the rules from the recorded dice. It does not prove the dice were fair: the server that holds the key chose them. |
| PASS | gvt-record-hash-matches | record: 75434bf85119258d8fac148cd622b0eadf9d535c935bfcd5c42d8ed20e274ab5 \|\| Godot: 75434bf85119258d8fac148cd622b0eadf9d535c935bfcd5c42d8ed20e274ab5 \|\| trench-cli: 75434bf85119258d8fac148cd622b0eadf9d535c935bfcd5c42d8ed20e274ab5 |
| PASS | gvt-record-event-count-matches | record: 170 events \|\| Godot: 170 \|\| trench-cli: 170 |
| PASS | gvt-record-outcome-matches | record: Completed: Completed: Seat Two won (VictoryPoints). \|\| clients: [170] MATCH ENDED: Two wins (VictoryPoints). |
| INFO | gvt-run-time | 117 s from the server start to the record check |
| PASS | gvt-a: pvp-choose-scenario | OptionButton "ranged with towers (normal roster)" selected "ranged-towers" with Enter, Down, Enter |
| PASS | gvt-a: pvp-type-server | LineEdit "ws://127.0.0.1:63667/match" = "ws://127.0.0.1:63667/match" |
| PASS | gvt-a: pvp-create-enter | Tab reached Button "Create match", then Enter |
| PASS | gvt-a: pvp-create | Match code CPHKCSDL. You are Seat One [A]. Give the code to your opponent. |
| PASS | gvt-a: trench-drawn | 6 trenches (trench-ne 1 part, trench-ne-2 1 part, trench-nw 1 part, trench-nw-2 1 part, trench-se 2 parts, trench-sw 2 parts), 15 ground boxes around them, 0 models in a trench; pits at 1" with the ground around them exactly |
| PASS | gvt-a: tower-drawn | towers tower-n 2" east+west,tower-s 2" east+west; drawn tower-n,tower-s with 4 ladders; marks shown: True,True |
| PASS | gvt-a: board-move-glides | glides 1 -> 2; last (a1, (3, 18), (4, 18), 0.25); drawn at (4, 18); server (4, 18) |
| PASS | gvt-a: board-animation-resilience | a1 drawn 3.00" off its spot; selected: nodes redrawn True, still 3.00" off, leaning 0.244 rad; hovered True: nodes redrawn False, still 3.00" off, leaning 0.244 rad; finished facing (1.6757483, 1.6757486, 0) (wanted yaw 1.676), drawn again (1.6757486, 1.6757486, 0): kept True; tracer and flinch drawn True; b2 kept its nodes True; terrain builds 1 -> 1; playing True; finished at once: 0.000" and 0.000" from the server's spots, still playing False; Off plays nothing True; playing right after PlayForCheck True, cut short by [], first look after 22 ms |
| PASS | gvt-a: board-casualty-resilience | a1 falling, tipped 0.49 rad; b1 rising, tipped 0.95 rad; casualty figures 1; selected: nodes redrawn True, still tipped 0.49 rad; a2 kept its nodes True; terrain builds 1 -> 1; playing True, cut short by []; finished at once: a1 (1.4103557E-06, 1), b1 (1.6798891E-06, 1), upright True; casualty figures left 0, held standing 0, still playing False; half way: casualty figure (shade, base alpha) (0.76025623, 0.4672361), its model's own figure fade 1: True; Off plays nothing True |
| PASS | gvt-a: board-casualty-mid-move | a2 from (5.00, 18.00) halted at (8.00, 18.00); before the move: ((5, 0, 18), 1.3944417E-06) at the start True; half way: ((6.5027, 0, 18), 0.009200469), on the way True, where its glide draws the model ((6.5027, 18)) True; finished at once half way: none left and the model where the server has it True; half way through the fall: ((8, 0, 18), 0.60104156) at the halt True; travelled first 3 of 3; Off draws none True; terrain builds 1 -> 1; walked its move True |
| PASS | gvt-a: board-blast-effects | 85 effect squares showing (at most 96); grenade ((4, 0.95, 18), (29.85, 0.5, 15.277)) from a1 at (4.0, 18.0) to b1 at (29.9, 15.3): True; explosions drawn 3, last ((22.095, 0, 16.0939), 3, MartyrBlast) (wanted MartyrBlast at (22.1", 16.1"), radius 3): True; marker bursts 3; blast rings 3, last ((22.095, 0, 16.0939), 3): True; a2 kept its nodes True; terrain builds 1 -> 1; finished at once: hurried 96, clear after 198 ms, showing 0, still playing False; Off plays nothing True |
| PASS | gvt-a: board-fast-effects | hit: Full [0.16 0.70] s, clear 1.01 s; Fast [0.08 0.35] s, clear 0.52 s; miss: Full [0.16 0.90] s, clear 1.21 s; Fast [0.08 0.45] s, clear 0.62 s; blow: Full [0.15 0.70] s, clear 0.98 s; Fast [0.08 0.35] s, clear 0.50 s; charge: Full [0.50] s, clear 1.05 s; Fast [0.25] s, clear 0.53 s; Fast clears sooner True; a Fast hit finished at once with 1 effect squares showing clear in 0.07 s True; Off draws nothing True |
| PASS | gvt-a: board-redraws-changed-parts | terrain drawn 1 -> 1 times; models not at the server's position: []; far enemy b2 unchanged: True, kept its nodes: True |
| INFO | gvt-a: wait | WAIT answer timed out after 20s |
| PASS | gvt-a: pvp-preview-dice | Shoot: Hit roll: -1 DICE (Long Range, p. 43) \| Injury roll: modifier +1; +1 DICE on a critical hit; panel: A1 · Sharpshooter\|Seat One [A] (yours) · Standing\|● Activating now\|Move 6.0" · Range 24.0" · Armour 0 · No melee weapon\|SHOOT → B4 · Lamp Keeper\|PREVIEW · the server decides\|Rules (the server decides):\|Distance 21.2", weapon range 24.0"\|Line of sight: fully visible, 9 of 9 sight rays clear\|Target not in cover\|Long range: beyond half the weapon's range (1 penalty die)\|Hit roll: -1 DICE (Long Range, p. 43)\|Injury roll: modifier +1; +1 DICE on a critical hit\|dice: rolled by the server\|Guide: sight points seen, head 3 of 3, body 3 of 3, legs 3 of 3\|✕ not valid: B2 (not in sight), B1 (out of range), B3 (not in sight) |
| PASS | gvt-a: tower-climb | a3 climb to (18, 29.5): preview path (15.5,29.5)@0 (15.87,29.5)@0 (17.13,29.5)@2 (18,29.5)@2, 3.240" used; climbs drawn 1; ghost (18.0", 29.5"); answer DONE: Done: Move a3 to (18.0", 29.5").; server put it at (18.0", 29.5"), drawn standing 2 on tower-n; panel: A3 · Bulwark\|Seat One [A] (yours) · Standing\|▲ On the tower (2.0" up): it leaves by a ladder, or down a side with a Risky roll\|● Activating now\|Move 5.0" · Range 10.0" · Armour -1 · No melee weapon\|Actions: Dash · End activation\|DONE: Move a3 to (18.0", 29.5"). The server accepted it; the battlefield shows its result. |
| PASS | gvt-a: result-details | closed at first: True; top: YOU LOST\|A 2 – B 5\|Glorious Deeds: B Hold Your Ground\|Victory points after the final turn (wanted YOU LOST); Details shows the hash, Copy final hash and the summary: True (True, True, True, True) |
| PASS | gvt-a: pvp-match-completed | Result: You lost: victory points after the final turn.\|Final state hash: 75434bf85119258d8fac148cd622b0eadf9d535c935bfcd5c42d8ed20e274ab5\|Events: 170\|VP by turn: turn 1: A +0, B +2 · turn 2: A +0, B +0 · turn 3: A +2, B +2 · turn 4: A +0, B +0; total A 2, B 5\|Glorious Deeds (+1 VP each): B Hold Your Ground\|Models at the end: Down A 0, B 0 · Out of Action A 0, B 2\|Rolls passed / failed (the server's dice): A 3 / 2, B 6 / 5 \|\| [170] MATCH ENDED: Two wins (VictoryPoints). \|\| events 1 to 170, each once and in order |
| PASS | gvt-a: event-effects | 8 events with effects (8 live, 0 caught up), 16 effects played; taken in twice: ;  |
| PASS | gvt-a: board-frame-time | idle frames 5376 mean 0.32 ms max 397.06 ms; animating frames 1168 mean 0.51 ms max 24.48 ms; updates 119 mean 15.01 ms max 229.77 ms; terrain builds 1 (0 while animating); models drawn 161 (70 while animating) |
| PASS | gvt-a: board-shot-sequence | 8 shots seen live, 8 tracer beats, 14 drawn (last ((22.052, 0.85, 21.368), (15.776249, 0.05, 20.552294), False)), 12 flinches; still playing: False |
| PASS | gvt-a: board-casualty-sequence | 2 status changes seen live; 0 falls, 0 rises, 2 going figures (5 freed); casualty figures left 0, held standing 0, still playing False |
| PASS | gvt-a: board-bodies | 2 models Out of Action, 2 bodies; bodies of models on the table []; drawn directly again 2 of 2 alike;  |
| PASS | gvt-a: pvp-dice-shown-once-as-logged | 24 rolls shown, 24 compared with the log's dice, 24 in the log; shown twice: ;  |
| PASS | gvt-a: pvp-dice-beside-model-clear | 5 looks at a box beside its model;  |
| PASS | gvt-a: pvp-dice-stacked | 79: 79, 80 in order / 106: 106, 107 in order |
| PASS | gvt-a: hud-on-battlefield | 17 looks at the HUD strip;  |
| PASS | gvt-a: hud-objectives-now | 17 looks at the HUD and the objective marks;  |
| PASS | gvt-a: pvp-panel-follows-state | 34 looks at the panel;  |
| PASS | gvt-a: panel-engaged-with | 34 looks, 1 at an engaged unit;  |
| PASS | gvt-a: pvp-labels-show-blood | 116 labels checked, 11 with markers;  |
| PASS | gvt-a: pvp-nothing-to-send | actions: Nothing to send: the match is over. |
| PASS | gvt-a: pvp-event-log-tags | 170 rows, 170 lines, same order and words: True; numbered alike: True; verbs seen:  ACTIVATES, MOVES , ENDS ; newest: ▶ [170] MATCH ENDED: Two wins (VictoryPoints).; other: ; marked:  |
| PASS | gvt-a: log-outcome-marks | 170 rows: 10 ✓, 9 ✕, 151 unmarked; wrong:  |
| PASS | gvt-a: match-summary | VP by turn: turn 1: A +0, B +2 · turn 2: A +0, B +0 · turn 3: A +2, B +2 · turn 4: A +0, B +0; total A 2, B 5\|Glorious Deeds (+1 VP each): B Hold Your Ground\|Models at the end: Down A 0, B 0 · Out of Action A 0, B 2\|Rolls passed / failed (the server's dice): A 3 / 2, B 6 / 5; final VP A 2, B 5; Rematch shown: True |
| PASS | gvt-a: rematch-creates | code CPHKCSDL -> G8Z9WNLS; a new match not started yet: True; seat One; old summary gone: True |
| PASS | godot-gvt-a: engine errors | none in the output |
| PASS | gvt-no-server-left | no Match.Server process uses this match's data folder |

329 passed, 16 failed.
