# Testing Trench Sim (no technical knowledge needed)

Everything is in one place: the **test center**. It builds the game, runs every check, starts the server and the game
windows, connects them, finds the match's record, verifies it and writes a report that says **PASS**, **FAIL** or
**NOT RUN** for each check. You never type a server address, copy a code by hand, look for a file or compare hashes.

## Get it (Windows, once)

Open **PowerShell** (Start menu, type `PowerShell`, press Enter), paste this line and press Enter:

```powershell
irm https://raw.githubusercontent.com/laramar000/Trench-Sim/claude/adoring-hamilton-s5yohc/tools/TestCenter/Get-TrenchSim.ps1 | iex
```

It downloads the newest version into `%USERPROFILE%\TrenchSim\Trench-Sim-<version>`, offers to install the .NET 10 SDK if
it is missing, puts a **Test Trench Sim** shortcut on your desktop and opens the test center. Later, menu option 6 gets
the newest version the same way. "Newest" means the working branch updated most recently on GitHub (m7-client, main or
any claude/ branch), whichever it is; the window says which branch and version it picked (since 2026-11-26; before, option 6
always took m7-client). A folder downloaded before that still has the old option 6: get the new one once with the line above. (Already have a Trench Sim folder? Double-click **Test Trench Sim** in it.)

Godot 4.7.2 (.NET edition) is found by itself in your Downloads, Desktop or Documents folder. If it is not there, the test
center offers to download it, or you can drag the Godot program into its window. It remembers the choice.

## Use it

Double-click **Test Trench Sim**. A menu appears:

| Choice | What happens | What you do |
|---|---|---|
| **1 Run the essential tests** | Builds the game (Debug, warnings count as errors), runs the whole test suite once and the authority checks (the client never decides anything). | Nothing. A few minutes. |
| **8 Run the full tests** | Option 1 plus the Release build and suite, then the UI checks for this computer: on Windows the existing Windows UI check, with Godot windows that play full matches by themselves. `tests --full` from the command line. | Nothing. Do not use the mouse or keyboard while the Godot windows play. About 15 to 25 minutes. |
| **2 Play a test match** | Asks for ranged or melee (Enter: melee, the warbands with shooters and fighters, so a match has shooting and close combat) and the side size (normal, or 1, 2 or 3 models a side for a quick test). The match is played on the map with the two climbable towers. Starts a local server and two game windows side by side. Window A creates the match and window B joins it, by themselves. When the match is over, it finds the server's signed record by the match's id and checks its signature, every event, the final state hash, the event count and the result against both windows. | Play both sides with the mouse. Once, close a window with its **X**: it is reopened and takes its seat back by itself. Click **Copy code** and **Copy final hash** when asked (the clipboard is checked, not your word). Answer two questions (mouse, readability). |
| **3 Check the Godot editor** | Opens the project in the Godot editor and watches what happens. | Press **Build**, then **Play**, look at the game window, close it and the editor. |
| **4 Check a finished match** | Verifies the record of your latest test or hot-seat match. | Press Enter. |
| **5 Clean up** | Stops anything a test left running. | Nothing. |
| **6 Get the newest version** | Downloads it and opens its test center. | Nothing. |
| **7 Play Trenches** | Builds the game and opens it on its main menu, as a player sees it (your own settings and saved seats). The test center waits until the game is closed. | Play: hot-seat, host or join from **Play**. Close the window or choose **Exit** when done. |
| **9 Animation showcase** | Builds the game, starts a hot-seat match, deploys both sides by itself (about a minute), then plays staged scenes of the battlefield's animations close up, each with a caption saying what to look for: a shot taking a model Down, Out of Action, a miss, a mine stopping a move, a charge that reaches, a charge that carries on, a grenade, a scatter, overlapping blasts, a hot-seat seat switch mid-shot, the grenade in Fast, the largest model going Down and standing back up, two models put Out of Action by one grenade, the ACTIONS (aim, fire, reload, dig in, tend a friend, rally), and a body thrown at each kind of terrain on the table (a wall, sandbags, a trench, a tower, off a tower's platform; the tower map has all five). Nothing is sent to the match. `showcase` from the command line. | Watch. **F5** plays the scene again, **F6** the next, **F7** the one before, **F8** switches Full and Fast. Close the window when done. |
| **U Send results to GitHub** | Once: opens GitHub's page for a key (only this repository, Contents read and write), takes it from the clipboard when you copy it there and press Enter (or from a pasted line) and keeps it in your app data folder. From then on every run sends its report, its logs and the UI checks' summaries to the `test-results` branch (`runs/<time>-<kind>-<version>/`, `LATEST.md` names the newest; each upload keeps the five newest runs in `runs/` and moves older ones to `archive/`), so Claude can read them without you copying anything. The repository is public: your computer's name, your user name and your folder paths are replaced by `<computer>`, `<user>`, `<repo>`, `<home>` and `<appdata>` first; screenshots and Godot's own logs are not sent. U again, then S, sends the newest run again (when a send failed); U then OFF turns it off and deletes the key. `upload` from the command line. | Copy the key once, then press Enter. Never paste the key into a chat: one seen anywhere else must be deleted on GitHub. |

At the end of each run you see a large **RESULT: PASS / FAIL / INCOMPLETE** with every FAIL and NOT RUN line, and the full
report is saved as `test-results\<date>-<kind>\report.md` in the Trench Sim folder, with every program's output in its
`logs` folder. To report a result, send the report file (or paste the lines under RESULT).

- **PASS**: the check ran on this computer and passed.
- **FAIL**: the check ran and failed; the line says what was seen.
- **NOT RUN**: the check did not run here, with the reason (for example a Windows check on Linux, or a question you
  skipped). A NOT RUN check is never counted as passing. **INCOMPLETE** means a check this run was meant to do did not run.

## What it never does

- It never touches your own saved seats, game windows or servers: each test window keeps its saved seat in the test's
  own folder, and the report checks that your own saved seats are unchanged. Only programs whose command line names the
  test's folder are ever stopped.
- It does not change how the game plays. The windows connect through the same Create, Join and Rejoin requests as the
  buttons; the server decides everything, as always. A normal start of the game is unchanged.
- Nothing is left running: every program it starts is stopped at the end, also when you close the test center window
  (Windows stops them with it).

## What still needs a person

The test center asks for help only where a machine cannot judge: using the mouse, closing a window with its X, clicking
Copy code and Copy final hash (then the clipboard is checked automatically), whether the text is easy to read, and the
Godot editor's Build and Play buttons (then it checks that a build ran and that the game started).

## For developers

`dotnet run --project tools/TestCenter -- tests | match [<scenario>, default melee-towers] | editor | check [<record>] | cleanup`, with
`--godot <path>`, `--no-questions` (nobody at the keyboard; questions become NOT RUN) and `--opengl`. On Linux,
`./test-trench-sim.sh`. Exit codes: 0 PASS, 1 FAIL, 2 INCOMPLETE, 3 could not start. `--client-args-a`/`--client-args-b`
add arguments to the test match's windows; the automated rehearsal of the test match uses them to let the UI check driver
(`--ui-check tm-a` / `tm-b`, client/scripts/UiCheck.cs) play in place of a person, closing window B once at turn 2.
The test match's windows are the normal client started with `--test-match create|join|rejoin --server <url> [--code <code>]
[--test-window A|B] [--test-report <file>]` (Client.Core/TestMatch.cs): they press Create, Join or the saved seat's
Rejoin for the player and write the end-of-match section to the report file.

Key presses that go astray (since the Windows run at e1e18f9, where Tab skipped the Connect page's Back and Cancel and a
typed address never arrived; not seen on Linux at 1280x800, 1280x660 or 1024x600): the UI check driver compares each
Tab and Shift+Tab with Godot's own next focus (`FindNextValidFocus`/`FindPrevValidFocus`) and each typed field with what
was typed. A miss is written as `MARK input-tab-astray` / `MARK input-typing-lost` (with whether the window had the
system focus) and made again from the same place, at most twice; where the game itself moves the focus, the retries land
alike and that result stands. The runner's `detail/summary.md` lists every such line under "Input made again".

## Web checks

`Web.Host` is outside the solution. After touching it or `web/`, publish and run the checks for what changed. They need Playwright's Chromium. They use fixed ports, so run one at a time.

```sh
dotnet publish src/Web.Host -c Release -o <dir>
node tools/web/<check>.mjs <dir>
```

| Check | What it covers |
|---|---|
| `host-smoke` | the in-page host under Node: create, join, play, menus |
| `page-check [scenario]` | the board comes up; real-mouse deployment and a move |
| `ui-check [scenario]` | page features: action bar, hover, drawers, keys, settings |
| `menu-check` | menus and the roster builder, a roster match |
| `anim-check [scenario]` | animations, ragdoll, walk, gun effects |
| `aim-check` | aim view |
| `split-check [scenario]` | a move split into legs round a wall, by mouse and by touch (takes `PORT`) |
| `phone-check [scenario]` | phone screens and touch |
| `setup-check` | placing terrain in turns; hills, banks, the Dragon |
| `scenarios-check [names]` | every scenario opens and plays |
| `roster-matches-check` | twelve matches between the six factions |
| `computer-check` | playing against the computer |
| `campaign-check` | a whole campaign with real clicks |
| `random-map-check` | random battlefields, hot-seat and online (first `dotnet build src/Match.Server -c Release`) |
| `online-check` | two pages and a real server: join, reconnect, rejoin (same server build) |
| `peer-check`, `peer-attack-check`, `peer-nostr-check`, `peer-paste-check`, `peer-fair-check`, `peer-host-check`, `peer-takeover-check` | player-hosted matches, hostile guests, a lost host, and guest takeover (stand-in services; takes `PORT`) |
| `oval-check` | oval bases: outline, facing, a click on the nose, and the base after a move |
| `anim-bench` | animation contact sheets and numbers (`docs/animation-suite.md`) |
| `terrain-check` | terrain dressing; takes no publish folder, needs `web/public` filled (`scripts/prepare.mjs`) |
| `trench-check` | moves, shots and fights in and across a trench (`--kits`); no publish folder, as `terrain-check` |
| `trench-match-check` | the same in real matches, every picture measured (slow; `--want`, `--maps`, `--shots`; takes `PORT`) |
| `release-check` | the folder made by `node web/scripts/release.mjs`, served from a sub-folder |

`peer-lib.mjs` is shared by the player-hosted checks. `optimise_assets.py` re-encodes art; it is not a check.
